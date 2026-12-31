namespace ServiceLib.ViewModels;

public partial class MainWindowViewModel : MyReactiveObject
{
    public Interaction<RxVoid, string?> ReadTextFromClipboardInteraction { get; } = new();
    public Interaction<RxVoid, byte[]?> ScanScreenInteraction { get; } = new();
    public Interaction<RxVoid, string?> BrowseImageFileInteraction { get; } = new();
    public Interaction<bool?, RxVoid> ShowHideWindowInteraction { get; } = new();

    public bool DesignMode { get; set; }

    public ProfilesViewModel ProfilesViewModel { get; } = new();
    public MsgViewModel MsgViewModel { get; } = new();
    public ClashProxiesViewModel ClashProxiesViewModel { get; } = new();
    public ClashConnectionsViewModel ClashConnectionsViewModel { get; } = new();
    public CheckUpdateViewModel CheckUpdateViewModel { get; } = new();
    public BackupAndRestoreViewModel BackupAndRestoreViewModel { get; } = new();
    public SubscriptionWorkflowViewModel SubscriptionWorkflowViewModel { get; }
    public StatusBarViewModel StatusBarViewModel { get; } = StatusBarViewModel.Instance;
    public HomeViewModel HomeViewModel { get; }
    public ToolsViewModel ToolsViewModel { get; }

    #region Menu

    //servers
    public ReactiveCommand<RxVoid, RxVoid> AddVmessServerCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> AddVlessServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddShadowsocksServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddSocksServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddHttpServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddTrojanServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddHysteria2ServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddTuicServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddWireguardServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddAnytlsServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddNaiveServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddMasqueServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddCustomServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddCustomOutboundServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddPolicyGroupServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddProxyChainServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaScanCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaImageCmd { get; }

    //Subscription
    public ReactiveCommand<RxVoid, RxVoid> SubSettingCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> SubUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubUpdateViaProxyCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubGroupUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubGroupUpdateViaProxyCmd { get; }

    //Setting
    public ReactiveCommand<RxVoid, RxVoid> OptionSettingCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RoutingSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> DNSSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> FullConfigTemplateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> GlobalHotkeySettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RebootAsAdminCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ClearServerStatisticsCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenTheFileLocationCmd { get; }

    //Presets
    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetDefaultCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetRussiaCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetIranCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> ReloadCmd { get; }

    [Reactive]
    public partial bool IsUpdatingSubscriptions { get; set; }

    [Reactive]
    public partial bool BlReloadEnabled { get; set; }

    [Reactive]
    public partial bool ShowClashUI { get; set; }

    [Reactive]
    public partial int TabMainSelectedIndex { get; set; }

    [Reactive] public partial bool BlIsWindows { get; set; }

    [Reactive] public partial bool BlNewUpdate { get; set; }

    [Reactive] public partial bool KillSwitchEnabled { get; set; }

    [Reactive] public partial EGirdOrientation MainGirdOrientation { get; set; }

    #endregion Menu

    #region Init

