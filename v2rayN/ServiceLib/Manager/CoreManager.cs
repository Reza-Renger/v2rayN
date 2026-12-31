namespace ServiceLib.Manager;

/// <summary>
/// Core process processing class
/// </summary>
public class CoreManager
{
    private static readonly Lazy<CoreManager> _instance = new(() => new());
    public static CoreManager Instance => _instance.Value;
    private Config _config;

    [SupportedOSPlatform("windows")]
    private WindowsJobService? _processJob;

    private ProcessService? _processService;
    private ProcessService? _processPreService;
    private PsiphonService? _psiphon;
    /// <summary>The Psiphon run that carries <see cref="_psiphon"/> to a country that is blocked on this network.</summary>
    private PsiphonService? _psiphonEntry;
    /// <summary>A core of its own that carries Psiphon through the server of the user.</summary>
    private ProcessService? _psiphonCarrier;
    /// <summary>Countries that could not be reached directly since the app was started.</summary>
    private readonly HashSet<string> _blockedPsiphonRegions = [];
    private volatile bool _needsPsiphon;
    private bool _linuxSudo = false;
    private readonly SemaphoreSlim _coreGate = new(1, 1);
    private volatile bool _needsPreService;
    private volatile bool _tunStarted;
    private Func<bool, string, Task>? _updateFunc;
    private const string _tag = "CoreHandler";
    /// <summary>IF_TYPE_PROP_VIRTUAL of Windows, the type of Wintun and WireGuard adapters.</summary>
    private const int VirtualAdapterType = 53;

    /// <summary>
    /// Why the last start failed; null after a successful one.
    /// </summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Another VPN that was carrying the traffic when TUN mode was started.
    /// </summary>
    public string? OtherVpn { get; private set; }

    /// <summary>
    /// True when every process that the connection needs is alive, including a separate TUN core.
    /// </summary>
    public bool IsRunning => IsAlive(_processService) && (!_needsPreService || IsAlive(_processPreService))
        && (!_needsPsiphon || IsPsiphonRunning);

    /// <summary>
    /// True when the running connection was started with a TUN adapter.
    /// </summary>
    public bool IsTunActive => _tunStarted && IsRunning;

    /// <summary>
    /// True when a core ended although nobody stopped it.
    /// </summary>
    public bool HasCrashed => _processService is not null && !IsRunning;

    private static bool IsAlive(ProcessService? process)
    {
        try
        {
            return process is { HasExited: false };
        }
        catch
        {
            // The process object can be disposed while the core is being replaced
            return false;
        }
    }

    /// <summary>
    /// True while Psiphon has a tunnel; it repairs a lost one by itself.
    /// </summary>
    public bool IsPsiphonConnected => _psiphon is { IsConnected: true };

    public string? PsiphonRegion => _psiphon?.ServerRegion;

    /// <summary>The country in between, when the chosen one is reached through another Psiphon server.</summary>
    public string? PsiphonEntryRegion => _psiphonEntry?.ServerRegion;

    private bool IsPsiphonRunning => _psiphon is { IsRunning: true } && _psiphonEntry is null or { IsRunning: true }
        && (_psiphonCarrier is null || IsAlive(_psiphonCarrier));

    /// <summary>The server of the user that carries Psiphon; null for a direct connection.</summary>
    public string? PsiphonCarrierName { get; private set; }

    /// <summary>
    /// Tells a start that takes long that a newer one is waiting.
    /// </summary>
    public Func<bool>? IsSuperseded { get; set; }

    private bool ShouldGiveUp => UserStopped || IsSuperseded?.Invoke() == true;

    /// <summary>
    /// Set while the user keeps the connection off, so that background work does not bring it back.
    /// </summary>
    public bool UserStopped { get; set; }

