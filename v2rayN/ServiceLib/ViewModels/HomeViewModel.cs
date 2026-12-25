namespace ServiceLib.ViewModels;

public partial class HomeViewModel : MyReactiveObject
{
    private const int HistorySeconds = 60;
    private readonly MainWindowViewModel _main;
    private readonly Lock _trafficLock = new();
    private readonly Queue<double> _downHistory = new();
    private readonly Queue<double> _upHistory = new();
    private long _pendingUp;
    private long _pendingDown;
    private long _sessionUp;
    private long _sessionDown;
    private DateTime? _connectedAt;
    private int _delay;
    private string? _exitCountry;
    private bool _customDns;
    private int _quickListVersion;

    public StatusBarViewModel StatusBar => _main.StatusBarViewModel;
    public BulkObservableCollection<HomeServerItem> QuickServers { get; } = [];
    public List<PsiphonRegion> PsiphonRegions { get; } = PsiphonHandler.GetRegions();

    [Reactive] public partial EConnectionState State { get; set; }
    [Reactive] public partial string StateText { get; set; }
    [Reactive] public partial string ActionText { get; set; }
    [Reactive] public partial bool IsConnected { get; set; }
    [Reactive] public partial bool IsConnecting { get; set; }
    [Reactive] public partial bool HasDelay { get; set; }
    [Reactive] public partial bool IsReachable { get; set; }

    /// <summary>The core runs and an answer came back through the server.</summary>
    [Reactive] public partial bool IsOnline { get; set; }
    /// <summary>The kill switch holds the traffic because there is no connection.</summary>
    [Reactive] public partial bool IsBlocked { get; set; }
    [Reactive] public partial string DelayText { get; set; }
    [Reactive] public partial string ExitIpText { get; set; }
    [Reactive] public partial string StatusLine { get; set; }
    [Reactive] public partial string DetailLine { get; set; }
    [Reactive] public partial string DurationText { get; set; }
    [Reactive] public partial string ServerLine { get; set; }
    [Reactive] public partial string RoutingLine { get; set; }
    [Reactive] public partial string FooterLine { get; set; }
    [Reactive] public partial string CoreText { get; set; }
    [Reactive] public partial string ModeText { get; set; }
    [Reactive] public partial bool ChainEnabled { get; set; }
    /// <summary>Two servers are in use: the own two-stage connection, or Psiphon in front of the server.</summary>
    [Reactive] public partial bool ShowStages { get; set; }
    [Reactive] public partial bool PsiphonActive { get; set; }
    [Reactive] public partial string PsiphonText { get; set; }
    [Reactive] public partial string PsiphonActionText { get; set; }
    [Reactive] public partial bool PsiphonWithServer { get; set; }
    [Reactive] public partial bool PsiphonViaServer { get; set; }
    /// <summary>The selected server can carry Psiphon, and the opposite order is not chosen.</summary>
    [Reactive] public partial bool CanCarryPsiphon { get; set; }
    [Reactive] public partial PsiphonRegion? SelectedPsiphonRegion { get; set; }
    /// <summary>There is a server that can be used behind Psiphon.</summary>
    [Reactive] public partial bool HasOwnServer { get; set; }
    [Reactive] public partial string ChainEntryText { get; set; }
    [Reactive] public partial string ChainExitText { get; set; }
    [Reactive] public partial string? ChainEntryCountry { get; set; }
    [Reactive] public partial string? CountryCode { get; set; }
    [Reactive] public partial string DownSpeedText { get; set; }
    [Reactive] public partial string UpSpeedText { get; set; }
    [Reactive] public partial string DownTotalText { get; set; }
    [Reactive] public partial string UpTotalText { get; set; }
    [Reactive] public partial string SessionTotalText { get; set; }
    [Reactive] public partial IReadOnlyList<double>? DownHistory { get; set; }
    [Reactive] public partial IReadOnlyList<double>? UpHistory { get; set; }