    public MainWindowViewModel()
    {
        _config = ConfigTextHandler.Config;
        BlIsWindows = Utils.IsWindows();
        KillSwitchEnabled = KillSwitchHandler.IsEnabled(_config);
        MainGirdOrientation = _config.UiItem.MainGirdOrientation;
        SubscriptionWorkflowViewModel = new SubscriptionWorkflowViewModel(ProfilesViewModel);
        HomeViewModel = new HomeViewModel(this);
        ToolsViewModel = new ToolsViewModel(this);

        #region WhenAnyValue && ReactiveCommand

        //servers
        AddVmessServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.VMess);
        });
        AddVlessServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.VLESS);
        });
        AddShadowsocksServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Shadowsocks);
        });
        AddSocksServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.SOCKS);
        });
        AddHttpServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.HTTP);
        });
        AddTrojanServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Trojan);
        });
        AddHysteria2ServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Hysteria2);
        });
        AddTuicServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.TUIC);
        });
        AddWireguardServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.WireGuard);
        });
        AddAnytlsServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Anytls);
        });
        AddNaiveServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Naive);
        });
        AddMasqueServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.MASQUE);
        });
        AddCustomServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Custom);
        });
        AddCustomOutboundServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Outbound);
        });
        AddPolicyGroupServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.PolicyGroup);
        });
        AddProxyChainServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.ProxyChain);
        });
        AddServerViaClipboardCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaClipboardAsync(null);
        });
        AddServerViaScanCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaScanAsync();
        });
        AddServerViaImageCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaImageAsync();
        });

        //Subscription
        SubSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SubSettingAsync();
        });

        SubUpdateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess("", false);
        });
        SubUpdateViaProxyCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess("", true);
        });
        SubGroupUpdateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(_config.SubIndexId, false);
        });
        SubGroupUpdateViaProxyCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(_config.SubIndexId, true);
        });

        //Setting
        OptionSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await OptionSettingAsync();
        });
        RoutingSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RoutingSettingAsync();
        });
        DNSSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await DNSSettingAsync();
        });
        FullConfigTemplateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await FullConfigTemplateAsync();
        });
        GlobalHotkeySettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var globalHotkeySettingViewModel = new GlobalHotkeySettingViewModel();
            if (await AppManager.Instance.WindowDialog.ShowDialogAsync(globalHotkeySettingViewModel) == true)
            {
                NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
            }
        });
        RebootAsAdminCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AppManager.Instance.RebootAsAdmin();
        });
        ClearServerStatisticsCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ClearServerStatistics();
        });
        OpenTheFileLocationCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await OpenTheFileLocation();
        });

        this.WhenAnyValue(x => x.KillSwitchEnabled)
            .Skip(1)
            .SubscribeAsync(async enabled => await SetKillSwitchAsync(enabled));

        CoreManager.Instance.IsSuperseded = () => Volatile.Read(ref _reloadPending) == 1;

        ReloadCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ConnectAsync();
        });

        RegionalPresetDefaultCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Default);
        });

        RegionalPresetRussiaCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Russia);
        });

        RegionalPresetIranCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Iran);
        });

        #endregion WhenAnyValue && ReactiveCommand

        #region AppEvents

        AppEvents.AddServerViaClipboardRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaClipboardAsync(null));

        AppEvents.HasUpdateNotified
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(bl => BlNewUpdate = bl);

        #endregion AppEvents

        ProfilesViewModel.RefreshServersRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await RefreshServersDispatcherAsync());

        var vmReloadRequestedList = new List<IObservable<RxVoid>>
        {
            ProfilesViewModel.ReloadRequested.AsObservable(),
            StatusBarViewModel.ReloadRequested.AsObservable(),
            CheckUpdateViewModel.ReloadRequested.AsObservable(),
        };

        foreach (var reloadRequested in vmReloadRequestedList)
        {
            reloadRequested
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SubscribeAsync(async _ => await Reload());
        }

        StatusBarViewModel.AddServerViaScanRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaScanAsync());

        StatusBarViewModel.AddServerViaClipboardRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaClipboardAsync(null));

        StatusBarViewModel.ShowHideWindowRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async blShow =>
            {
                await ShowHideWindowInteraction.HandleSafe(blShow);
            });

        StatusBarViewModel.SubscriptionsUpdateRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async blProxy => await UpdateSubscriptionProcess("", blProxy));

        _ = Init();
    }

    private async Task Init()
    {
        AppManager.Instance.ShowInTaskbar = true;

        if (DesignMode)
        {
            return;
        }

        //await ConfigHandler.InitBuiltinRouting(_config);
        await ConfigDbHandler.InitBuiltinDNS();
        await ConfigDbHandler.InitBuiltinFullConfigTemplate();
        await ProfileExManager.Instance.Init();
        await CoreManager.Instance.Init(_config, UpdateHandler);
        await CertPemManager.Instance.Init(_config);
        TaskManager.Instance.RegUpdateTask(_config, UpdateTaskHandler);

        if (_config.GuiItem.EnableStatistics || _config.GuiItem.DisplayRealTimeSpeed)
        {
            await StatisticsManager.Instance.Init(_config, UpdateStatisticsHandler);
        }
        await RefreshServersDispatcherAsync();

        var failover = new FailoverService(_config, IsConnectionActive, SwitchServerAsync);
        _ = Task.Run(() => failover.RunAsync());

        await Reload();
    }

    #endregion Init

    #region Actions

    private async Task UpdateHandler(bool notify, string msg)
    {
        NoticeManager.Instance.SendMessage(msg);
        if (notify)
        {
            NoticeManager.Instance.Enqueue(msg);
        }
        await Task.CompletedTask;
    }

    private async Task UpdateTaskHandler(bool success, string msg)
    {
        NoticeManager.Instance.SendMessageEx(msg);
        if (success)
        {
            await RefreshServersDispatcherAsync();

            if (_config.IndexId != _config.PreIndexId)
            {
                await Reload();
            }

            if (_config.UiItem.EnableAutoAdjustMainLvColWidth)
            {
                await ProfilesViewModel.AdjustMainLvColWidth();
            }
        }
    }

    private async Task UpdateStatisticsHandler(ServerSpeedItem update)
    {
        HomeViewModel.AddTraffic(update.ProxyUp, update.ProxyDown);
        if (!AppManager.Instance.ShowInTaskbar)
        {
            return;
        }
        AppEvents.DispatcherStatisticsRequested.Publish(update);
        await Task.CompletedTask;
    }

    #endregion Actions

    #region Servers && Groups

    private readonly SemaphoreSlim _refreshServersSemaphore = new(1, 1);

    private async Task RefreshServers()
    {
        await ProfilesViewModel.RefreshServersBiz();
        await StatusBarViewModel.RefreshServersBiz();

        // await Task.Delay(200);
    }

    private async Task RefreshServersDispatcherAsync()
    {
        //await Observable.Start(async () => await RefreshServers(), RxSchedulers.MainThreadScheduler);
        await _refreshServersSemaphore.WaitAsync();
        try
        {
            await Signal.FromAsync(async () =>
            {
                await RefreshServers();
                return RxVoid.Default;
            })
                .SubscribeOn(RxSchedulers.MainThreadScheduler)
                .ToTask();
        }
        finally
        {
            _refreshServersSemaphore.Release();
        }
    }

    private async Task RefreshSubscriptions()
    {
        //await Observable.Start(async () => await ProfilesViewModel.RefreshSubscriptions(), RxSchedulers.MainThreadScheduler);
        await Signal.FromAsync(async () =>
            {
                await ProfilesViewModel.RefreshSubscriptions();
                return RxVoid.Default;
            })
            .SubscribeOn(RxSchedulers.MainThreadScheduler)
            .ToTask();
    }

    #endregion Servers && Groups

    #region Add Servers

    public async Task AddServerAsync(EConfigType eConfigType)
    {
        ProfileItem item = new()
        {
            Subid = _config.SubIndexId,
            ConfigType = eConfigType,
            IsSub = false,
        };

        bool? ret = false;
        if (eConfigType is EConfigType.Custom or EConfigType.Outbound)
        {
            var addServer2ViewModel = new AddServer2ViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServer2ViewModel);
        }
        else if (eConfigType.IsGroupType())
        {
            var addGroupServerViewModel = new AddGroupServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addGroupServerViewModel);
        }
        else
        {
            var addServerViewModel = new AddServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServerViewModel);
        }
        if (ret == true)
        {
            await RefreshServersDispatcherAsync();
            if (item.IndexId == _config.IndexId)
            {
                await Reload();
            }
        }
    }

    public async Task AddServerViaClipboardAsync(string? clipboardData)
    {
        var stringData = clipboardData;
        if (clipboardData == null)
        {
            var result = await ReadTextFromClipboardInteraction.HandleSafe(RxVoid.Default);
            if (result.IsNullOrEmpty())
            {
                NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
                return;
            }
            stringData = result;
        }
        var knownIds = await GetSubscriptionIdsAsync();
        var ret = await ConfigDbHandler.AddBatchServers(stringData, _config.SubIndexId, false);
        if (ret > 0)
        {
            await RefreshSubscriptions();
            await RefreshServersDispatcherAsync();
            NoticeManager.Instance.Enqueue(string.Format(ResUI.SuccessfullyImportedServerViaClipboard, ret));
            await UpdateNewSubscriptionsAsync(knownIds);
        }
        else
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
    }

    public async Task AddServerViaScanAsync()
    {
        var result = await ScanScreenInteraction.HandleSafe(RxVoid.Default);
        await ScanScreenResult(result);
    }

    public async Task ScanScreenResult(byte[]? bytes)
    {
        var result = QRCodeUtils.ParseBarcode(bytes);
        await AddScanResultAsync(result);
    }

    public async Task AddServerViaImageAsync()
    {
        var imageFileName = await BrowseImageFileInteraction.HandleSafe(RxVoid.Default);
        await ScanImageResult(imageFileName);
    }

    public async Task ScanImageResult(string fileName)
    {
        if (fileName.IsNullOrEmpty())
        {
            return;
        }

        var result = QRCodeUtils.ParseBarcode(fileName);
        await AddScanResultAsync(result);
    }

    private async Task AddScanResultAsync(string? result)
    {
        if (result.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.NoValidQRcodeFound);
        }
        else
        {
            var knownIds = await GetSubscriptionIdsAsync();
            var ret = await ConfigDbHandler.AddBatchServers(result, _config.SubIndexId, false);
            if (ret > 0)
            {
                await RefreshSubscriptions();
                await RefreshServersDispatcherAsync();
                NoticeManager.Instance.Enqueue(ResUI.SuccessfullyImportedServerViaScan);
                await UpdateNewSubscriptionsAsync(knownIds);
            }
            else
            {
                NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            }
        }
    }

    #endregion Add Servers

    #region Subscription

    private async Task SubSettingAsync()
    {
        var subSettingViewModel = new SubSettingViewModel();
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(subSettingViewModel) == true)
        {
            await RefreshSubscriptions();
        }
    }

    /// <summary>
    /// Saves a subscription link and fetches its servers. Without a text it takes the link from the clipboard.
    /// </summary>
    /// <returns>Whether the link was saved</returns>
    public async Task<bool> AddSubscriptionAsync(string? text)
    {
        if (IsUpdatingSubscriptions)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbSubUpdating);
            return false;
        }
        if (text.IsNullOrEmpty())
        {
            text = await ReadTextFromClipboardInteraction.HandleSafe(RxVoid.Default);
        }
        var url = text?.Trim().Split('\n')[0].Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            NoticeManager.Instance.Enqueue(ResUI.GbSubLinkMissing);
            return false;
        }
        if (await ConfigDbHandler.AddSubItem(url!) != 0)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            return false;
        }

        await RefreshSubscriptions();
        var subs = await ConfigDbQuery.SubscriptionSubItems() ?? [];
        if (subs.FirstOrDefault(t => t.Url == url) is { } sub)
        {
            await UpdateSubscriptionsAsync(sub.Id);
        }
        return true;
    }

    /// <summary>
    /// Fetches the servers of one subscription, or of all enabled ones, and tells how it went.
    /// The download goes through the connection when there is one and tries the other way by itself.
    /// </summary>
    public async Task UpdateSubscriptionsAsync(string? subId = null)
    {
        if (IsUpdatingSubscriptions)
        {
            NoticeManager.Instance.Enqueue(ResUI.GbSubUpdating);
            return;
        }
        IsUpdatingSubscriptions = true;
        try
        {
            var subs = (await ConfigDbQuery.SubscriptionSubItems() ?? [])
                .Where(t => subId.IsNullOrEmpty() ? t.Enabled : t.Id == subId)
                .ToList();
            if (subs.Count == 0)
            {
                NoticeManager.Instance.Enqueue(ResUI.MsgNoValidSubscription);
                return;
            }

            var useConnection = HomeViewModel.IsConnected;
            List<string> failed = [];
            var servers = 0;
            foreach (var sub in subs)
            {
                if (await Task.Run(() => new SubscriptionHandler(_config, useConnection, UpdateTaskHandler).UpdateProcess(sub.Id)))
                {
                    servers += (await ConfigDbQuery.ProfileModels(sub.Id, string.Empty) ?? [])
                        .Count(t => t.Port > 1 || t.ConfigType.IsComplexType());
                }
                else
                {
                    failed.Add(sub.Remarks);
                }
            }
            NoticeManager.Instance.SendMessageAndEnqueue(failed.Count == 0
                ? string.Format(ResUI.GbSubReady, servers)
                : string.Format(ResUI.GbSubFailed, string.Join(", ", failed)));
        }
        catch (Exception ex)
        {
            Logging.SaveLog("UpdateSubscriptions", ex);
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
        finally
        {
            IsUpdatingSubscriptions = false;
        }
    }

    private static async Task<HashSet<string>> GetSubscriptionIdsAsync()
    {
        return (await ConfigDbQuery.SubscriptionSubItems() ?? []).Select(t => t.Id).ToHashSet();
    }

    private async Task UpdateNewSubscriptionsAsync(HashSet<string> knownIds)
    {
        foreach (var id in (await GetSubscriptionIdsAsync()).Except(knownIds))
        {
            await UpdateSubscriptionsAsync(id);
        }
    }

    public async Task UpdateSubscriptionProcess(string subId, bool blProxy)
    {
        await Task.Run(async () =>
        {
            var handler = new SubscriptionHandler(_config, blProxy, UpdateTaskHandler);
            await handler.UpdateProcess(subId);
        });
    }

    #endregion Subscription

    #region Setting

    private async Task OptionSettingAsync()
    {
        var settingViewModel = new OptionSettingViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(settingViewModel);
        if (ret == true)
        {
            MainGirdOrientation = _config.UiItem.MainGirdOrientation;
            RxSchedulers.MainThreadScheduler.Schedule(async () =>
            {
                await StatusBarViewModel.InboundDisplayStatus();
            });
            await Reload();
        }
    }

    private async Task RoutingSettingAsync()
    {
        var routingSettingViewModel = new RoutingSettingViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(routingSettingViewModel);
        if (ret == true)
        {
            await ApplyRoutingChangesAsync();
        }
    }

    private async Task ApplyRoutingChangesAsync()
    {
        await ConfigDbHandler.InitBuiltinRouting();
        RxSchedulers.MainThreadScheduler.Schedule(async () =>
        {
            await StatusBarViewModel.RefreshRoutingsMenu();
        });
        await Reload();
    }

    /// <summary>
    /// View model for the subscriptions page; its changes take effect immediately.
    /// </summary>
    public SubSettingViewModel CreateSubscriptionsPage()
    {
        var vm = new SubSettingViewModel();
        vm.Modified.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await RefreshSubscriptions());
        vm.Added.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async id => await UpdateSubscriptionsAsync(id));
        return vm;
    }

    /// <summary>
    /// View model for the rules page; its changes take effect immediately.
    /// </summary>
    public RoutingSettingViewModel CreateRulesPage()
    {
        var vm = new RoutingSettingViewModel();
        vm.Modified.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await ApplyRoutingChangesAsync());
        return vm;
    }

    private async Task DNSSettingAsync()
    {
        var dnsSettingViewModel = new DNSSettingViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(dnsSettingViewModel);
        if (ret == true)
        {
            await Reload();
        }
    }

    private async Task FullConfigTemplateAsync()
    {
        var fullConfigTemplateViewModel = new FullConfigTemplateViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(fullConfigTemplateViewModel);
        if (ret == true)
        {
            await Reload();
        }
    }

    private async Task ClearServerStatistics()
    {
        await StatisticsManager.Instance.ClearAllServerStatistics();
        await RefreshServersDispatcherAsync();
    }

    private async Task OpenTheFileLocation()
    {
        var path = Utils.StartupPath();
        if (Utils.IsWindows())
        {
            ProcUtils.ProcessStart(path);
        }
        else if (Utils.IsLinux())
        {
            ProcUtils.ProcessStart("xdg-open", path);
        }
        else if (Utils.IsMacOS())
        {
            ProcUtils.ProcessStart("open", path);
        }
        await Task.CompletedTask;
    }

    #endregion Setting

    #region core job

    private int _reloadPending;
    private int _attempt;
    private int _retrying;
    private readonly SemaphoreSlim _reloadSemaphore = new(1, 1);

    private bool IsConnectionActive()
    {
        return !CoreManager.Instance.UserStopped
            && HomeViewModel.State is EConnectionState.Connected or EConnectionState.Failed;
    }

    public async Task ConnectAsync()
    {
        CoreManager.Instance.UserStopped = false;
        await Reload();
    }

    public async Task DisconnectAsync()
    {
        CoreManager.Instance.UserStopped = true;
        if (PsiphonHandler.IsEnabled(_config))
        {
            // The next connection uses the own server again.
            _config.PsiphonItem!.Enabled = false;
            await ConfigTextHandler.SaveConfig();
            await StatusBarViewModel.RefreshServersBiz();
        }
        await _reloadSemaphore.WaitAsync();
        try
        {
            // The user may have pressed connect again while a running attempt ended.
            if (CoreManager.Instance.UserStopped)
            {
                await Task.Run(StopConnectionAsync);
                HomeViewModel.SetState(EConnectionState.Disconnected);
            }
        }
        finally
        {
            _reloadSemaphore.Release();
        }
        await RunPendingReloadAsync();
    }

    /// <summary>
    /// The core ended by itself: nothing may keep pointing at it.
    /// </summary>
    public async Task HandleConnectionLostAsync()
    {
        if (!await _reloadSemaphore.WaitAsync(0))
        {
            return;
        }
        try
        {
            if (CoreManager.Instance.IsRunning || CoreManager.Instance.UserStopped)
            {
                return;
            }
            var crashed = CoreManager.Instance.HasCrashed;
            var reason = await CoreManager.Instance.DescribeCrashAsync();
            await Task.Run(StopConnectionAsync);
            if (crashed)
            {
                var message = KillSwitchHandler.IsHolding(_config) ? ResUI.GbKillSwitchHolding : ResUI.GbConnectionLost;
                NoticeManager.Instance.SendMessageAndEnqueue($"{message} {reason}".Trim());
            }
            RetryWhileBlocked();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindowViewModel", ex);
        }
        finally
        {
            _reloadSemaphore.Release();
        }
        await RunPendingReloadAsync();
    }

    private Task StopConnectionAsync()
    {
        return CloseConnectionAsync(KillSwitchHandler.IsEnabled(_config) && !CoreManager.Instance.UserStopped);
    }

    /// <param name="hold">The kill switch stays closed, because the user still wants a connection.</param>
    private async Task CloseConnectionAsync(bool hold)
    {
        await SysProxyHandler.UpdateSysProxy(_config, !hold);
        await CoreManager.Instance.CoreStop();
        if (!hold)
        {
            KillSwitchHandler.Release();
        }
    }

    private async Task SetKillSwitchAsync(bool enabled)
    {
        try
        {
            if (KillSwitchHandler.IsEnabled(_config) == enabled)
            {
                return;
            }
            var wasHolding = KillSwitchHandler.IsHolding(_config);
            (_config.KillSwitchItem ??= new()).Enabled = enabled;
            await ConfigTextHandler.SaveConfig();
            if (wasHolding)
            {
                // Turned off to get the internet back
                await DisconnectAsync();
                return;
            }
            if (!enabled)
            {
                KillSwitchHandler.Release();
            }
            else if (CoreManager.Instance.IsTunActive || (_reloadSemaphore.CurrentCount == 0 && !CoreManager.Instance.UserStopped))
            {
                await Task.Run(() =>
                {
                    KillSwitchHandler.BeginAttempt(_config);
                    KillSwitchHandler.AllowTunnel();
                });
            }
            if (CoreManager.Instance.IsRunning)
            {
                // The PAC script differs with and without the kill switch.
                await SysProxyHandler.UpdateSysProxy(_config, CoreManager.Instance.UserStopped);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindowViewModel", ex);
        }
    }

    /// <summary>
    /// Nobody can use the internet while the kill switch holds it, so the connection is tried again by itself.
    /// </summary>
    private void RetryWhileBlocked()
    {
        if (!KillSwitchHandler.IsHolding(_config) || Interlocked.Exchange(ref _retrying, 1) == 1)
        {
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                var seconds = 5;
                while (KillSwitchHandler.IsHolding(_config))
                {
                    await Task.Delay(TimeSpan.FromSeconds(seconds));
                    seconds = Math.Min(seconds * 2, 60);
                    // An attempt that is already running must not be repeated right after it worked.
                    if (KillSwitchHandler.IsHolding(_config) && _reloadSemaphore.CurrentCount > 0)
                    {
                        await Reload();
                    }
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog("MainWindowViewModel", ex);
            }
            finally
            {
                Volatile.Write(ref _retrying, 0);
            }
            // The connection may have been lost again just before the flag was cleared.
            RetryWhileBlocked();
        });
    }

    private async Task RunPendingReloadAsync()
    {
        if (Volatile.Read(ref _reloadPending) == 1)
        {
            await Reload();
        }
    }

    public async Task SwitchServerAsync(string indexId)
    {
        PsiphonHandler.LeaveAlone(_config);
        if (await ConfigTextHandler.SetDefaultServerIndex(indexId) != 0)
        {
            return;
        }
        await RefreshServersDispatcherAsync();
        await Reload();
    }

    public async Task Reload()
    {
        if (CoreManager.Instance.UserStopped)
        {
            return;
        }

        if (DesignMode)
        {
            return;
        }

        // Set before trying the lock, so a request during a running reload is never lost.
        Volatile.Write(ref _reloadPending, 1);
        if (!await _reloadSemaphore.WaitAsync(0))
        {
            return;
        }

        try
        {
            while (Interlocked.Exchange(ref _reloadPending, 0) == 1 && !CoreManager.Instance.UserStopped)
            {
                await ReloadOnceAsync();
            }
        }
        finally
        {
            SetReloadEnabled(true);
            _reloadSemaphore.Release();
        }
        await RunPendingReloadAsync();
    }

    private async Task ReloadOnceAsync()
    {
        KillSwitchHandler.OpenDns();
        try
        {
            SetReloadEnabled(false);
            Interlocked.Increment(ref _attempt);

            RxSchedulers.MainThreadScheduler.Schedule(() =>
            {
                if (TabMainSelectedIndex < 0)
                {
                    TabMainSelectedIndex = 0;
                }
            });
            var profileItem = await ConfigTextHandler.GetDefaultServer();
            if (profileItem == null)
            {
                NoticeManager.Instance.Enqueue(ResUI.CheckServerSettings);
                // The last server was deleted: its connection must not go on without a name.
                await Task.Run(() => CloseConnectionAsync(false));
                HomeViewModel.SetState(EConnectionState.Disconnected);
                return;
            }
            HomeViewModel.SetState(EConnectionState.Connecting);
            await StatusBarViewModel.LeaveConflictingTunAsync();
            await Task.Run(() => KillSwitchHandler.BeginAttempt(_config));
            var node = profileItem;
            var useChain = ProxyChainHandler.IsEnabled(_config);
            if (useChain)
            {
                var (chainNode, error) = await ProxyChainHandler.ResolveAsync(_config, profileItem);
                if (chainNode is null)
                {
                    await RefuseChainAsync(error);
                    return;
                }
                node = chainNode;
            }
            var allResult = await CoreConfigContextBuilder.BuildAll(_config, node);
            if (useChain && allResult.Success && !ProxyChainHandler.IsComplete(allResult.MainResult.Context.Node))
            {
                await RefuseChainAsync(ResUI.GbChainUnsupported);
                return;
            }
            NoticeManager.Instance.NotifyValidatorResult(allResult.CombinedValidatorResult);
            if (!allResult.Success)
            {
                // The previous server must not stay connected under the name of the new one.
                await Task.Run(StopConnectionAsync);
                SyncConnectionState();
                return;
            }

            await Task.Run(async () =>
            {
                await LoadCore(allResult.MainResult.Context, allResult.PreSocksResult?.Context);
                if (CoreManager.Instance.IsRunning)
                {
                    // The proxy is only set once there is a core behind it.
                    await SysProxyHandler.UpdateSysProxy(_config, CoreManager.Instance.UserStopped);
                    await Task.Delay(1000);
                }
                if (!CoreManager.Instance.IsRunning)
                {
                    await StopConnectionAsync();
                }
            });
            SyncConnectionState();
            var attempt = Volatile.Read(ref _attempt);
            if (!CoreManager.Instance.IsRunning)
            {
                ReloadResult(false);
                return;
            }
            RxSchedulers.MainThreadScheduler.Schedule(async () =>
            {
                var result = await StatusBarViewModel.TestServerAvailability();
                HomeViewModel.SetAvailability(result);
                if (result is { Time: <= 0 })
                {
                    _ = Task.Run(async () =>
                    {
                        await ExplainNoAnswerAsync(profileItem, useChain);
                        await KeepCheckingAsync(attempt);
                    });
                }
                if (result == null || profileItem.IndexId.IsNullOrEmpty())
                {
                    return;
                }

                await ProfilesViewModel.SetSpeedTestResult(new()
                {
                    IndexId = profileItem.IndexId,
                    IpInfo = result.Ip,
                    // Through a chain this is the latency of both servers together.
                    Delay = result.Time > 0 && !useChain ? result.Time.ToString() : null
                });
            });

            var showClashUI = AppManager.Instance.IsRunningCore(ECoreType.sing_box);
            if (showClashUI)
            {
                //await Observable.Start(async () =>
                //{
                //    await ClashProxiesViewModel.ProxiesReload();
                //}, RxSchedulers.MainThreadScheduler);
                await Signal.FromAsync(async () =>
                    {
                        await ClashProxiesViewModel.ProxiesReload();
                        return RxVoid.Default;
                    }).SubscribeOn(RxSchedulers.MainThreadScheduler)
                    .ToTask();
            }

            ReloadResult(showClashUI);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindowViewModel", ex);
            if (!CoreManager.Instance.IsRunning)
            {
                await Task.Run(StopConnectionAsync);
            }
            SyncConnectionState();
        }
        finally
        {
            KillSwitchHandler.CloseDns();
        }
    }

    /// <summary>
    /// The core works but no traffic comes back: finds out which server is to blame and says so.
    /// </summary>
    private async Task ExplainNoAnswerAsync(ProfileItem exit, bool useChain)
    {
        try
        {
            var entry = useChain ? await ConfigDbQuery.GetProfileItem(ProxyChainHandler.GetEntryId(_config)) : null;
            var messages = new List<string>();
            if (entry is null)
            {
                messages.Add(string.Format(ResUI.GbServerNoAnswer, exit.Remarks));
            }
            else
            {
                var delays = new ConcurrentDictionary<string, int>();
                var tester = new SpeedtestService(_config, result =>
                {
                    if (result.IndexId.IsNotEmpty() && int.TryParse(result.Delay, out var delay))
                    {
                        delays[result.IndexId] = delay;
                    }
                    return Task.CompletedTask;
                });
                await tester.RunLoop(ESpeedActionType.Realping, [entry, exit]);
                var entryWorks = delays.GetValueOrDefault(entry.IndexId) > 0;
                var exitWorks = delays.GetValueOrDefault(exit.IndexId) > 0;
                if (!entryWorks)
                {
                    messages.Add(string.Format(ResUI.GbEntryNoAnswer, entry.Remarks));
                }
                if (!exitWorks)
                {
                    messages.Add(string.Format(ResUI.GbServerNoAnswer, exit.Remarks));
                }
                if (entryWorks && exitWorks)
                {
                    messages.Add(string.Format(ResUI.GbChainPairNoAnswer, entry.Remarks, exit.Remarks));
                }
            }
            if (CoreManager.Instance.OtherVpn is { } vpn)
            {
                messages.Add(string.Format(ResUI.GbOtherVpn, vpn));
            }
            // The user may have moved on while the servers were tested.
            if (!IsConnectionActive()
                || (PsiphonHandler.IsAlone(_config) ? PsiphonHandler.ServerId : _config.IndexId) != exit.IndexId
                || ProxyChainHandler.IsEnabled(_config) != useChain)
            {
                return;
            }
            var message = string.Join(" ", messages);
            Logging.SaveLog(message);
            NoticeManager.Instance.SendMessageAndEnqueue(message);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindowViewModel", ex);
        }
    }

    /// <summary>
    /// A slow or unstable server may answer later; the status follows without a reconnect.
    /// </summary>
    private async Task KeepCheckingAsync(int attempt)
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromSeconds(20));
            if (attempt != Volatile.Read(ref _attempt) || !IsConnectionActive() || !CoreManager.Instance.IsRunning)
            {
                return;
            }
            var result = await ConnectionHandler.RunAvailabilityCheck();
            if (attempt != Volatile.Read(ref _attempt))
            {
                return;
            }
            if (result.Time > 0)
            {
                RxSchedulers.MainThreadScheduler.Schedule(() => HomeViewModel.SetAvailability(result));
                return;
            }
        }
    }

    /// <summary>
    /// Without a usable chain nothing may stay connected, because the traffic would skip the entry server.
    /// </summary>
    private async Task RefuseChainAsync(string? reason)
    {
        await Task.Run(StopConnectionAsync);
        SyncConnectionState();
        NoticeManager.Instance.SendMessageAndEnqueue(reason);
    }

    private void SyncConnectionState()
    {
        HomeViewModel.SetState(CoreManager.Instance.IsRunning
            ? EConnectionState.Connected
            : CoreManager.Instance.UserStopped ? EConnectionState.Disconnected : EConnectionState.Failed);
        RetryWhileBlocked();
    }

    private void ReloadResult(bool showClashUI)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            ShowClashUI = showClashUI;
            if (!showClashUI || TabMainSelectedIndex < 0)
            {
                TabMainSelectedIndex = 0;
            }
        });
    }

    private void SetReloadEnabled(bool enabled)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() => BlReloadEnabled = enabled);
    }

    private async Task LoadCore(CoreConfigContext? mainContext, CoreConfigContext? preContext)
    {
        await CoreManager.Instance.LoadCore(mainContext, preContext);
    }

    #endregion core job

    #region Presets

    public async Task ApplyRegionalPreset(EPresetType type)
    {
        await ConfigDbHandler.ApplyRegionalPreset(type);
        await ConfigDbHandler.InitRouting();
        RxSchedulers.MainThreadScheduler.Schedule(async () =>
        {
            await StatusBarViewModel.RefreshRoutingsMenu();
        });

        await ConfigTextHandler.SaveConfig();
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck();
        await new UpdateService(downloadService, _config, UpdateTaskHandler).UpdateGeoFileAll();
        await Reload();
    }

    #endregion Presets
}
