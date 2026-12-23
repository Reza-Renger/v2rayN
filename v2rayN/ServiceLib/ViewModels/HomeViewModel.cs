namespace ServiceLib.ViewModels;

public partial class HomeViewModel : MyReactiveObject
{
    private readonly MainWindowViewModel _main;
    private readonly Lock _trafficLock = new();
    private long _pendingUp;
    private long _pendingDown;
    private long _sessionUp;
    private long _sessionDown;
    private DateTime? _connectedAt;

    public StatusBarViewModel StatusBar => _main.StatusBarViewModel;
    public ProfilesViewModel Profiles => _main.ProfilesViewModel;

    [Reactive] public partial EConnectionState State { get; set; }
    [Reactive] public partial string StateText { get; set; }
    [Reactive] public partial string ActionText { get; set; }
    [Reactive] public partial string ModeText { get; set; }
    [Reactive] public partial string DurationText { get; set; }
    [Reactive] public partial string DelayText { get; set; }
    [Reactive] public partial string ExitIpText { get; set; }
    [Reactive] public partial string UpSpeedText { get; set; }
    [Reactive] public partial string DownSpeedText { get; set; }
    [Reactive] public partial string UpTotalText { get; set; }
    [Reactive] public partial string DownTotalText { get; set; }

    public HomeViewModel(MainWindowViewModel main)
    {
        _config = ConfigTextHandler.Config;
        _main = main;
        ModeText = string.Empty;
        ApplyState(EConnectionState.Disconnected);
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

    public void SetState(EConnectionState state)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() => ApplyState(state));
    }

    public void SetAvailability(AvailabilityCheckResult? result)
    {
        if (result is null || State != EConnectionState.Connected)
        {
            return;
        }
        DelayText = result.Time > 0 ? $"{result.Time} ms" : ResUI.GbNoResponse;
        ExitIpText = result.GetValidIp() ?? "-";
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
    /// Runs once per second on the UI thread and returns the traffic since the previous call.
    /// </summary>
    public (long Up, long Down) Tick()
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

        if (State == EConnectionState.Connected && !CoreManager.Instance.IsRunning)
        {
            ApplyState(EConnectionState.Failed);
        }
        if (State != EConnectionState.Connected)
        {
            up = 0;
            down = 0;
        }

        _sessionUp += up;
        _sessionDown += down;
        UpSpeedText = $"{Utils.HumanFy(up)}/s";
        DownSpeedText = $"{Utils.HumanFy(down)}/s";
        UpTotalText = Utils.HumanFy(_sessionUp);
        DownTotalText = Utils.HumanFy(_sessionDown);
        DurationText = _connectedAt is { } start ? FormatDuration(DateTime.UtcNow - start) : "00:00:00";
        ModeText = GetModeText();
        return (up, down);
    }

    public static string FormatDuration(TimeSpan duration)
    {
        return $"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
    }

    private void ApplyState(EConnectionState state)
    {
        State = state;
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
        DelayText = "-";
        ExitIpText = "-";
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
    }

    private static string GetModeText()
    {
        if (_config is null)
        {
            return string.Empty;
        }
        if (_config.TunModeItem.EnableTun)
        {
            return ResUI.GbModeTun;
        }
        return _config.SystemProxyItem.SysProxyType is ESysProxyType.ForcedChange or ESysProxyType.Pac
            ? ResUI.GbModeSystemProxy
            : ResUI.GbModeLocalOnly;
    }
}