    public HomeViewModel(MainWindowViewModel main)
    {
        _config = ConfigTextHandler.Config;
        _main = main;
        CoreText = string.Empty;
        ChainEntryText = ResUI.GbChainChoose;
        ChainExitText = ResUI.GbChainChoose;
        ChainEnabled = _config?.ChainItem?.Enabled == true;
        PsiphonWithServer = _config?.PsiphonItem?.WithServer == true;
        PsiphonViaServer = _config?.PsiphonItem?.ViaServer != false;
        SelectedPsiphonRegion = PsiphonRegions.Find(t => t.Code == (_config?.PsiphonItem?.Region ?? string.Empty)) ?? PsiphonRegions[0];
        ApplyState(EConnectionState.Disconnected);
        Tick();

        _main.ProfilesViewModel.ProfileItems.CollectionChanged += (_, _) =>
        {
            _ = RefreshQuickServersAsync();
            _ = RefreshChainAsync();
        };

        this.WhenAnyValue(x => x.ChainEnabled)
            .Skip(1)
            .SubscribeAsync(async enabled => await SetChainEnabledAsync(enabled));
        this.WhenAnyValue(x => x.PsiphonWithServer, x => x.PsiphonViaServer, x => x.SelectedPsiphonRegion)
            .Skip(1)
            .SubscribeAsync(async _ => await ApplyPsiphonOptionsAsync());
    }

    /// <summary>
    /// One click for people without any server: connects through Psiphon, or ends that connection.
    /// </summary>
    public async Task TogglePsiphonAsync()
    {
        if (_config is null)
        {
            return;
        }
        if (PsiphonHandler.IsEnabled(_config))
        {
            await _main.DisconnectAsync();
            await RefreshChainAsync();
            return;
        }
        await RefreshChainAsync();
        if (!HasOwnServer)
        {
            PsiphonWithServer = false;
        }
        var item = _config.PsiphonItem ??= new();
        item.WithServer = PsiphonWithServer;
        item.Enabled = true;
        await ConfigTextHandler.SaveConfig();
        await StatusBar.RefreshServersBiz();
        await RefreshChainAsync();
        UpdateTexts();
        await _main.ConnectAsync();
    }

