using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.RealCore;

/// <summary>
/// Runs the generated configurations with the real Xray and sing-box. Needs GORBENG_TEST_CORES, the "bin"
/// folder of a finished build; without it only the tests that need no core do something.
/// </summary>
[NotInParallel]
public class RealCoreTests
{
    private const string Answer = "gorbeNG";
    private static readonly string? _cores = Environment.GetEnvironmentVariable("GORBENG_TEST_CORES");
    private static bool _copied;

    [Test]
    public async Task PickReason_FindsTheLineThatMatters()
    {
        await CoreManager.PickReason(["Xray 26 started reading", "Failed to start: bad key", "bye"]).Should().BeEqualTo("Failed to start: bad key");
        await CoreManager.PickReason(["\u001b[31mFATAL\u001b[0m[0000] uTLS is required"]).Should().BeEqualTo("FATAL[0000] uTLS is required");
        await CoreManager.PickReason([]).Should().BeEqualTo("-");
    }

    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.sing_box)]
    public async Task Core_AcceptsNormalAndChainConfigs(ECoreType core)
    {
        if (!PrepareCores())
        {
            return;
        }
        var config = CreateConfig(core);
        var white = EmbedUtils.GetEmbedText(Global.CustomRoutingFileName + "white");

        foreach (var ruleSet in new[] { "[]", white })
        {
            foreach (var (name, node) in CreateServers(core))
            {
                await CheckAsync(core, $"normal-{name}", CreateContext(config, core, null, node, ruleSet));
                var entry = CreateReality(core, "entry", "entry.example.com");
                await CheckAsync(core, $"chain-{name}", CreateContext(config, core, entry, node, ruleSet));
                await CheckAsync(core, $"psiphon-{name}", CreateContext(config, core, PsiphonHandler.CreateServer(), node, ruleSet));
            }
            if (core == ECoreType.sing_box)
            {
                await CheckAsync(core, "psiphon", CreateContext(config, core, null, PsiphonHandler.CreateServer(), ruleSet));
            }
        }
    }

    [Test]
    public async Task Singbox_AcceptsTunConfigs()
    {
        if (!PrepareCores())
        {
            return;
        }
        var config = CreateConfig(ECoreType.sing_box);
        config.TunModeItem = CoreConfigTestFactory.CreateConfigWithTun(ECoreType.sing_box, false).TunModeItem;
        var entry = CreateReality(ECoreType.sing_box, "entry", "entry.example.com");
        var exit = CreateReality(ECoreType.sing_box, "exit", "exit.example.com");

        await CheckAsync(ECoreType.sing_box, "tun", CreateContext(config, ECoreType.sing_box, null, exit, "[]"));
        await CheckAsync(ECoreType.sing_box, "tun-psiphon", CreateContext(config, ECoreType.sing_box, null, PsiphonHandler.CreateServer(), "[]"));
        await CheckAsync(ECoreType.sing_box, "tun-chain", CreateContext(config, ECoreType.sing_box, entry, exit, "[]"));
    }

    /// <summary>
    /// The real Windows firewall: only allowed programs, this computer and the tunnel get through.
    /// </summary>
    [Test]
    public async Task KillSwitch_BlocksEverythingElse()
    {
        if (!PrepareCores() || !OperatingSystem.IsWindows())
        {
            return;
        }
        var curl = Path.Combine(Environment.SystemDirectory, "curl.exe");
        await (await CanConnectAsync(443)).Should().BeTrue();

        using (var killSwitch = WindowsKillSwitch.Open([curl]))
        {
            await (await CanConnectAsync(443)).Should().BeFalse();
            using var program = Process.Start(new ProcessStartInfo(curl, "-s -k -o NUL --max-time 20 https://1.1.1.1/") { CreateNoWindow = true })!;
            await program.WaitForExitAsync();
            await program.ExitCode.Should().BeEqualTo(0);

            using var local = new TcpListener(IPAddress.Loopback, 0);
            local.Start();
            await CoreManager.IsPortOpen(((IPEndPoint)local.LocalEndpoint).Port).Should().BeTrue();

            await (await CanConnectAsync(53)).Should().BeFalse();
            killSwitch.AllowDns(true);
            await (await CanConnectAsync(53)).Should().BeTrue();
            killSwitch.AllowDns(false);
            await (await CanConnectAsync(53)).Should().BeFalse();

            killSwitch.AllowAdapters(System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Select(t => t.Name));
            await (await CanConnectAsync(443)).Should().BeTrue();
            killSwitch.AllowAdapters([]);
            await (await CanConnectAsync(443)).Should().BeFalse();
        }

        await (await CanConnectAsync(443)).Should().BeTrue();
    }

    private static async Task<bool> CanConnectAsync(int port)
    {
        using var client = new TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            await client.ConnectAsync(IPAddress.Parse("1.1.1.1"), port, timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// The way the app connects: the core starts, opens its port and carries traffic. With a chain
    /// the traffic has to stop when the entry server is gone.
    /// </summary>
    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.sing_box)]
    public async Task Core_StartsListensAndCarriesTraffic(ECoreType core)
    {
        if (!PrepareCores())
        {
            return;
        }
        using var website = new TcpListener(IPAddress.Loopback, 0);
        website.Start();
        _ = ServeAsync(website);
        var entry = CreateSocks(core, "entry");
        var exit = CreateSocks(core, "exit");
        using var exitServer = await StartServerAsync(exit.Port, ((IPEndPoint)website.LocalEndpoint).Port);
        var entryServer = await StartServerAsync(entry.Port, null);
        try
        {
            var config = CreateConfig(core);
            var port = config.Inbound.First().LocalPort;

            await ConnectAsync(config, CreateContext(config, core, null, exit, "[]"));
            await (await FetchAsync(port)).Should().BeEqualTo(Answer);

            await ConnectAsync(config, CreateContext(config, core, entry, exit, "[]"));
            await (await FetchAsync(port)).Should().BeEqualTo(Answer);
            entryServer.Kill();
            await entryServer.WaitForExitAsync();
            await (await FetchAsync(port)).Should().BeEqualTo(string.Empty);

            await CoreManager.Instance.CoreStop();
            await CoreManager.IsPortOpen(port).Should().BeFalse();
        }
        finally
        {
            await CoreManager.Instance.CoreStop();
            if (!entryServer.HasExited)
            {
                entryServer.Kill();
            }
            entryServer.Dispose();
            exitServer.Kill();
        }
    }

    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.sing_box)]
    public async Task Core_FailureIsReported(ECoreType core)
    {
        if (!PrepareCores())
        {
            return;
        }
        var config = CreateConfig(core);
        var port = config.Inbound.First().LocalPort;
        try
        {
            using (var other = new TcpListener(IPAddress.Loopback, port))
            {
                other.Start();
                await StartAsync(config, CreateContext(config, core, null, CreateSocks(core, "a"), "[]"));
                await CoreManager.Instance.IsRunning.Should().BeFalse();
                await (CoreManager.Instance.LastError ?? string.Empty).Should().BeEqualTo(string.Format(ResUI.GbPortBusy, port));
            }

            var broken = CreateReality(core, "b", "broken.example.com");
            // Wrong on purpose: the message of the core has to reach the user.
            broken.PublicKey = "broken";
            Console.WriteLine("The next core error is expected, this test checks that it is reported:");
            await StartAsync(config, CreateContext(config, core, null, broken, "[]"));
            await CoreManager.Instance.IsRunning.Should().BeFalse();
            await (CoreManager.Instance.LastError ?? string.Empty).StartsWith(ResUI.GbCoreExited.Split('{')[0]).Should().BeTrue();
        }
        finally
        {
            await CoreManager.Instance.CoreStop();
        }
    }

    #region Helpers

    private static bool PrepareCores()
    {
        if (_cores.IsNullOrEmpty())
        {
            return false;
        }
        if (!_copied)
        {
            // The app looks for its cores next to itself, here next to the tests.
            FileUtils.CopyDirectory(_cores!, Utils.GetBinPath(""), true, true);
            _copied = true;
        }
        return true;
    }

    private static Config CreateConfig(ECoreType core)
    {
        var config = CoreConfigTestFactory.CreateConfig(core);
        config.Inbound.First().LocalPort = GetFreePort();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        return config;
    }

    private static CoreConfigContext CreateContext(Config config, ECoreType core, ProfileItem? entry, ProfileItem exit, string ruleSet)
    {
        var node = exit;
        if (entry is not null)
        {
            var (chain, error) = ProxyChainHandler.Build(entry, exit, core);
            node = chain ?? throw new InvalidOperationException(error);
        }
        var context = CoreConfigTestFactory.CreateContext(config, node, core);
        context.RoutingItem!.RuleSet = ruleSet;
        context.AllProxiesMap[exit.IndexId] = exit;
        if (entry is not null)
        {
            context.AllProxiesMap[entry.IndexId] = entry;
        }
        return context;
    }

    private static IEnumerable<(string Name, ProfileItem Node)> CreateServers(ECoreType core)
    {
        yield return ("socks", CreateSocks(core, "socks"));
        yield return ("vmess", CoreConfigTestFactory.CreateVmessNode(core, "vmess"));
        yield return ("reality", CreateReality(core, "reality", "exit.example.com"));
    }

    private static ProfileItem CreateSocks(ECoreType core, string id)
    {
        var node = CoreConfigTestFactory.CreateSocksNode(core, id, id);
        node.Port = GetFreePort();
        return node;
    }

    /// <summary>
    /// Without a fingerprint and an encryption value: the generated configuration has to work anyway.
    /// </summary>
    private static ProfileItem CreateReality(ECoreType core, string id, string address)
    {
        return new ProfileItem
        {
            IndexId = id,
            ConfigType = EConfigType.VLESS,
            CoreType = core,
            Remarks = id,
            Address = address,
            Port = 443,
            Password = "11111111-1111-4111-8111-111111111111",
            Network = nameof(ETransport.raw),
            StreamSecurity = Global.StreamSecurityReality,
            Sni = "www.example.com",
            PublicKey = "jNXHt1yRo0vDuchQlIP6Z0ZvjT3KtzVI-T4E7RoLJS0",
            ShortId = "0123abcd",
            Subid = string.Empty,
        };
    }

    private static async Task CheckAsync(ECoreType core, string name, CoreConfigContext context)
    {
        var file = Utils.GetBinConfigPath($"check-{core}-{name}.json");
        var result = await CoreConfigHandler.GenerateClientConfig(context, file);
        if (!result.Success)
        {
            throw new InvalidOperationException($"{core} {name}: {result.Msg}");
        }
        using var process = StartCore(core, core == ECoreType.sing_box ? $"check -c \"{file}\"" : $"run -test -c \"{file}\"");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{core} refused {name}: {await output} {await errors}");
        }
    }

    private static Process StartCore(ECoreType core, string arguments)
    {
        var name = core == ECoreType.sing_box ? "sing-box" : "xray";
        var info = new ProcessStartInfo(Utils.GetBinPath(Utils.GetExeName(name), core.ToString()), arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.Environment[Global.XrayLocalAsset] = Utils.GetBinPath("");
        return Process.Start(info)!;
    }

    /// <summary>
    /// A local proxy server; the exit sends every request to the test website.
    /// </summary>
    private static async Task<Process> StartServerAsync(int port, int? websitePort)
    {
        var settings = websitePort is null ? "{}" : $$"""{"redirect":"127.0.0.1:{{websitePort}}"}""";
        var file = Utils.GetBinConfigPath($"server-{port}.json");
        await File.WriteAllTextAsync(file, $$"""
            {
              "inbounds": [{
                "listen": "127.0.0.1", "port": {{port}}, "protocol": "socks",
                "settings": { "auth": "password", "accounts": [{ "user": "user", "pass": "pass" }] }
              }],
              "outbounds": [{ "protocol": "freedom", "settings": {{settings}} }]
            }
            """);
        var process = StartCore(ECoreType.Xray, $"run -c \"{file}\"");
        _ = process.StandardOutput.ReadToEndAsync();
        _ = process.StandardError.ReadToEndAsync();
        for (var i = 0; i < 100 && !CoreManager.IsPortOpen(port); i++)
        {
            await Task.Delay(100);
        }
        return process;
    }

    private static async Task StartAsync(Config config, CoreConfigContext context)
    {
        CoreManager.Instance.UserStopped = false;
        await CoreManager.Instance.Init(config, (_, message) =>
        {
            Console.WriteLine(message);
            return Task.CompletedTask;
        });
        await CoreManager.Instance.LoadCore(context, null);
    }

    private static async Task ConnectAsync(Config config, CoreConfigContext context)
    {
        await StartAsync(config, context);
        await (CoreManager.Instance.LastError ?? string.Empty).Should().BeEqualTo(string.Empty);
        await CoreManager.Instance.IsRunning.Should().BeTrue();
        await CoreManager.IsPortOpen(config.Inbound.First().LocalPort).Should().BeTrue();
    }

    /// <returns>The page, or an empty text when nothing came through</returns>
    private static async Task<string> FetchAsync(int port)
    {
        using var handler = new SocketsHttpHandler { Proxy = new WebProxy($"socks5://127.0.0.1:{port}"), UseProxy = true };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        try
        {
            return await client.GetStringAsync("http://chain.test/");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Console.WriteLine(ex.Message);
            return string.Empty;
        }
    }

    private static async Task ServeAsync(TcpListener listener)
    {
        try
        {
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[4096]);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {Answer.Length}\r\nConnection: close\r\n\r\n{Answer}"));
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or IOException)
        {
            // The test is over
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    #endregion Helpers
}