    public async Task Init(Config config, Func<bool, string, Task> updateFunc)
    {
        _config = config;
        _updateFunc = updateFunc;

        //Copy the bin folder to the storage location (for init)
        if (Environment.GetEnvironmentVariable(Global.LocalAppData) == "1")
        {
            var fromPath = Utils.GetBaseDirectory("bin");
            var toPath = Utils.GetBinPath("");
            if (fromPath != toPath)
            {
                FileUtils.CopyDirectory(fromPath, toPath, true, false);
            }
        }

        if (Utils.IsNonWindows())
        {
            var coreInfo = CoreInfoManager.Instance.GetCoreInfo();
            foreach (var it in coreInfo)
            {
                if (it.CoreType == ECoreType.v2rayN)
                {
                    if (Utils.UpgradeAppExists(out var upgradeFileName))
                    {
                        await Utils.SetLinuxChmod(upgradeFileName);
                    }
                    continue;
                }

                foreach (var name in it.CoreExes)
                {
                    var exe = Utils.GetBinPath(Utils.GetExeName(name), it.CoreType.ToString());
                    if (File.Exists(exe))
                    {
                        await Utils.SetLinuxChmod(exe);
                    }
                }
            }
        }
    }

    /// <param name="mainContext">Resolved main context (with pre-socks ports already merged if applicable).</param>
    /// <param name="preContext">Optional pre-socks context passed to <see cref="CoreStartPreService"/>.</param>
    public async Task LoadCore(CoreConfigContext? mainContext, CoreConfigContext? preContext)
    {
        // Only one core set may exist, whoever asks for it.
        await _coreGate.WaitAsync();
        try
        {
            await LoadCoreLocked(mainContext, preContext);
        }
        finally
        {
            _coreGate.Release();
        }
    }

