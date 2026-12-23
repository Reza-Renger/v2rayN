using Avalonia.Controls.Notifications;
using DialogHostAvalonia;
using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop.Views;

public partial class MainWindow : WindowBase<MainWindowViewModel>
{
    private static Config _config;
    private readonly WindowNotificationManager? _manager;
    private readonly ThemeSettingView _themeSettingView;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _blCloseByUser = false;
    private ESysProxyType? _iconType;

    private HomeView? _homeView;
    private ToolsView? _toolsView;
    private SettingsView? _settingsView;
    private SubscriptionsView? _subscriptionsView;
    private RulesView? _rulesView;
    private MsgView? _msgView;
    private ProfilesView? _profilesView;
    private ClashConnectionsView? _clashConnectionsView;
    private ClashProxiesView? _clashProxiesView;

    public MainWindow()
    {
        InitializeComponent();

        _config = ConfigTextHandler.Config;
        _manager = new WindowNotificationManager(TopLevel.GetTopLevel(this)) { MaxItems = 3, Position = NotificationPosition.BottomRight };

        KeyDown += MainWindow_KeyDown;
        navList.SelectionChanged += (_, _) =>
        {
            if (navList.SelectedIndex >= 0)
            {
                navBottom.SelectedIndex = -1;
                ShowSelectedPage();
            }
        };
        navBottom.SelectionChanged += (_, _) =>
        {
            if (navBottom.SelectedIndex >= 0)
            {
                navList.SelectedIndex = -1;
                ShowSelectedPage();
            }
        };
        btnUpdate.Click += BtnUpdate_Click;

        // Creating this view applies the saved theme, so it cannot wait for the settings page.
        _themeSettingView = new ThemeSettingView();
        _statusTimer.Tick += (_, _) =>
        {
            ViewModel?.HomeViewModel.Tick();
            RefreshIcon();
        };
        _statusTimer.Start();

        this.WhenActivated(disposables =>
        {
            //servers
            this.BindCommand(ViewModel, vm => vm.AddVmessServerCmd, v => v.menuAddVmessServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddVlessServerCmd, v => v.menuAddVlessServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddShadowsocksServerCmd, v => v.menuAddShadowsocksServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddSocksServerCmd, v => v.menuAddSocksServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddHttpServerCmd, v => v.menuAddHttpServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddTrojanServerCmd, v => v.menuAddTrojanServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddHysteria2ServerCmd, v => v.menuAddHysteria2Server).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddTuicServerCmd, v => v.menuAddTuicServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddWireguardServerCmd, v => v.menuAddWireguardServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddAnytlsServerCmd, v => v.menuAddAnytlsServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddNaiveServerCmd, v => v.menuAddNaiveServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddMasqueServerCmd, v => v.menuAddMasqueServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddCustomServerCmd, v => v.menuAddCustomServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddCustomOutboundServerCmd, v => v.menuAddCustomOutboundServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddPolicyGroupServerCmd, v => v.menuAddPolicyGroupServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddProxyChainServerCmd, v => v.menuAddProxyChainServer).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddServerViaClipboardCmd, v => v.menuAddServerViaClipboard).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddServerViaScanCmd, v => v.menuAddServerViaScan).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.AddServerViaImageCmd, v => v.menuAddServerViaImage).DisposeWith(disposables);

            this.WhenAnyValue(v => v.ViewModel!.ShowClashUI)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(show =>
                {
                    if (!show && pageContent.Content is ClashProxiesView or ClashConnectionsView)
                    {
                        navList.SelectedIndex = 0;
                    }
                })
                .DisposeWith(disposables);
            ShowSelectedPage();

            var statusBar = ViewModel.StatusBarViewModel;
            statusBar.SetClipboardDataInteraction.RegisterHandler(async interaction =>
            {
                await AvaUtils.SetClipboardData(this, interaction.Input);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            statusBar.PasswordInputInteraction.RegisterHandler(async interaction =>
            {
                interaction.SetOutput(await PasswordInputAsync());
            }).DisposeWith(disposables);

            statusBar.ConfirmElevationInteraction.RegisterHandler(async interaction =>
            {
                // The request can come from the tray while the window is hidden.
                ShowHideWindow(true);
                interaction.SetOutput(await UI.ShowYesNo(ResUI.GbTunElevationAsk) == ButtonResult.Yes);
            }).DisposeWith(disposables);

            statusBar.DispatcherRefreshIconInteraction.RegisterHandler(interaction =>
            {
                Dispatcher.UIThread.Post(RefreshIcon, DispatcherPriority.Default);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            // The first refresh request comes before the handler above exists.
            RefreshIcon();

            ViewModel.ReadTextFromClipboardInteraction.RegisterHandler(async interaction =>
            {
                var result = await AvaUtils.GetClipboardData(this);
                interaction.SetOutput(result);
            }).DisposeWith(disposables);

            ViewModel.ScanScreenInteraction.RegisterHandler(async interaction =>
            {
                ShowHideWindow(false);
                await Task.Delay(200);
                var result = QRCodeAvaloniaUtils.CaptureScreen();
                ShowHideWindow(true);
                interaction.SetOutput(result);
            }).DisposeWith(disposables);

            ViewModel.BrowseImageFileInteraction.RegisterHandler(async interaction =>
            {
                var result = await UI.OpenFileDialog(null);
                interaction.SetOutput(result);
            }).DisposeWith(disposables);

            ViewModel.ShowHideWindowInteraction.RegisterHandler(interaction =>
            {
                ShowHideWindow(interaction.Input);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            AppEvents.SendSnackMsgRequested
              .AsObservable()
              .ObserveOn(RxSchedulers.MainThreadScheduler)
              .Subscribe(async content => await DelegateSnackMsg(content))
              .DisposeWith(disposables);

            AppEvents.AppExitRequested
              .AsObservable()
              .ObserveOn(RxSchedulers.MainThreadScheduler)
              .Subscribe(_ => StorageUI())
              .DisposeWith(disposables);

            AppEvents.ShutdownRequested
              .AsObservable()
              .ObserveOn(RxSchedulers.MainThreadScheduler)
              .Subscribe(Shutdown)
              .DisposeWith(disposables);

            _ = statusBar.ResumeTunAsync();
        });

        if (Utils.IsWindows())
        {
            if (!Design.IsDesignMode)
            {
                ThreadPool.RegisterWaitForSingleObject(Program.ProgramStarted, OnProgramStarted, null, -1, false);
                HotkeyManager.Instance.Init(_config, OnHotkeyHandler);
            }
        }
        else
        {
            menuAddServerViaScan.IsVisible = false;
        }

        if (_config.UiItem.AutoHideStartup && Utils.IsWindows())
        {
            WindowState = WindowState.Minimized;
        }
    }

    #region Event

    private void OnProgramStarted(object state, bool timeout)
    {
        Dispatcher.UIThread.Post(() =>
                ShowHideWindow(true),
            DispatcherPriority.Default);
    }

    private async Task DelegateSnackMsg(string content)
    {
        _manager?.Show(new Avalonia.Controls.Notifications.Notification(null, content, NotificationType.Information));
        await Task.CompletedTask;
    }

    private void OnHotkeyHandler(EGlobalHotkey e)
    {
        switch (e)
        {
            case EGlobalHotkey.ShowForm:
                Dispatcher.UIThread.Post(() => ShowHideWindow(null));
                break;

            case EGlobalHotkey.SystemProxyClear:
            case EGlobalHotkey.SystemProxySet:
            case EGlobalHotkey.SystemProxyUnchanged:
            case EGlobalHotkey.SystemProxyPac:
                AppEvents.SysProxyChangeRequested.Publish((ESysProxyType)((int)e - 1));
                break;
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_blCloseByUser)
        {
            return;
        }

        try
        {
            Logging.SaveLog("OnClosing -> " + e.CloseReason.ToString());
            if (e.CloseReason == WindowCloseReason.OSShutdown)
            {
                // Windows does not wait for the asynchronous part below.
                SysProxyHandler.Close();
            }

            switch (e.CloseReason)
            {
                case WindowCloseReason.OwnerWindowClosing or WindowCloseReason.WindowClosing:
                    e.Cancel = true;
                    ShowHideWindow(false);
                    break;

                case WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown:
                    await AppManager.Instance.AppExitAsync(false);
                    break;
            }
        }
        catch (Exception ex)
        {
            // Never let the async void closing handler take the process down
            // (an unhandled exception here aborts the app with SIGABRT on macOS).
            Logging.SaveLog("OnClosing", ex);
        }

        base.OnClosing(e);
    }

    private async void MainWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            switch (e.Key)
            {
                case Key.V:
                    await AddServerViaClipboardAsync();
                    break;

                case Key.S:
                    await ScanScreenTaskAsync();
                    break;

                case >= Key.D1 and <= Key.D5:
                    navList.SelectedIndex = e.Key - Key.D1;
                    break;

                case Key.D6:
                    navBottom.SelectedIndex = 0;
                    break;

                case Key.B:
                    ToggleSidebar();
                    break;
            }
        }
        else
        {
            if (e.Key == Key.F5)
            {
                if (ViewModel != null)
                {
                    await ViewModel.ConnectAsync();
                }
            }
        }
    }

    private async void BtnUpdate_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel != null)
            {
                // Subscription hosts are often blocked, so use the connection when there is one.
                await ViewModel.UpdateSubscriptionProcess("", ViewModel.HomeViewModel.IsConnected);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindow", ex);
        }
    }

    private void RefreshIcon()
    {
        // Shows what is really active, not what is selected.
        var type = SysProxyHandler.IsActive
            ? _config.SystemProxyItem.SysProxyType
            : CoreManager.Instance.IsTunActive ? ESysProxyType.ForcedChange : ESysProxyType.ForcedClear;
        if (type == _iconType)
        {
            return;
        }
        _iconType = type;
        Icon = AvaUtils.GetAppIcon(type);
        if (Application.Current is { } app && TrayIcon.GetIcons(app) is { Count: > 0 } icons)
        {
            icons[0].Icon = Icon;
            TrayIcon.SetIcons(app, icons);
        }
    }

    private async Task<string?> PasswordInputAsync()
    {
        var password = (await DialogHost.Show(new SudoPasswordInputView()))?.ToString();
        if (password.IsNullOrEmpty())
        {
            if (ViewModel != null)
            {
                ViewModel.StatusBarViewModel.EnableTun = false;
            }
            return password;
        }

        AppManager.Instance.LinuxSudoPwd = password;
        return password;
    }

    public async Task AddServerViaClipboardAsync()
    {
        var clipboardData = await AvaUtils.GetClipboardData(this);
        if (clipboardData.IsNotEmpty() && ViewModel != null)
        {
            await ViewModel.AddServerViaClipboardAsync(clipboardData);
        }
    }

    public async Task ScanScreenTaskAsync()
    {
        ShowHideWindow(false);

        await Task.Delay(200);

        var bytes = QRCodeAvaloniaUtils.CaptureScreen();
        if (bytes != null && ViewModel != null)
        {
            await ViewModel.ScanScreenResult(bytes);
        }

        ShowHideWindow(true);
    }

    private async void BtnExit_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (await UI.ShowYesNo(ResUI.menuExitTips) != ButtonResult.Yes)
            {
                return;
            }

            _blCloseByUser = true;
            StorageUI();

            await AppManager.Instance.AppExitAsync(true);
        }
        catch
        {
            // Ignore
        }
    }

    private void Shutdown(bool obj)
    {
        if (obj is bool b && _blCloseByUser == false)
        {
            _blCloseByUser = b;
        }
        StorageUI();
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            HotkeyManager.Instance.Dispose();
            desktop.Shutdown();
        }
    }

    #endregion Event

    #region UI

    public void ShowHideWindow(bool? blShow)
    {
        var bl = blShow ??
                    (Utils.IsLinux() || Utils.IsMacOS()
                    ? (!AppManager.Instance.ShowInTaskbar ^ (WindowState == WindowState.Minimized))
                    : !AppManager.Instance.ShowInTaskbar);
        if (bl)
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Focus();
        }
        else
        {
            if (Utils.IsLinux() && _config.UiItem.Hide2TrayWhenClose == false)
            {
                WindowState = WindowState.Minimized;
                return;
            }

            foreach (var ownedWindow in OwnedWindows)
            {
                ownedWindow.Close();
            }
            Hide();
        }

        AppManager.Instance.ShowInTaskbar = bl;
    }

    protected override void OnLoaded(object? sender, RoutedEventArgs e)
    {
        base.OnLoaded(sender, e);
        if (_config.UiItem.AutoHideStartup)
        {
            ShowHideWindow(false);
        }
    }

    private void StorageUI()
    {
        ConfigTextHandler.SaveWindowSizeItem(GetType().Name, Width, Height);
    }

    private void ToggleSidebar()
    {
        var compact = !sidebar.Classes.Contains("compact");
        sidebar.Classes.Set("compact", compact);
        sidebar.Width = compact ? 68 : 208;
    }

    private void ShowSelectedPage()
    {
        if (ViewModel is null)
        {
            return;
        }

        pageContent.Content = navBottom.SelectedIndex >= 0
            ? GetSettingsPage(ViewModel)
            : navList.SelectedIndex switch
            {
                1 => GetServersPage(ViewModel),
                2 => GetSubscriptionsPage(ViewModel),
                3 => GetRulesPage(ViewModel),
                4 => _msgView ??= new MsgView { DataContext = ViewModel.MsgViewModel },
                _ => GetHomePage(ViewModel),
            };
    }

    private Control GetHomePage(MainWindowViewModel main)
    {
        if (_homeView is null)
        {
            var view = new HomeView { DataContext = main.HomeViewModel };
            view.btnServer.Click += (_, _) => navList.SelectedIndex = 1;
            view.btnAllServers.Click += (_, _) => navList.SelectedIndex = 1;
            view.btnImport.Click += (_, _) => btnAddConfig.Flyout?.ShowAt(view.btnImport);
            _homeView = view;
        }
        return _homeView;
    }

    private Control GetServersPage(MainWindowViewModel main)
    {
        if (_profilesView is null)
        {
            var view = new ProfilesView { DataContext = main.ProfilesViewModel };
            view.btnImport.Click += (_, _) => btnAddConfig.Flyout?.ShowAt(view.btnImport);
            _profilesView = view;
        }
        return _profilesView;
    }

    private Control GetSubscriptionsPage(MainWindowViewModel main)
    {
        if (_subscriptionsView is null)
        {
            _subscriptionsView = new SubscriptionsView { DataContext = main.CreateSubscriptionsPage() };
            _subscriptionsView.Attach(main);
        }
        else
        {
            // Groups can also be edited from the servers page.
            _ = _subscriptionsView.ViewModel?.RefreshSubItems();
        }
        return _subscriptionsView;
    }

    private Control GetRulesPage(MainWindowViewModel main)
    {
        if (_rulesView is null)
        {
            _rulesView = new RulesView { DataContext = main.CreateRulesPage() };
        }
        else
        {
            // The active rule set can also be changed on the home page.
            _ = _rulesView.ViewModel?.RefreshRoutingItems();
        }
        return _rulesView;
    }

    private Control GetSettingsPage(MainWindowViewModel main)
    {
        if (_settingsView is null)
        {
            _settingsView = new SettingsView { DataContext = main };
            _settingsView.conTheme.Content = _themeSettingView;
            _settingsView.btnExit.Click += BtnExit_Click;
            _settingsView.btnTools.Click += (_, _) => ShowSubPage(GetToolsPage(main));
            _settingsView.btnProxies.Click += (_, _) => ShowSubPage(_clashProxiesView ??= new ClashProxiesView { DataContext = main.ClashProxiesViewModel });
            _settingsView.btnConnections.Click += (_, _) => ShowSubPage(_clashConnectionsView ??= new ClashConnectionsView { DataContext = main.ClashConnectionsViewModel });
        }
        return _settingsView;
    }

    private Control GetToolsPage(MainWindowViewModel main)
    {
        if (_toolsView is null)
        {
            _toolsView = new ToolsView { DataContext = main.ToolsViewModel };
            _toolsView.btnBack.Click += (_, _) => navBottom.SelectedIndex = 0;
        }
        return _toolsView;
    }

    /// <summary>
    /// Shows a page that belongs to settings; clicking Settings again must lead back.
    /// </summary>
    private void ShowSubPage(Control page)
    {
        pageContent.Content = page;
        navBottom.SelectedIndex = -1;
    }

    #endregion UI
}
