namespace ServiceLib.Services;

/// <summary>
/// One run of the official Psiphon console client (psiphon-tunnel-core).
/// </summary>
/// <param name="region">Two-letter country of the exit; empty for the fastest one</param>
/// <param name="updateFunc">Receives the log lines</param>
/// <param name="name">Name of the settings file and the data folder; two runs cannot share them</param>
/// <param name="upstreamPort">Local SOCKS port of another run, through which this one reaches its servers</param>
/// <param name="keepAlive">The other run is Psiphon too, which closes silent connections</param>
public sealed class PsiphonService(string? region, Func<bool, string, Task>? updateFunc, string name = "psiphon", int? upstreamPort = null, bool keepAlive = false) : IDisposable
{
    // The public values of the open source client; they are not secrets and need no contract.
    private const string PublicId = "FFFFFFFFFFFFFFFF";
    private const string ServerListUrl = "https://s3.amazonaws.com//psiphon/web/mjr4-p23r-puwl/server_list_compressed";
    private const string ServerListKey = "MIICIDANBgkqhkiG9w0BAQEFAAOCAg0AMIICCAKCAgEAt7Ls+/39r+T6zNW7GiVpJfzq/xvL9SBH5rIFnk0RXYEYavax3WS6HOD35eTAqn8AniOwiH+DOkvgSKF2caqk/y1dfq47Pdymtwzp9ikpB1C5OfAysXzBiwVJlCdajBKvBZDerV1cMvRzCKvKwRmvDmHgphQQ7WfXIGbRbmmk6opMBh3roE42KcotLFtqp0RRwLtcBRNtCdsrVsjiI1Lqz/lH+T61sGjSjQ3CHMuZYSQJZo/KrvzgQXpkaCTdbObxHqb6/+i1qaVOfEsvjoiyzTxJADvSytVtcTjijhPEV6XskJVHE1Zgl+7rATr/pDQkw6DPCNBS1+Y6fy7GstZALQXwEDN/qhQI9kWkHijT8ns+i1vGg00Mk/6J75arLhqcodWsdeG/M/moWgqQAnlZAGVtJI1OgeF5fsPpXu4kctOfuZlGjVZXQNW34aOzm8r8S0eVZitPlbhcPiR4gT/aSMz/wd8lZlzZYsje/Jr8u/YtlwjjreZrGRmG8KMOzukV3lLmMppXFMvl4bxv6YFEmIuTsOhbLTwFgh7KYNjodLj/LsqRVfwz31PgWQFTEPICV7GCvgVlPRxnofqKSjgTWI4mxDhBpVcATvaoBl1L/6WLbFvBsoAUBItWwctO2xalKxF5szhGm8lccoc5MZr8kfE0uxMgsxz4er68iCID+rsCAQM=";

    private static readonly string[] _hiddenNotices = ["Homepage", "BytesTransferred", "AvailableEgressRegions"];
    private ProcessService? _process;
    private volatile bool _connected;
    private readonly CancellationTokenSource _keepAlive = new();

    public string Region { get; } = region ?? string.Empty;

    /// <summary>The country that the traffic leaves from, once it is known.</summary>
    public string? ServerRegion { get; private set; }

