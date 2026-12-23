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

    [Reactive] public partial EConnectionState State { get; set; }
    [Reactive] public partial string StateText { get; set; }
    [Reactive] public partial string ActionText { get; set; }
    [Reactive] public partial bool IsConnected { get; set; }
    [Reactive] public partial bool IsConnecting { get; set; }
    [Reactive] public partial bool HasDelay { get; set; }
    [Reactive] public partial bool IsReachable { get; set; }
    [Reactive] public partial string DelayText { get; set; }
    [Reactive] public partial string ExitIpText { get; set; }
    [Reactive] public partial string StatusLine { get; set; }
    [Reactive] public partial string DetailLine { get; set; }
    [Reactive] public partial string DurationText { get; set; }
    [Reactive] public partial string ServerLine { get; set; }
    [Reactive] public partial string RoutingLine { get; set; }
    [Reactive] public partial string FooterLine { get; set; }
    [Reactive] public partial string CoreText { get; set; }
    [Reactive] public partial string? CountryCode { get; set; }
    [Reactive] public partial string DownSpeedText { get; set; }
    [Reactive] public partial string UpSpeedText { get; set; }
    [Reactive] public partial string DownTotalText { get; set; }
    [Reactive] public partial string UpTotalText { get; set; }
    [Reactive] public partial IReadOnlyList<double>? DownHistory { get; set; }
    [Reactive] public partial IReadOnlyList<double>? UpHistory { get; set; }

    public HomeViewModel(MainWindowViewModel main)
    {
        _config = ConfigTextHandler.Config;
        _main = main;
        CoreText = string.Empty;
        ApplyState(EConnectionState.Disconnected);
        Tick();

        _main.ProfilesViewModel.ProfileItems.CollectionChanged += (_, _) => _ = RefreshQuickServersAsync();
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

    public async Task SwitchServerAsync(string? indexId)
    {
        if (indexId.IsNotEmpty() && indexId != _config?.IndexId)
        {
            await _main.SwitchServerAsync(indexId);
        }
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
        StatusLine = IsConnected ? $"{StateText} · {mode}" : StateText;
        DurationText = _connectedAt is { } start ? FormatDuration(DateTime.UtcNow - start) : "00:00:00";
        DetailLine = IsConnected ? string.Format(ResUI.GbUptime, DurationText, ExitIpText) : string.Empty;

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

    private void ApplyState(EConnectionState state)
    {
        State = state;
        IsConnected = state == EConnectionState.Connected;
        IsConnecting = state == EConnectionState.Connecting;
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
            EConnectionState.Connected => ResUI.GbConnected,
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
