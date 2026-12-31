namespace ServiceLib.ViewModels;

public partial class StatusBarViewModel : MyReactiveObject
{
    public Interaction<string, RxVoid> SetClipboardDataInteraction { get; } = new();
    public Interaction<RxVoid, string?> PasswordInputInteraction { get; } = new();
    /// <summary>Asks whether the app may restart as administrator for TUN mode.</summary>
    public Interaction<RxVoid, bool> ConfirmElevationInteraction { get; } = new();
    public Interaction<RxVoid, RxVoid> DispatcherRefreshIconInteraction { get; } = new();
    public EventChannel<bool> SubscriptionsUpdateRequested { get; } = new();
    public EventChannel<bool?> ShowHideWindowRequested { get; } = new();

    private static readonly Lazy<StatusBarViewModel> _instance = new(() => new());
    public static StatusBarViewModel Instance => _instance.Value;

    public EventChannel<RxVoid> ReloadRequested { get; } = new();
    public EventChannel<RxVoid> AddServerViaScanRequested { get; } = new();
    public EventChannel<RxVoid> AddServerViaClipboardRequested { get; } = new();

    #region ObservableCollection

    public BulkObservableCollection<RoutingItem> RoutingItems { get; } = [];

    [Reactive]
    public partial RoutingItem SelectedRouting { get; set; }

    #endregion ObservableCollection

    public ReactiveCommand<RxVoid, RxVoid> AddServerViaClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaScanCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubUpdateViaProxyCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> CopyProxyCmdToClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> NotifyLeftClickCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ShowWindowCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> HideWindowCmd { get; }

    #region System Proxy

    [Reactive]
    public partial bool BlSystemProxyClear { get; set; }

    [Reactive]
    public partial bool BlSystemProxySet { get; set; }

    [Reactive]
    public partial bool BlSystemProxyNothing { get; set; }

    [Reactive]
    public partial bool BlSystemProxyPac { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SystemProxyClearCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SystemProxySetCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SystemProxyNothingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SystemProxyPacCmd { get; }

    [Reactive]
    public partial int SystemProxySelected { get; set; }

    [Reactive]
    public partial bool BlSystemProxyPacVisible { get; set; }

    #endregion System Proxy

    #region Connection mode

    private readonly SemaphoreSlim _modeGate = new(1, 1);
    private bool _tunWaitsForAdmin;

    public ReactiveCommand<EConnectionMode, RxVoid> SetModeCmd { get; }

    [Reactive]
    public partial bool BlModeSystemProxy { get; set; }

    [Reactive]
    public partial bool BlModeTun { get; set; }

    [Reactive]
    public partial bool BlModeLocalOnly { get; set; }

    [Reactive]
    public partial bool UsePac { get; set; }

    #endregion Connection mode

    #region UI

    [Reactive]
    public partial string InboundDisplay { get; set; }

    [Reactive]
    public partial string InboundLanDisplay { get; set; }

    [Reactive]
    public partial string RunningServerDisplay { get; set; }

    [Reactive]
    public partial string RunningServerName { get; set; }

    [Reactive]
    public partial string RunningServerType { get; set; }

    [Reactive]
    public partial string RunningServerToolTipText { get; set; }

    [Reactive]
    public partial string RunningInfoDisplay { get; set; }

    [Reactive]
    public partial string SpeedProxyDisplay { get; set; }

    [Reactive]
    public partial string SpeedDirectDisplay { get; set; }

    [Reactive]
    public partial bool EnableTun { get; set; }

    [Reactive]
    public partial bool BlIsNonWindows { get; set; }

    #endregion UI

    public StatusBarViewModel()
    {
        _config = ConfigTextHandler.Config;
        SelectedRouting = new();
        RunningServerToolTipText = GetRunningServerToolTipText("-");
        BlSystemProxyPacVisible = Utils.IsWindows();
        BlIsNonWindows = Utils.IsNonWindows();

        if (_config.TunModeItem.EnableTun && AllowEnableTun())
        {
            EnableTun = true;
        }
        else
        {
            // Without administrator rights TUN cannot start; the window asks once it is ready.
            _tunWaitsForAdmin = _config.TunModeItem.EnableTun && Utils.IsWindows();
            _config.TunModeItem.EnableTun = EnableTun = false;
        }
        UsePac = _config.SystemProxyItem.UsePac |= _config.SystemProxyItem.SysProxyType == ESysProxyType.Pac;

        #region WhenAnyValue && ReactiveCommand

        this.WhenAnyValue(x => x.SelectedRouting)
            .Where(y => y != null && !y.Remarks.IsNullOrEmpty())
            .SubscribeAsync(async _ => await RoutingSelectedChangedAsync());

        SystemProxySelected = (int)_config.SystemProxyItem.SysProxyType;
        this.WhenAnyValue(x => x.SystemProxySelected)
            .Where(y => y >= 0)
            .SubscribeAsync(async _ => await DoSystemProxySelected());

        this.WhenAnyValue(x => x.EnableTun)
            .SubscribeAsync(async _ => await DoEnableTun());

        CopyProxyCmdToClipboardCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await CopyProxyCmdToClipboard();
        });

        NotifyLeftClickCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            ShowHideWindowRequested.Publish(null);
            await Task.CompletedTask;
        });
        ShowWindowCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            ShowHideWindowRequested.Publish(true);
            await Task.CompletedTask;
        });
        HideWindowCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            ShowHideWindowRequested.Publish(false);
            await Task.CompletedTask;
        });

        AddServerViaClipboardCmd = ReactiveCommand.CreateFromTask(async () =>
            {
                await AddServerViaClipboard();
            });
        AddServerViaScanCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaScan();
        });
        SubUpdateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(false);
        });
        SubUpdateViaProxyCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(true);
        });

        SystemProxyClearCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SetListenerType(ESysProxyType.ForcedClear);
        });
        SystemProxySetCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SetListenerType(ESysProxyType.ForcedChange);
        });
        SystemProxyNothingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SetListenerType(ESysProxyType.Unchanged);
        });
        SystemProxyPacCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SetListenerType(ESysProxyType.Pac);
        });
        SetModeCmd = ReactiveCommand.CreateFromTask<EConnectionMode>(async mode =>
        {
            await SetModeAsync(mode);
        });

        this.WhenAnyValue(x => x.UsePac)
            .SubscribeAsync(async _ => await DoUsePac());

        #endregion WhenAnyValue && ReactiveCommand

        #region AppEvents

        AppEvents.DispatcherStatisticsRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async result => await UpdateStatistics(result));

        AppEvents.SysProxyChangeRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async result => await SetListenerType(result));

        #endregion AppEvents

        _ = Init();
    }

    private async Task Init()
    {
        await ConfigDbHandler.InitBuiltinRouting();
        await RefreshRoutingsMenu();
        await InboundDisplayStatus();
        // The view refreshes its icon on initialization; interaction handlers are not registered yet.
        await ChangeSystemProxyAsync(_config.SystemProxyItem.SysProxyType, false);
    }

    private async Task CopyProxyCmdToClipboard()
    {
        var cmd = Utils.IsWindows() ? "set" : "export";
        var address = $"{Global.Loopback}:{AppManager.Instance.GetLocalPort(EInboundProtocol.socks)}";

        var sb = new StringBuilder();
        sb.AppendLine($"{cmd} http_proxy={Global.HttpProtocol}{address}");
        sb.AppendLine($"{cmd} https_proxy={Global.HttpProtocol}{address}");
        sb.AppendLine($"{cmd} all_proxy={Global.Socks5Protocol}{address}");
        sb.AppendLine("");
        sb.AppendLine($"{cmd} HTTP_PROXY={Global.HttpProtocol}{address}");
        sb.AppendLine($"{cmd} HTTPS_PROXY={Global.HttpProtocol}{address}");
        sb.AppendLine($"{cmd} ALL_PROXY={Global.Socks5Protocol}{address}");

        if (Utils.IsWindows())
        {
            // The CMD "set" lines above are harmless in PowerShell, so both shells can use the same clipboard text.
            // Environment variable names are case-insensitive on Windows, so the lowercase names are enough.
            sb.AppendLine("");
            sb.AppendLine($"$env:http_proxy=\"{Global.HttpProtocol}{address}\"");
            sb.AppendLine($"$env:https_proxy=\"{Global.HttpProtocol}{address}\"");
            sb.AppendLine($"$env:all_proxy=\"{Global.Socks5Protocol}{address}\"");
        }

        await SetClipboardDataInteraction.HandleSafe(sb.ToString());
    }

    private async Task AddServerViaClipboard()
    {
        AddServerViaClipboardRequested.Publish();
        await Task.Delay(1000);
    }

    private async Task AddServerViaScan()
    {
        AddServerViaScanRequested.Publish();
        await Task.Delay(1000);
    }

    private async Task UpdateSubscriptionProcess(bool blProxy)
    {
        SubscriptionsUpdateRequested.Publish(blProxy);
        await Task.Delay(1000);
    }

    public async Task RefreshServersBiz()
    {
        //display running server
        var running = await ConfigTextHandler.GetDefaultServer();
        if (running != null)
        {
            RunningServerDisplay = running.GetSummary();
            RunningServerName = running.Remarks;
            RunningServerType = running.IndexId == PsiphonHandler.ServerId ? running.Remarks : running.ConfigType.ToString();
            RunningServerToolTipText = GetRunningServerToolTipText(RunningServerDisplay);
        }
        else
        {
            RunningServerDisplay = ResUI.CheckServerSettings;
            RunningServerName = ResUI.CheckServerSettings;
            RunningServerType = string.Empty;
            RunningServerToolTipText = GetRunningServerToolTipText(RunningServerDisplay);
        }
    }

    private string GetRunningServerToolTipText(string serverInfo)
    {
        return Utils.IsLinux() ? Global.AppName : serverInfo;
    }

    public async Task<AvailabilityCheckResult?> TestServerAvailability()
    {
        var item = await ConfigTextHandler.GetDefaultServer();
        if (item == null)
        {
            return null;
        }

        await TestServerAvailabilitySub(ResUI.Speedtesting);

        var result = await Task.Run(ConnectionHandler.RunAvailabilityCheck);
        var msg = string.Format(ResUI.TestMeOutput, result.Time, result.Ip);

        var ip = result.GetValidIp();
        var isOwnServer = item.IndexId != PsiphonHandler.ServerId;
        if (ip.IsNotEmpty() && isOwnServer)
        {
            ProfileExManager.Instance.SetTestIpInfo(item.IndexId, ip);
        }
        if (result.Time > 0 && isOwnServer && !ProxyChainHandler.IsEnabled(_config))
        {
            ProfileExManager.Instance.SetTestDelay(item.IndexId, result.Time);
        }

        NoticeManager.Instance.SendMessageEx(msg);
        await TestServerAvailabilitySub(msg);
        return result;
    }

    private async Task TestServerAvailabilitySub(string msg)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            _ = TestServerAvailabilityResult(msg);
        });
        await Task.CompletedTask;
    }

    public async Task TestServerAvailabilityResult(string msg)
    {
        RunningInfoDisplay = msg;
        await Task.CompletedTask;
    }

    #region System proxy and Routings

    /// <summary>
    /// Maps the older proxy choices (hotkeys) to a mode.
    /// </summary>
    private async Task SetListenerType(ESysProxyType type)
    {
        if (type is ESysProxyType.ForcedChange or ESysProxyType.Pac)
        {
            await SetModeAsync(EConnectionMode.SystemProxy, type);
        }
        else if (!_config.TunModeItem.EnableTun)
        {
            await SetModeAsync(EConnectionMode.LocalOnly, type);
        }
        else
        {
            // TUN mode has no system proxy that could be cleared.
            RefreshMode();
        }
    }

    /// <summary>
    /// The only place that changes how traffic reaches the core. Requests run one after another.
    /// </summary>
    public async Task SetModeAsync(EConnectionMode mode, ESysProxyType? proxyType = null)
    {
        if (!await _modeGate.WaitAsync(TimeSpan.FromSeconds(2)))
        {
            Logging.SaveLog($"Mode {mode} ignored: the last change is not finished");
            RefreshMode();
            return;
        }
        try
        {
            if (mode == EConnectionMode.Tun && FindConflictingTun() is { } other)
            {
                // Asked before the restart as administrator, which would be for nothing.
                ReportConflictingTun(other);
                return;
            }
            if (mode == EConnectionMode.Tun && !AllowEnableTun() && !await RequestTunRightsAsync())
            {
                return;
            }

            var type = mode switch
            {
                EConnectionMode.SystemProxy => proxyType ?? (_config.SystemProxyItem.UsePac && Utils.IsWindows() ? ESysProxyType.Pac : ESysProxyType.ForcedChange),
                EConnectionMode.Tun => ESysProxyType.ForcedClear,
                _ => proxyType ?? ESysProxyType.ForcedClear
            };
            var enableTun = mode == EConnectionMode.Tun;
            var tunChanged = _config.TunModeItem.EnableTun != enableTun;
            var typeChanged = _config.SystemProxyItem.SysProxyType != type;
            _config.TunModeItem.EnableTun = enableTun;
            _config.SystemProxyItem.SysProxyType = type;

            // When TUN changes the core restarts, and the proxy is set again only after it runs.
            await SysProxyHandler.UpdateSysProxy(_config,
                tunChanged || !WantsProxy(),
                mode == EConnectionMode.LocalOnly);
            if (tunChanged || typeChanged)
            {
                await ConfigTextHandler.SaveConfig();
                Logging.SaveLog($"Mode changed to {mode}");
                NoticeManager.Instance.SendMessageEx($"{ResUI.GbConnectionMode}: {mode}");
            }
            if (tunChanged)
            {
                ReloadRequested.Publish();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("StatusBarViewModel", ex);
        }
        finally
        {
            // Also puts the controls back when the change was declined.
            RefreshMode();
            _modeGate.Release();
        }
        await DispatcherRefreshIconInteraction.HandleSafe(RxVoid.Default);
    }

    /// <returns>True when TUN can start in this process.</returns>
    private async Task<bool> RequestTunRightsAsync()
    {
        if (Utils.IsWindows())
        {
            if (await ConfirmElevationInteraction.HandleSafe(RxVoid.Default))
            {
                // The elevated copy turns TUN on; this one keeps its mode in case Windows says no.
                await AppManager.Instance.RebootAsAdmin(true);
            }
            else
            {
                Logging.SaveLog("TUN mode: the restart as administrator was declined");
            }
            return false;
        }
        var password = await PasswordInputInteraction.HandleSafe(RxVoid.Default);
        return password.IsNotEmpty();
    }

    /// <summary>
    /// TUN was on when the app closed, but this time it started without administrator rights.
    /// </summary>
    public async Task ResumeTunAsync()
    {
        if (!_tunWaitsForAdmin)
        {
            return;
        }
        _tunWaitsForAdmin = false;
        await Task.Delay(1000);
        if (FindConflictingTun() is { } other)
        {
            await SetModeAsync(EConnectionMode.SystemProxy);
            ReportConflictingTun(other);
            return;
        }
        if (await ConfirmElevationInteraction.HandleSafe(RxVoid.Default)
            && await AppManager.Instance.RebootAsAdmin(true))
        {
            return;
        }
        await SetModeAsync(EConnectionMode.SystemProxy);
        NoticeManager.Instance.SendMessageAndEnqueue(ResUI.GbTunFallback);
    }

    /// <summary>
    /// Before a start: when another TUN already has the computer, the connection continues as system proxy
    /// instead of taking down the internet of both programs.
    /// </summary>
    public async Task LeaveConflictingTunAsync()
    {
        if (!_config.TunModeItem.EnableTun || FindConflictingTun() is not { } other)
        {
            return;
        }
        _config.TunModeItem.EnableTun = false;
        _config.SystemProxyItem.SysProxyType = _config.SystemProxyItem.UsePac ? ESysProxyType.Pac : ESysProxyType.ForcedChange;
        await ConfigTextHandler.SaveConfig();
        ReportConflictingTun(other);
        RxSchedulers.MainThreadScheduler.Schedule(() => RefreshMode());
    }

    private static string? FindConflictingTun()
    {
        return Utils.IsWindows() ? CoreManager.FindConflictingTun() : null;
    }

    private static void ReportConflictingTun(string adapter)
    {
        var message = string.Format(ResUI.GbTunConflict, adapter);
        Logging.SaveLog(message);
        NoticeManager.Instance.SendMessageAndEnqueue(message);
    }

    /// <summary>
    /// Without a core only the kill switch has a reason to leave the proxy on.
    /// </summary>
    private bool WantsProxy()
    {
        return !CoreManager.Instance.UserStopped
            && (CoreManager.Instance.IsRunning || KillSwitchHandler.IsEnabled(_config));
    }

    private void RefreshMode()
    {
        var type = _config.SystemProxyItem.SysProxyType;
        var tun = _config.TunModeItem.EnableTun;
        var proxy = type is ESysProxyType.ForcedChange or ESysProxyType.Pac;
        BlModeTun = tun;
        BlModeSystemProxy = !tun && proxy;
        BlModeLocalOnly = !tun && !proxy;

        BlSystemProxyClear = type == ESysProxyType.ForcedClear;
        BlSystemProxySet = type == ESysProxyType.ForcedChange;
        BlSystemProxyNothing = type == ESysProxyType.Unchanged;
        BlSystemProxyPac = type == ESysProxyType.Pac;
        SystemProxySelected = (int)type;
        EnableTun = tun;
    }

    public async Task ChangeSystemProxyAsync(ESysProxyType type, bool blChange)
    {
        await SysProxyHandler.UpdateSysProxy(_config, !WantsProxy());
        RefreshMode();
        if (blChange)
        {
            await DispatcherRefreshIconInteraction.HandleSafe(RxVoid.Default);
        }
    }

    public async Task RefreshRoutingsMenu()
    {
        var routings = await ConfigDbQuery.RoutingItems();

        RoutingItems.ReplaceRange(routings);

        SelectedRouting = routings.FirstOrDefault(t => t.IsActive == true);
    }

    private async Task RoutingSelectedChangedAsync()
    {
        if (SelectedRouting == null)
        {
            return;
        }

        var item = await ConfigDbQuery.GetRoutingItem(SelectedRouting?.Id);
        if (item is null)
        {
            return;
        }

        if (await ConfigDbHandler.SetDefaultRouting(item) == 0)
        {
            NoticeManager.Instance.SendMessageEx(ResUI.TipChangeRouting);
            ReloadRequested.Publish();
            await DispatcherRefreshIconInteraction.HandleSafe(RxVoid.Default);
        }
    }

    private async Task DoSystemProxySelected()
    {
        if (_config.SystemProxyItem.SysProxyType == (ESysProxyType)SystemProxySelected)
        {
            return;
        }
        await SetListenerType((ESysProxyType)SystemProxySelected);
    }

    private async Task DoEnableTun()
    {
        if (_config.TunModeItem.EnableTun == EnableTun)
        {
            return;
        }

        await SetModeAsync(EnableTun ? EConnectionMode.Tun : EConnectionMode.LocalOnly);
    }

    private async Task DoUsePac()
    {
        if (_config.SystemProxyItem.UsePac == UsePac)
        {
            return;
        }
        _config.SystemProxyItem.UsePac = UsePac;
        await ConfigTextHandler.SaveConfig();
        if (BlModeSystemProxy)
        {
            await SetModeAsync(EConnectionMode.SystemProxy);
        }
    }

    private bool AllowEnableTun()
    {
        if (Utils.IsWindows())
        {
            return Utils.IsAdministrator();
        }
        else if (Utils.IsLinux())
        {
            return AppManager.Instance.LinuxSudoPwd.IsNotEmpty();
        }
        else if (Utils.IsMacOS())
        {
            return AppManager.Instance.LinuxSudoPwd.IsNotEmpty();
        }
        return false;
    }

    #endregion System proxy and Routings

    #region UI

    public async Task InboundDisplayStatus()
    {
        StringBuilder sb = new();
        sb.Append($"[{EInboundProtocol.mixed}:{AppManager.Instance.GetLocalPort(EInboundProtocol.socks)}");
        if (_config.Inbound.First().SecondLocalPortEnabled)
        {
            sb.Append($",{AppManager.Instance.GetLocalPort(EInboundProtocol.socks2)}");
        }
        sb.Append(']');
        InboundDisplay = $"{ResUI.LabLocal}:{sb}";

        if (_config.Inbound.First().AllowLANConn)
        {
            var lan = _config.Inbound.First().NewPort4LAN
                ? $"[{EInboundProtocol.mixed}:{AppManager.Instance.GetLocalPort(EInboundProtocol.socks3)}]"
                : $"[{EInboundProtocol.mixed}:{AppManager.Instance.GetLocalPort(EInboundProtocol.socks)}]";
            InboundLanDisplay = $"{ResUI.LabLAN}:{lan}";
        }
        else
        {
            InboundLanDisplay = $"{ResUI.LabLAN}:{Global.None}";
        }
        await Task.CompletedTask;
    }

    public async Task UpdateStatistics(ServerSpeedItem update)
    {
        if (!_config.GuiItem.DisplayRealTimeSpeed)
        {
            return;
        }

        try
        {
            if (AppManager.Instance.IsRunningCore(ECoreType.sing_box))
            {
                SpeedProxyDisplay = string.Format(ResUI.SpeedDisplayText, EInboundProtocol.mixed, Utils.HumanFy(update.ProxyUp), Utils.HumanFy(update.ProxyDown));
                SpeedDirectDisplay = string.Empty;
            }
            else
            {
                SpeedProxyDisplay = string.Format(ResUI.SpeedDisplayText, Global.ProxyTag, Utils.HumanFy(update.ProxyUp), Utils.HumanFy(update.ProxyDown));
                SpeedDirectDisplay = string.Format(ResUI.SpeedDisplayText, Global.DirectTag, Utils.HumanFy(update.DirectUp), Utils.HumanFy(update.DirectDown));
            }
        }
        catch
        {
        }
        await Task.CompletedTask;
    }

    #endregion UI
}