    private async Task ApplyPsiphonOptionsAsync()
    {
        try
        {
            var region = SelectedPsiphonRegion?.Code;
            // The list has no selection for a moment while its page is closed.
            if (_config is null || region is null)
            {
                return;
            }
            var item = _config.PsiphonItem ??= new();
            if (item.WithServer == PsiphonWithServer && item.ViaServer == PsiphonViaServer && (item.Region ?? string.Empty) == region)
            {
                return;
            }
            item.WithServer = PsiphonWithServer;
            item.ViaServer = PsiphonViaServer;
            item.Region = region;
            await ConfigTextHandler.SaveConfig();
            await RefreshChainAsync();
            if (item.Enabled)
            {
                await StatusBar.RefreshServersBiz();
                await _main.Reload();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeViewModel", ex);
        }
    }

    public async Task PickChainEntryAsync()
    {
        if (PsiphonHandler.IsEnabled(_config))
        {
            return;
        }
        if (await SelectServerAsync(_config?.IndexId, _config?.ChainItem?.EntryId, ResUI.GbChainPickEntry) is { } entry && await SetChainEntryAsync(entry))
        {
            await ApplyChainAsync();
        }
    }

    public async Task PickChainExitAsync()
    {
        var entryId = ProxyChainHandler.GetEntryId(_config);
        if (await SelectServerAsync(entryId, _config?.IndexId, ResUI.GbChainPickExit) is not { } exit)
        {
            return;
        }
        if (exit.IndexId == entryId)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbChainSameServer);
            return;
        }
        WarnSameAddress(await ConfigDbQuery.GetProfileItem(entryId), exit);
        await SwitchServerAsync(exit.IndexId);
        await RefreshChainAsync();
    }

    private async Task SetChainEnabledAsync(bool enabled)
    {
        try
        {
            if (_config is null || (_config.ChainItem?.Enabled == true) == enabled)
            {
                return;
            }
            if (enabled)
            {
                if (!await StartChainAsync(_config))
                {
                    ChainEnabled = false;
                }
            }
            else
            {
                await StopChainAsync(_config);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeViewModel", ex);
        }
    }

    /// <summary>
    /// The server in use becomes the first stage and the one picked now the second.
    /// </summary>
    private async Task<bool> StartChainAsync(Config config)
    {
        var entry = await ConfigDbQuery.GetProfileItem(config.IndexId ?? string.Empty);
        // Notices of a subscription look like servers but have port 1
        if (entry is null || (entry.Port <= 1 && !entry.ConfigType.IsComplexType()))
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return false;
        }
        if (entry.ConfigType == EConfigType.Custom)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbChainUnsupported);
            return false;
        }
        if (await SelectServerAsync(entry.IndexId, config.ChainItem?.LastExitId, ResUI.GbChainPickExit) is not { } exit)
        {
            return false;
        }

        var chain = config.ChainItem ??= new();
        chain.EntryId = entry.IndexId;
        chain.LastExitId = exit.IndexId;
        chain.Enabled = true;
        await ConfigTextHandler.SaveConfig();
        WarnSameAddress(entry, exit);
        await _main.SwitchServerAsync(exit.IndexId);
        await RefreshChainAsync();
        return true;
    }

    /// <summary>
    /// Goes back to the server that was in use before the second stage was added.
    /// </summary>
    private async Task StopChainAsync(Config config)
    {
        var chain = config.ChainItem ??= new();
        chain.LastExitId = config.IndexId;
        chain.Enabled = false;
        if (await ConfigDbQuery.GetProfileItem(chain.EntryId ?? string.Empty) is { } entry && entry.IndexId != config.IndexId)
        {
            await ConfigTextHandler.SaveConfig();
            await _main.SwitchServerAsync(entry.IndexId);
            await RefreshChainAsync();
            return;
        }
        await ApplyChainAsync();
    }

    private async Task<bool> SetChainEntryAsync(ProfileItem entry)
    {
        if (_config is null)
        {
            return false;
        }
        if (entry.IndexId == _config.IndexId)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbChainSameServer);
            return false;
        }
        (_config.ChainItem ??= new()).EntryId = entry.IndexId;
        await ConfigTextHandler.SaveConfig();
        WarnSameAddress(entry, await ConfigDbQuery.GetProfileItem(_config.IndexId ?? string.Empty));
        return true;
    }

    private static void WarnSameAddress(ProfileItem? entry, ProfileItem? exit)
    {
        if (entry is not null && exit is not null && entry.Address.IsNotEmpty() && entry.Address == exit.Address)
        {
            NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbChainSameAddress);
        }
    }

    private async Task ApplyChainAsync()
    {
        await ConfigTextHandler.SaveConfig();
        await RefreshChainAsync();
        await _main.Reload();
    }

    private async Task RefreshChainAsync()
    {
        try
        {
            var entry = await ConfigDbQuery.GetProfileItem(ProxyChainHandler.GetEntryId(_config));
            var exit = await ConfigDbQuery.GetProfileItem(_config?.IndexId ?? string.Empty);
            HasOwnServer = exit is not null && exit.Port > 1 && exit.ConfigType != EConfigType.Custom;
            CanCarryPsiphon = PsiphonHandler.CanCarry(exit) && !PsiphonWithServer;
            ChainEntryText = entry?.Remarks ?? ResUI.GbChainChoose;
            ChainExitText = exit?.Remarks ?? ResUI.GbChainChoose;
            ChainEntryCountry = CountryDetector.Detect(entry?.Remarks);
            if (CoreText.IsNullOrEmpty() && exit is not null)
            {
                // The version is added once the core runs.
                CoreText = AppManager.Instance.GetCoreType(exit, exit.ConfigType).ToString().Replace("_", "-");
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeViewModel", ex);
        }
    }

    /// <param name="otherStageId">Hidden in the list, because both stages cannot be the same server.</param>
    private static async Task<ProfileItem?> SelectServerAsync(string? otherStageId, string? currentId, string title)
    {
        var picker = new ProfilesSelectViewModel { HiddenId = otherStageId, PreferredId = currentId, Title = title };
        // A complete configuration file cannot be one stage of a chain.
        picker.SetConfigTypeFilter([EConfigType.Custom], exclude: true);
        return await AppManager.Instance.WindowDialog.ShowDialogAsync(picker)
            ? await picker.GetProfileItem()
            : null;
    }

    public async Task ToggleConnectionAsync()
    {
        if (State is EConnectionState.Connected or EConnectionState.Connecting)
        {
            await _main.DisconnectAsync();
        }
        else
        {
            await _main.ConnectAsync();
        }
    }

    /// <summary>
    /// Gives up the connection and lets traffic out without the VPN.
    /// </summary>
    public async Task AllowInternetAsync()
    {
        await _main.DisconnectAsync();
    }

    public async Task SwitchServerAsync(string? indexId)
    {
        if (indexId.IsNotEmpty() && (indexId != _config?.IndexId || PsiphonHandler.IsAlone(_config)))
        {
            await _main.SwitchServerAsync(indexId);
        }
    }

    /// <summary>
    /// Switches to a server and connects, also when the user had disconnected before.
    /// </summary>
    public async Task ConnectToAsync(string? indexId)
    {
        if (indexId.IsNullOrEmpty())
        {
            return;
        }
        if (indexId == _config?.IndexId && !PsiphonHandler.IsAlone(_config))
        {
            // Already selected, but perhaps not connected
            if (State is EConnectionState.Disconnected or EConnectionState.Failed)
            {
                await _main.ConnectAsync();
            }
            return;
        }
        CoreManager.Instance.UserStopped = false;
        await _main.SwitchServerAsync(indexId);
    }

    public async Task ToggleFavoriteAsync(string? indexId)
    {
        if (_config is null || indexId.IsNullOrEmpty())
        {
            return;
        }
        var favorites = _config.UiItem.FavoriteServers ??= [];
        if (!favorites.Remove(indexId))
        {
            favorites.Add(indexId);
        }
        await ConfigTextHandler.SaveConfig();
        await RefreshQuickServersAsync();
    }

    public void SetState(EConnectionState state)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            ApplyState(state);
            if (state == EConnectionState.Connected)
            {
                _ = RefreshCoreInfoAsync();
            }
        });
    }

    public void SetAvailability(AvailabilityCheckResult? result)
    {
        if (result is null || State != EConnectionState.Connected)
        {
            return;
        }
        _delay = result.Time;
        _exitCountry = result.Info?.Country;
        DelayText = result.Time > 0 ? $"{result.Time} ms" : ResUI.GbNoResponse;
        HasDelay = true;
        IsReachable = result.Time > 0;
        IsOnline = IsReachable;
        StateText = IsReachable ? ResUI.GbConnected : ResUI.GbNoResponse;
        ExitIpText = result.Info?.ToDisplay() ?? "-";
        UpdateTexts();
    }

    /// <summary>
    /// Called from the statistics threads; values are in KB, as the statistics services report them.
    /// </summary>
    public void AddTraffic(long up, long down)
    {
        lock (_trafficLock)
        {
            _pendingUp += Math.Max(0, up);
            _pendingDown += Math.Max(0, down);
        }
    }

    /// <summary>
    /// Runs once per second on the UI thread.
    /// </summary>
    public void Tick()
    {
        long up;
        long down;
        lock (_trafficLock)
        {
            up = _pendingUp;
            down = _pendingDown;
            _pendingUp = 0;
            _pendingDown = 0;
        }

        if (State == EConnectionState.Connected && !CoreManager.Instance.IsRunning && !CoreManager.Instance.UserStopped)
        {
            ApplyState(EConnectionState.Failed);
            _ = _main.HandleConnectionLostAsync();
        }
        if (State != EConnectionState.Connected)
        {
            up = 0;
            down = 0;
        }

        _sessionUp += up;
        _sessionDown += down;
        DownSpeedText = $"{Utils.HumanFy(down)}/s";
        UpSpeedText = $"{Utils.HumanFy(up)}/s";
        DownTotalText = string.Format(ResUI.GbReceived, Utils.HumanFy(_sessionDown));
        SessionTotalText = Utils.HumanFy(_sessionUp + _sessionDown);
        UpTotalText = string.Format(ResUI.GbSent, Utils.HumanFy(_sessionUp));
        DownHistory = AddSample(_downHistory, down);
        UpHistory = AddSample(_upHistory, up);
        UpdateTexts();
    }

    public static string FormatDuration(TimeSpan duration)
    {
        return $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
    }

    private static double[] AddSample(Queue<double> history, double value)
    {
        history.Enqueue(value);
        while (history.Count > HistorySeconds)
        {
            history.Dequeue();
        }
        return history.ToArray();
    }

    private void UpdateTexts()
    {
        var mode = GetModeText();
        ModeText = mode;
        IsBlocked = State == EConnectionState.Failed && KillSwitchHandler.IsHolding(_config);
        if (State == EConnectionState.Failed)
        {
            StateText = IsBlocked ? ResUI.GbBlocked : ResUI.GbFailed;
        }
        StatusLine = IsConnected ? $"{StateText} · {mode}" : StateText;
        DurationText = _connectedAt is { } start ? FormatDuration(DateTime.UtcNow - start) : "00:00:00";
        DetailLine = IsConnected ? string.Format(ResUI.GbUptime, DurationText, ExitIpText) : string.Empty;

        UpdatePsiphonTexts();

        var parts = new List<string?> { StatusBar.RunningServerName, StatusBar.RunningServerType };
        if (HasDelay && _delay > 0)
        {
            parts.Add(string.Format(ResUI.GbLatency, _delay));
        }
        ServerLine = string.Join(" · ", parts.Where(t => t.IsNotEmpty()));
        CountryCode = CountryDetector.Detect(StatusBar.RunningServerName) ?? _exitCountry;

        var routing = StatusBar.SelectedRouting?.Remarks;
        RoutingLine = string.Format(ResUI.GbRoutingTotal, routing.IsNullOrEmpty() ? "-" : routing, Utils.HumanFy(_sessionUp + _sessionDown));

        var remoteDns = _config?.SimpleDNSItem?.RemoteDNS;
        var dns = _customDns
            ? ResUI.GbDnsCustom
            : DnsLabel.Describe(remoteDns.IsNullOrEmpty() ? Global.DomainRemoteDNSAddress.First() : remoteDns);
        FooterLine = string.Format(ResUI.GbFooter,
            string.Format(IsConnected ? ResUI.GbModeActive : ResUI.GbModeInactive, mode),
            dns,
            _config?.FailoverItem?.Enabled == true ? ResUI.GbEnabled : ResUI.GbDisabled,
            Environment.WorkingSet / 1024 / 1024);
    }

    private void UpdatePsiphonTexts()
    {
        PsiphonActive = PsiphonHandler.IsEnabled(_config);
        ShowStages = PsiphonActive ? PsiphonHandler.IsChained(_config) : ChainEnabled;
        PsiphonActionText = PsiphonActive ? ResUI.GbDisconnect : ResUI.GbConnect;
        if (!PsiphonActive || State == EConnectionState.Disconnected)
        {
            PsiphonText = ResUI.GbPsiphonDesc;
        }
        else if (State == EConnectionState.Failed)
        {
            PsiphonText = StateText;
        }
        else if (!IsConnected || !CoreManager.Instance.IsPsiphonConnected)
        {
            PsiphonText = ResUI.GbPsiphonConnecting;
        }
        else if (PsiphonHandler.IsChained(_config))
        {
            PsiphonText = string.Format(ResUI.GbPsiphonConnectedVia, ChainExitText);
        }
        else
        {
            var region = CoreManager.Instance.PsiphonRegion;
            PsiphonText = region.IsNullOrEmpty()
                ? ResUI.GbPsiphonConnected
                : $"{ResUI.GbPsiphonConnected} · {PsiphonHandler.GetRegionName(region)}";
            if (CoreManager.Instance.PsiphonCarrierName is { Length: > 0 } carrier)
            {
                PsiphonText = $"{PsiphonText} ({string.Format(ResUI.GbPsiphonThrough, carrier)})";
            }
            if (CoreManager.Instance.PsiphonEntryRegion is { Length: > 0 } entry)
            {
                PsiphonText = $"{PsiphonText} ({string.Format(ResUI.GbPsiphonThrough, PsiphonHandler.GetRegionName(entry))})";
            }
        }
    }

    private void ApplyState(EConnectionState state)
    {
        State = state;
        IsConnected = state == EConnectionState.Connected;
        IsConnecting = state == EConnectionState.Connecting;
        IsOnline = false;
        HasDelay = false;
        DelayText = "-";
        ExitIpText = "-";
        _delay = 0;
        _exitCountry = null;
        if (state == EConnectionState.Connected)
        {
            _connectedAt = DateTime.UtcNow;
            _sessionUp = 0;
            _sessionDown = 0;
        }
        else
        {
            _connectedAt = null;
        }
        StateText = state switch
        {
            EConnectionState.Connecting => ResUI.GbConnecting,
            // Only an answer through the server proves the connection; see SetAvailability.
            EConnectionState.Connected => ResUI.GbChecking,
            EConnectionState.Failed => ResUI.GbFailed,
            _ => ResUI.GbDisconnected
        };
        ActionText = state is EConnectionState.Connected or EConnectionState.Connecting
            ? ResUI.GbDisconnect
            : ResUI.GbConnect;
        UpdateTexts();
    }

    private async Task RefreshCoreInfoAsync()
    {
        try
        {
            var type = AppManager.Instance.RunningCoreType;
            var version = await Task.Run(() => CoreInfoManager.Instance.GetInstalledVersion(type));
            CoreText = $"{type.ToString().Replace("_", "-")} {version}".Trim();
            _customDns = (await ConfigDbQuery.GetDNSItem(type))?.Enabled == true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeViewModel", ex);
        }
    }

    /// <summary>
    /// Favorites of every group first, then the servers of the current group, fastest first.
    /// </summary>
    private async Task RefreshQuickServersAsync()
    {
        try
        {
            var version = ++_quickListVersion;
            var favorites = (_config?.UiItem.FavoriteServers ?? []).ToHashSet();
            var servers = _main.ProfilesViewModel.ProfileItems.ToList();

            var missing = favorites.Except(servers.Select(t => t.IndexId)).ToHashSet();
            if (missing.Count > 0)
            {
                var tested = new Dictionary<string, ProfileExItem>();
                foreach (var item in await ProfileExManager.Instance.GetProfileExs())
                {
                    tested[item.IndexId] = item;
                }
                foreach (var model in (await ConfigDbQuery.ProfileModels(string.Empty, string.Empty) ?? []).Where(t => missing.Contains(t.IndexId)))
                {
                    var result = tested.GetValueOrDefault(model.IndexId);
                    model.IsActive = model.IndexId == _config?.IndexId;
                    model.Delay = result?.Delay ?? 0;
                    model.DelayVal = model.Delay != 0 ? $"{model.Delay}" : string.Empty;
                    model.IpInfo = result?.IpInfo ?? string.Empty;
                    servers.Add(model);
                }
            }

            // A newer refresh started while the database was read.
            if (version != _quickListVersion)
            {
                return;
            }

            QuickServers.ReplaceRange(servers
                .Select(t => new HomeServerItem(t, favorites.Contains(t.IndexId)))
                .OrderByDescending(t => t.IsFavorite)
                .ThenBy(t => t.Profile.Delay > 0 ? t.Profile.Delay : int.MaxValue)
                .ToList());
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeViewModel", ex);
        }
    }

    /// <summary>
    /// While connected this is what really happens on the system, otherwise the chosen mode.
    /// </summary>
    private string GetModeText()
    {
        if (_config is null)
        {
            return string.Empty;
        }
        var useTun = IsConnected ? CoreManager.Instance.IsTunActive : _config.TunModeItem.EnableTun;
        if (useTun)
        {
            return ResUI.GbModeTun;
        }
        var useProxy = IsConnected
            ? SysProxyHandler.IsActive
            : _config.SystemProxyItem.SysProxyType is ESysProxyType.ForcedChange or ESysProxyType.Pac;
        return useProxy ? ResUI.GbModeSystemProxy : ResUI.GbModeLocalOnly;
    }
}