    public bool IsRunning
    {
        get
        {
            try
            {
                return _process is { HasExited: false };
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    public bool IsConnected => _connected && IsRunning;

    public ProcessService? Process => _process;

    /// <returns>The reason why it could not be started, or null</returns>
    public async Task<string?> StartAsync(int port, Action<nint> onStarted)
    {
        var fileName = CoreInfoManager.Instance.GetCoreExecFile(CoreInfoManager.Instance.GetCoreInfo(ECoreType.psiphon), out var error);
        if (fileName.IsNullOrEmpty())
        {
            return error;
        }
        try
        {
            var folder = Directory.CreateDirectory(Utils.GetBinConfigPath(name)).FullName;
            var configPath = Utils.GetBinConfigPath($"{name}.json");
            await File.WriteAllTextAsync(configPath, CreateConfig(Region, port, folder, upstreamPort));
            _process = new ProcessService(
                fileName: fileName,
                arguments: $"-config {configPath.AppendQuotes()}",
                workingDirectory: folder,
                displayLog: true,
                redirectInput: false,
                environmentVars: null,
                updateFunc: OnOutputAsync);
            await _process.StartAsync();
            onStarted(_process.Handle);
            if (keepAlive)
            {
                _ = KeepAliveAsync(port, _keepAlive.Token);
            }
            return null;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("PsiphonService", ex);
            return ex.Message;
        }
    }

    public static string CreateConfig(string region, int port, string folder, int? upstreamPort = null)
    {
        var config = new Dictionary<string, object>
        {
            ["PropagationChannelId"] = PublicId,
            ["SponsorId"] = PublicId,
            ["ClientVersion"] = "1",
            ["EgressRegion"] = region,
            ["LocalSocksProxyPort"] = port,
            ["DisableLocalHTTPProxy"] = true,
            ["DataRootDirectory"] = folder,
            ["RemoteServerListUrl"] = ServerListUrl,
            ["RemoteServerListDownloadFilename"] = "remote_server_list",
            ["RemoteServerListSignaturePublicKey"] = ServerListKey,
            // Goes on trying; the app decides when to give up.
            ["EstablishTunnelTimeoutSeconds"] = 0,
            ["EmitDiagnosticNotices"] = false,
        };
        if (upstreamPort is not null)
        {
            config["UpstreamProxyURL"] = $"socks5://{Global.Loopback}:{upstreamPort}";
        }
        return JsonUtils.Serialize(config);
    }

    /// <summary>
    /// The outer tunnel closes a connection that is silent for about half a minute, and the inner tunnel is one
    /// connection to it. A tiny request now and then keeps it open.
    /// </summary>
    private async Task KeepAliveAsync(int port, CancellationToken token)
    {
        using var client = new HttpClient(new SocketsHttpHandler
        {
            Proxy = new WebProxy($"socks5://{Global.Loopback}:{port}"),
            UseProxy = true,
        })
        {
            Timeout = TimeSpan.FromSeconds(8),
        };
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), token);
                if (!IsConnected)
                {
                    continue;
                }
                try
                {
                    using var response = await client.GetAsync("http://cp.cloudflare.com/generate_204", token);
                }
                catch (Exception) when (!token.IsCancellationRequested)
                {
                    // Psiphon notices a lost tunnel and repairs it.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped
        }
    }

    /// <summary>
    /// Waits for the first tunnel. Ends early when the program stops or <paramref name="isCancelled"/> says so.
    /// </summary>
    public async Task<bool> WaitAsync(TimeSpan timeout, Func<bool> isCancelled)
    {
        var end = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < end && IsRunning && !isCancelled())
        {
            if (_connected)
            {
                return true;
            }
            await Task.Delay(200);
        }
        return false;
    }

    public async Task StopAsync()
    {
        _connected = false;
        _keepAlive.Cancel();
        if (_process is null)
        {
            return;
        }
        try
        {
            await _process.StopAsync();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("PsiphonService", ex);
        }
    }

    public void Dispose()
    {
        _keepAlive.Dispose();
        _process?.Dispose();
    }

    /// <summary>
    /// Psiphon reports its state as one JSON object per line.
    /// </summary>
    public static (string Type, JsonNode? Data)? ParseNotice(string line)
    {
        try
        {
            return JsonNode.Parse(line) is JsonObject notice && notice["noticeType"]?.GetValue<string>() is { } type
                ? (type, notice["data"])
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task OnOutputAsync(bool notify, string line)
    {
        if (updateFunc is null)
        {
            return;
        }
        if (ParseNotice(line) is not { } notice)
        {
            await updateFunc(false, line);
            return;
        }
        switch (notice.Type)
        {
            case "Tunnels":
                _connected = notice.Data?["count"]?.GetValue<int>() > 0;
                break;

            case "ConnectedServerRegion":
                ServerRegion = notice.Data?["serverRegion"]?.GetValue<string>();
                break;
        }
        if (!_hiddenNotices.Contains(notice.Type))
        {
            await updateFunc(false, $"Psiphon {notice.Type}: {notice.Data?.ToJsonString()}{Environment.NewLine}");
        }
    }
}