    private async Task LoadCoreLocked(CoreConfigContext? mainContext, CoreConfigContext? preContext)
    {
        LastError = null;
        OtherVpn = null;
        if (mainContext == null)
        {
            await StopProcesses();
            await FailAsync(ResUI.CheckServerSettings);
            return;
        }

        var node = mainContext.Node;
        var fileName = Utils.GetBinConfigPath(Global.CoreConfigFileName);
        var result = await CoreConfigHandler.GenerateClientConfig(mainContext, fileName);
        if (result.Success != true)
        {
            // The previous server must not stay connected under the name of the new one.
            await StopProcesses();
            await FailAsync(result.Msg.IsNullOrEmpty() ? ResUI.FailedGenDefaultConfiguration : result.Msg);
            return;
        }

        await UpdateFunc(false, $"{node.GetSummary()}");
        await UpdateFunc(false, $"{Utils.GetRuntimeInfo()}");
        await UpdateFunc(false, string.Format(ResUI.StartService, DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss")));
        var needsPsiphon = mainContext.AllProxiesMap.ContainsKey(PsiphonHandler.ServerId);
        // A tunnel that may have been opened through the old TUN adapter ends with it.
        // With an own server in front everything starts again, because that server may have been changed.
        var psiphonCarrier = needsPsiphon ? await PsiphonHandler.GetCarrierAsync(_config) : null;
        var keepPsiphon = needsPsiphon && !_tunStarted && IsPsiphonRunning
            && psiphonCarrier is null && _psiphonCarrier is null
            && _psiphon?.Region == (_config.PsiphonItem?.Region ?? string.Empty);
        await StopProcesses(keepPsiphon);
        await Task.Delay(100);

        var isTun = mainContext.IsTunEnabled || preContext?.IsTunEnabled == true;
        if (Utils.IsWindows() && isTun)
        {
            // An adapter left over from a crash would block the new one.
            await WindowsUtils.RemoveTunDevice();
            OtherVpn = FindOtherVpn();
            if (OtherVpn is not null)
            {
                await UpdateFunc(true, string.Format(ResUI.GbOtherVpn, OtherVpn));
            }
        }

        if (needsPsiphon && !await StartPsiphonAsync(psiphonCarrier))
        {
            var reason = LastError;
            await StopProcesses();
            if (!ShouldGiveUp)
            {
                await FailAsync(reason ?? ResUI.FailedToRunCore);
            }
            return;
        }
        _needsPsiphon = needsPsiphon;

        var started = await StartProcesses(mainContext, preContext, isTun);
        if (!started && isTun && Utils.IsWindows() && !UserStopped)
        {
            // Windows sometimes needs a moment to let go of the previous adapter.
            await UpdateFunc(false, $"{LastError} {ResUI.GbTunRetry}");
            await StopProcesses(needsPsiphon);
            await Task.Delay(1500);
            await WindowsUtils.RemoveTunDevice();
            _needsPsiphon = needsPsiphon;
            started = await StartProcesses(mainContext, preContext, isTun);
        }
        if (!started)
        {
            await StopProcesses();
            if (!UserStopped)
            {
                var reason = LastError ?? ResUI.FailedToRunCore;
                await FailAsync(isTun ? $"{ResUI.GbTunFailed} {reason}" : reason);
            }
            return;
        }

        AppManager.Instance.RunningCoreType = preContext?.RunCoreType ?? mainContext.RunCoreType;
        await UpdateFunc(true, $"{node.GetSummary()}");
    }

    /// <summary>
    /// Psiphon needs its first tunnel before a core can use it.
    /// </summary>
    private async Task<bool> StartPsiphonAsync(ProfileItem? carrier)
    {
        if (_psiphon is null)
        {
            var port = PsiphonHandler.Port;
            if (IsPortOpen(port))
            {
                PsiphonHandler.ResetPort();
                LastError = string.Format(ResUI.GbPortBusy, port);
                return false;
            }
            var region = _config.PsiphonItem?.Region ?? string.Empty;
            if (carrier is not null)
            {
                return await StartPsiphonThroughServerAsync(carrier, region, port);
            }
            if (region.IsNotEmpty())
            {
                return await StartPsiphonRegionAsync(region, port);
            }
            _psiphon = new PsiphonService(region, _updateFunc);
            LastError = await _psiphon.StartAsync(port, AddProcessJob);
            if (LastError is not null)
            {
                return false;
            }
        }
        if (await _psiphon.WaitAsync(Global.PsiphonStartTimeout, () => ShouldGiveUp))
        {
            return true;
        }
        LastError = await DescribeExitAsync(_psiphon.Process)
            ?? string.Format(ResUI.GbPsiphonBlocked, Global.PsiphonStartTimeout.TotalSeconds);
        return false;
    }

    /// <summary>
    /// Psiphon connects to its servers through the server of the user. That one runs in a core of its own,
    /// because the main core needs Psiphon to be ready first.
    /// </summary>
    private async Task<bool> StartPsiphonThroughServerAsync(ProfileItem server, string region, int port)
    {
        await UpdateFunc(false, string.Format(ResUI.GbPsiphonCarrier, server.Remarks));
        var item = new ServerTestItem
        {
            IndexId = server.IndexId,
            Address = server.Address,
            ConfigType = server.ConfigType,
            Profile = server,
            CoreType = AppManager.Instance.GetCoreType(server, server.ConfigType),
        };
        _psiphonCarrier = await LoadCoreConfigSpeedtest(item);
        PsiphonCarrierName = server.Remarks;
        if (!await WaitForPortAsync(_psiphonCarrier, item.Port))
        {
            LastError = await DescribeExitAsync(_psiphonCarrier) ?? ResUI.FailedToRunCore;
            return false;
        }

        _psiphon = new PsiphonService(region, _updateFunc, upstreamPort: item.Port);
        LastError = await _psiphon.StartAsync(port, AddProcessJob);
        if (LastError is not null)
        {
            return false;
        }
        if (await _psiphon.WaitAsync(Global.PsiphonStartTimeout, () => ShouldGiveUp || !IsAlive(_psiphonCarrier)))
        {
            return true;
        }
        LastError = await DescribeExitAsync(_psiphon.Process)
            ?? await DescribeExitAsync(_psiphonCarrier)
            ?? string.Format(ResUI.GbPsiphonTimeout, Global.PsiphonStartTimeout.TotalSeconds);
        return false;
    }

    /// <summary>
    /// Many networks block the servers of most countries. When the chosen country does not answer directly,
    /// it is reached through whichever Psiphon server does. That one is started at the same time, so that
    /// the direct attempt costs little.
    /// </summary>
    private async Task<bool> StartPsiphonRegionAsync(string region, int port)
    {
        var started = DateTime.UtcNow;
        var entryPort = PsiphonHandler.FindFreePort();
        _psiphonEntry = new PsiphonService(string.Empty, _updateFunc, "psiphon-entry");
        LastError = await _psiphonEntry.StartAsync(entryPort, AddProcessJob);
        if (LastError is not null)
        {
            return false;
        }

        if (!_blockedPsiphonRegions.Contains(region))
        {
            _psiphon = new PsiphonService(region, _updateFunc);
            LastError = await _psiphon.StartAsync(port, AddProcessJob);
            if (LastError is not null)
            {
                return false;
            }
            var isConnected = await _psiphon.WaitAsync(Global.PsiphonDirectTimeout, () => ShouldGiveUp);
            if (isConnected)
            {
                var unused = _psiphonEntry;
                _psiphonEntry = null;
                await StopPsiphonAsync(unused);
                return true;
            }
            if (ShouldGiveUp)
            {
                return false;
            }
            await StopPsiphonAsync(_psiphon);
            _psiphon = null;
        }

        if (!await _psiphonEntry.WaitAsync(Global.PsiphonStartTimeout, () => ShouldGiveUp))
        {
            LastError = await DescribeExitAsync(_psiphonEntry.Process) ?? DescribePsiphonTimeout(started);
            return false;
        }
        // Only now is it known that the network lets Psiphon through and the country is the problem.
        _blockedPsiphonRegions.Add(region);
        await UpdateFunc(false, string.Format(ResUI.GbPsiphonRelay, PsiphonHandler.GetRegionName(region)));
        _psiphon = new PsiphonService(region, _updateFunc, upstreamPort: entryPort, keepAlive: true);
        LastError = await _psiphon.StartAsync(port, AddProcessJob);
        if (LastError is not null)
        {
            return false;
        }
        if (await _psiphon.WaitAsync(Global.PsiphonStartTimeout, () => ShouldGiveUp || _psiphonEntry is not { IsRunning: true }))
        {
            return true;
        }
        LastError = await DescribeExitAsync(_psiphon.Process)
            ?? await DescribeExitAsync(_psiphonEntry.Process)
            ?? DescribePsiphonTimeout(started);
        return false;
    }

    private static string DescribePsiphonTimeout(DateTime started)
    {
        return string.Format(ResUI.GbPsiphonBlocked, (int)(DateTime.UtcNow - started).TotalSeconds);
    }

    private static async Task StopPsiphonAsync(PsiphonService psiphon)
    {
        await psiphon.StopAsync();
        psiphon.Dispose();
    }

    private async Task FailAsync(string reason)
    {
        LastError = reason;
        Logging.SaveLog($"{_tag}: {reason}");
        await UpdateFunc(true, reason);
    }

    private async Task<bool> StartProcesses(CoreConfigContext mainContext, CoreConfigContext? preContext, bool isTun)
    {
        if (UserStopped)
        {
            return false;
        }
        LastError = null;
        var port = GetExpectedPort(mainContext, preContext);
        if (port is { } wanted && IsPortOpen(wanted))
        {
            // Without this check the port of the other program would look like our own core.
            LastError = string.Format(ResUI.GbPortBusy, wanted);
            return false;
        }
        _needsPreService = preContext is not null;
        _tunStarted = isTun;
        if (!await CoreStart(mainContext))
        {
            return false;
        }

        if (!await WaitForCoreAsync(_processService, port))
        {
            return false;
        }
        if (!await CoreStartPreService(preContext))
        {
            return false;
        }
        if (preContext is { IsTunEnabled: false }
            && !await WaitForCoreAsync(_processPreService, AppManager.Instance.GetLocalPort(EInboundProtocol.socks)))
        {
            return false;
        }

        if (isTun && Utils.IsWindows() && !await WaitForTunAdapter())
        {
            LastError = await DescribeCrashAsync()
                ?? string.Format(ResUI.GbTunNoAdapter, Global.CoreStartTimeout.TotalSeconds);
            return false;
        }
        if (isTun)
        {
            KillSwitchHandler.AllowTunnel();
        }
        if (!IsRunning)
        {
            LastError = await DescribeCrashAsync();
            return false;
        }
        return !UserStopped;
    }

    /// <summary>
    /// The core reports a failed adapter only by exiting a few seconds later, so watch both.
    /// </summary>
    private async Task<bool> WaitForTunAdapter()
    {
        var end = DateTime.UtcNow.Add(Global.CoreStartTimeout);
        while (DateTime.UtcNow < end && IsRunning && !UserStopped)
        {
            try
            {
                if (NetworkInterface.GetAllNetworkInterfaces().Any(t =>
                        IsOwnTun(t.Name) && t.OperationalStatus is not (OperationalStatus.Down or OperationalStatus.NotPresent)))
                {
                    return true;
                }
            }
            catch (NetworkInformationException)
            {
                // The list can change while it is read
            }
            await Task.Delay(250);
        }
        return false;
    }

    public async Task<ProcessService?> LoadCoreConfigSpeedtest(List<ServerTestItem> selecteds)
    {
        var coreType = selecteds.FirstOrDefault()?.CoreType == ECoreType.sing_box ? ECoreType.sing_box : ECoreType.Xray;
        var fileName = string.Format(Global.CoreSpeedtestConfigFileName, Utils.GetGuid(false));
        var configPath = Utils.GetBinConfigPath(fileName);
        var result = await CoreConfigHandler.GenerateClientSpeedtestConfig(_config, configPath, selecteds, coreType);
        await UpdateFunc(false, result.Msg);
        if (result.Success != true)
        {
            return null;
        }

        await UpdateFunc(false, string.Format(ResUI.StartService, DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss")));
        await UpdateFunc(false, configPath);

        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        return await RunProcess(coreInfo, fileName, true, false);
    }

    public async Task<ProcessService?> LoadCoreConfigSpeedtest(ServerTestItem testItem)
    {
        var node = await ConfigDbQuery.GetProfileItem(testItem.IndexId);
        if (node is null)
        {
            return null;
        }

        var fileName = string.Format(Global.CoreSpeedtestConfigFileName, Utils.GetGuid(false));
        var configPath = Utils.GetBinConfigPath(fileName);
        var (context, _) = await CoreConfigContextBuilder.Build(_config, node);
        var result = await CoreConfigHandler.GenerateClientSpeedtestConfig(_config, context, testItem, configPath);
        if (result.Success != true)
        {
            return null;
        }

        var coreType = context.RunCoreType;
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);
        return await RunProcess(coreInfo, fileName, true, false);
    }

    public async Task CoreStop()
    {
        // A start that hangs must not block closing the app; the job object ends its processes then.
        var entered = await _coreGate.WaitAsync(TimeSpan.FromSeconds(15));
        try
        {
            var hadTun = _tunStarted;
            await StopProcesses();
            if (hadTun && Utils.IsWindows() && Utils.IsAdministrator())
            {
                await WindowsUtils.RemoveTunDevice();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            if (entered)
            {
                _coreGate.Release();
            }
        }
    }

    private async Task StopProcesses(bool keepPsiphon = false)
    {
        try
        {
            if (_linuxSudo)
            {
                await CoreAdminManager.Instance.KillProcessAsLinuxSudo();
                _linuxSudo = false;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }

        // The TUN core goes first: without it the normal routes are back at once.
        var pre = _processPreService;
        var main = _processService;
        _processPreService = null;
        _processService = null;
        _needsPreService = false;
        _tunStarted = false;
        await StopProcess(pre);
        await StopProcess(main);

        _needsPsiphon = false;
        if (keepPsiphon)
        {
            return;
        }
        var exit = _psiphon;
        var entry = _psiphonEntry;
        _psiphon = null;
        _psiphonEntry = null;
        if (exit is not null)
        {
            await StopPsiphonAsync(exit);
        }
        if (entry is not null)
        {
            await StopPsiphonAsync(entry);
        }
        var carrier = _psiphonCarrier;
        _psiphonCarrier = null;
        PsiphonCarrierName = null;
        await StopProcess(carrier);
    }

    private static async Task StopProcess(ProcessService? process)
    {
        if (process is null)
        {
            return;
        }
        try
        {
            await process.StopAsync();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        process.Dispose();
    }

    #region Private

    private async Task<bool> CoreStart(CoreConfigContext context)
    {
        var node = context.Node;
        var coreType = AppManager.Instance.GetCoreType(node, node.ConfigType);
        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(coreType);

        var displayLog = node.ConfigType != EConfigType.Custom || node.DisplayLog;
        var proc = await RunProcess(coreInfo, Global.CoreConfigFileName, displayLog, true, context.IsTunEnabled);
        if (proc is null)
        {
            return false;
        }
        _processService = proc;
        return true;
    }

    private async Task<bool> CoreStartPreService(CoreConfigContext? preContext)
    {
        if (preContext is null)
        {
            return true;
        }

        if (_processService is not { HasExited: false })
        {
            LastError = await DescribeCrashAsync() ?? ResUI.FailedToRunCore;
            return false;
        }

        var preCoreType = preContext.Node?.CoreType ?? ECoreType.sing_box;
        var fileName = Utils.GetBinConfigPath(Global.CorePreConfigFileName);
        var result = await CoreConfigHandler.GenerateClientConfig(preContext, fileName);
        if (!result.Success)
        {
            // Previously this result was ignored, so a missing/invalid
            // configPre.json made Linux TUN fail without any actionable error.
            LastError = result.Msg.IsNullOrEmpty() ? ResUI.FailedGenDefaultConfiguration : result.Msg;
            return false;
        }

        var coreInfo = CoreInfoManager.Instance.GetCoreInfo(preCoreType);
        var proc = await RunProcess(coreInfo, Global.CorePreConfigFileName, true, true, preContext.IsTunEnabled);
        if (proc is null)
        {
            return false;
        }

        _processPreService = proc;
        return true;
    }

    private async Task UpdateFunc(bool notify, string msg)
    {
        await _updateFunc?.Invoke(notify, msg);
    }

    /// <summary>
    /// The local port that has to open before the core can serve anyone; null when only the user's own file knows it.
    /// </summary>
    private static int? GetExpectedPort(CoreConfigContext mainContext, CoreConfigContext? preContext)
    {
        if (preContext is not null)
        {
            return preContext.Node.Port;
        }
        return mainContext.Node.ConfigType == EConfigType.Custom
            ? null
            : AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
    }

    public static bool IsPortOpen(int port)
    {
        try
        {
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(t => t.Port == port
                && (IPAddress.IsLoopback(t.Address) || t.Address.Equals(IPAddress.Any) || t.Address.Equals(IPAddress.IPv6Any)));
        }
        catch (NetworkInformationException)
        {
            // The table can change while it is read
            return false;
        }
    }

    /// <summary>
    /// Waits until the core listens on the port. Ends early when the core has stopped.
    /// </summary>
    public static async Task<bool> WaitForPortAsync(ProcessService? process, int port, CancellationToken ct = default)
    {
        var end = DateTime.UtcNow.Add(Global.CoreStartTimeout);
        while (DateTime.UtcNow < end && IsAlive(process))
        {
            if (IsPortOpen(port))
            {
                return true;
            }
            await Task.Delay(100, ct);
        }
        return false;
    }

    private async Task<bool> WaitForCoreAsync(ProcessService? process, int? port)
    {
        if (port is not > 0)
        {
            return true;
        }
        if (await WaitForPortAsync(process, port.Value))
        {
            return true;
        }
        LastError = await DescribeExitAsync(process)
            ?? string.Format(ResUI.GbPortNotReady, port, Global.CoreStartTimeout.TotalSeconds);
        return false;
    }

    /// <summary>
    /// Explains why a core ended by itself; null when none did.
    /// </summary>
    public async Task<string?> DescribeCrashAsync()
    {
        return await DescribeExitAsync(_processService)
            ?? await DescribeExitAsync(_processPreService)
            ?? await DescribeExitAsync(_psiphon?.Process)
            ?? await DescribeExitAsync(_psiphonEntry?.Process)
            ?? await DescribeExitAsync(_psiphonCarrier);
    }

    private static async Task<string?> DescribeExitAsync(ProcessService? process)
    {
        if (process is null || await process.GetExitReportAsync() is not { } report)
        {
            return null;
        }
        // The last lines go to the log file too, because the Logs page is empty after a restart.
        Logging.SaveLog($"{_tag}: core ended with code {report.ExitCode}{Environment.NewLine}{string.Join(Environment.NewLine, report.Output)}");
        return string.Format(ResUI.GbCoreExited, report.ExitCode, PickReason(report.Output));
    }

    /// <summary>
    /// The line of the core output that tells the user most about a failure.
    /// </summary>
    public static string PickReason(IEnumerable<string> output)
    {
        var lines = output.Select(t => Regex.Replace(t, @"\x1B\[[0-9;]*m", string.Empty).Trim())
            .Where(t => t.IsNotEmpty())
            .ToList();
        return lines.LastOrDefault(t => t.Contains("FATAL") || t.Contains("Failed to start") || t.Contains("panic:"))
            ?? lines.LastOrDefault(t => t.Contains("fail", StringComparison.OrdinalIgnoreCase) || t.Contains("error", StringComparison.OrdinalIgnoreCase))
            ?? lines.LastOrDefault()
            ?? "-";
    }

    /// <summary>
    /// The name of another VPN that owns the default route. Direct traffic of a TUN core leaves through
    /// the real network card, which such a VPN usually blocks.
    /// </summary>
    private static string? FindOtherVpn()
    {
        try
        {
            using var udp = new UdpClient(AddressFamily.InterNetwork);
            // Only looks up the route; nothing is sent.
            udp.Connect(IPAddress.Parse("1.1.1.1"), 53);
            var local = (udp.Client.LocalEndPoint as IPEndPoint)?.Address;
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(t => t.NetworkInterfaceType != NetworkInterfaceType.Ppp && !IsOwnTun(t.Name))
                .FirstOrDefault(t => t.GetIPProperties() is { } ip
                    && ip.UnicastAddresses.Any(a => a.Address.Equals(local))
                    && (ip.GatewayAddresses.Count == 0 || (int)t.NetworkInterfaceType == VirtualAdapterType))?.Name;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return null;
        }
    }

    /// <summary>
    /// The adapter of another program that runs sing-box in TUN mode. Each of the two closes DNS for every
    /// adapter except its own, so with both of them no name can be found and no page opens.
    /// </summary>
    public static string? FindConflictingTun()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(t => t.OperationalStatus == OperationalStatus.Up
                    && IsConflictingTun(t.Name, t.Description, t.GetIPProperties().GatewayAddresses.Count > 0))?.Name;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            return null;
        }
    }

    /// <param name="hasGateway">Only an adapter with a gateway takes the traffic of the whole computer.</param>
    public static bool IsConflictingTun(string name, string description, bool hasGateway)
    {
        return hasGateway && !IsOwnTun(name) && description.StartsWith("sing-tun", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsOwnTun(string name)
    {
        return name.StartsWith("singbox_tun") || name.StartsWith("xray_tun");
    }

    #endregion Private

    #region Process

    /// <summary>
    ///     Decides whether a core launch must be elevated on non-Windows platforms.
    ///     The TUN state comes from the immutable <see cref="CoreConfigContext" /> snapshot that
    ///     generated the config, never from the live mutable config: the generated config and the
    ///     launch mode must always agree, even if TUN is toggled while a reload is in flight.
    /// </summary>
    public static bool ShouldRunAsSudo(bool isTunLaunch, ECoreType? coreType, bool isNonWindows)
    {
        return isTunLaunch
            && coreType is ECoreType.sing_box or ECoreType.mihomo or ECoreType.Xray
            && isNonWindows;
    }

    private async Task<ProcessService?> RunProcess(CoreInfo? coreInfo, string configPath, bool displayLog, bool mayNeedSudo, bool isTunLaunch = false)
    {
        var fileName = CoreInfoManager.Instance.GetCoreExecFile(coreInfo, out var msg);
        if (fileName.IsNullOrEmpty())
        {
            await ReportStartErrorAsync(msg, mayNeedSudo);
            return null;
        }

        try
        {
            if (mayNeedSudo
                && ShouldRunAsSudo(isTunLaunch, coreInfo.CoreType, Utils.IsNonWindows()))
            {
                _linuxSudo = true;
                await CoreAdminManager.Instance.Init(_config, _updateFunc);
                return await CoreAdminManager.Instance.RunProcessAsLinuxSudo(fileName, coreInfo, configPath);
            }

            return await RunProcessNormal(fileName, coreInfo, configPath, displayLog);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            await ReportStartErrorAsync(ex.Message, mayNeedSudo);
            return null;
        }
    }

    /// <param name="forConnection">False for the short-lived cores of the tests, which must not touch the connection state.</param>
    private async Task ReportStartErrorAsync(string msg, bool forConnection)
    {
        if (forConnection)
        {
            // Shown once by the caller, after a possible second attempt.
            LastError = msg;
            return;
        }
        await UpdateFunc(false, msg);
    }

    private async Task<ProcessService?> RunProcessNormal(string fileName, CoreInfo? coreInfo, string configPath, bool displayLog)
    {
        var environmentVars = new Dictionary<string, string>();
        foreach (var kv in coreInfo.Environment)
        {
            environmentVars[kv.Key] = string.Format(kv.Value, coreInfo.AbsolutePath ? Utils.GetBinConfigPath(configPath).AppendQuotes() : configPath);
        }

        var procService = new ProcessService(
            fileName: fileName,
            arguments: string.Format(coreInfo.Arguments, coreInfo.AbsolutePath ? Utils.GetBinConfigPath(configPath).AppendQuotes() : configPath),
            workingDirectory: Utils.GetBinConfigPath(),
            displayLog: displayLog,
            redirectInput: false,
            environmentVars: environmentVars,
            updateFunc: _updateFunc
        );

        await procService.StartAsync();

        await Task.Delay(100);

        if (procService is null or { HasExited: true })
        {
            throw new Exception(await DescribeExitAsync(procService) ?? ResUI.FailedToRunCore);
        }
        AddProcessJob(procService.Handle);

        return procService;
    }

    private void AddProcessJob(nint processHandle)
    {
        if (Utils.IsWindows())
        {
            _processJob ??= new();
            try
            {
                _processJob?.AddProcess(processHandle);
            }
            catch { }
        }
    }

    #endregion Process
}
