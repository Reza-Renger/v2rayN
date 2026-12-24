using Avalonia.Controls.Notifications;
using Avalonia.VisualTree;
using DialogHostAvalonia;
using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop.Views;

public partial class MainWindow : WindowBase<MainWindowViewModel>
{
    private const int MaxServerResults = 8;
    private const int MaxRuleResults = 4;

    /// <summary>
    /// In the order of the sidebar; the last two are at its bottom.
    /// </summary>
    private enum EPage
    {
        Home,
        Servers,
        AddConfig,
        Subscriptions,
        Rules,
        Logs,
        Tools,
        Settings
    }

    private static Config _config;
    private readonly WindowNotificationManager? _manager;
    private readonly ThemeSettingView _themeSettingView;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _blCloseByUser = false;
    private Interactive? _frame;
    private ESysProxyType? _iconType;

    private HomeView? _homeView;
    private AddConfigView? _addConfigView;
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
        Opened += (_, _) => KeepShortcutsWorking();
        titleBar.PointerPressed += TitleBar_PointerPressed;
        ConnectNavigation(navList, navBottom);
        ConnectNavigation(navBottom, navList);
        search.Source = FindAsync;
        txtVersion.Text = Utils.GetVersionInfo();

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

    /// <summary>
    /// Windows drags the window by the title bar itself; this covers the systems and cases where it does not.
    /// </summary>
    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // The results of the search are a window of their own, but their clicks arrive here as well.
        if (e.Handled
            || e.Source is not Visual source
            || TopLevel.GetTopLevel(source) != this
            || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            || source.FindAncestorOfType<GlobalSearch>(true) != null)
        {
            return;
        }
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        else
        {
            BeginMoveDrag(e);
        }
        e.Handled = true;
    }

    /// <summary>
    /// The minimize, maximize and close buttons are drawn next to this window, not inside it. Once one of
    /// them had the focus, no key reached the window any more.
    /// </summary>
    private void KeepShortcutsWorking()
    {
        // The window opens again each time it comes back from the tray.
        if (this.GetVisualParent() is not Interactive frame || frame == _frame)
        {
            return;
        }
        _frame = frame;

        foreach (var button in frame.GetVisualDescendants().OfType<Button>().Where(t => !this.IsVisualAncestorOf(t)))
        {
            button.Focusable = false;
        }
        frame.AddHandler(KeyDownEvent, (sender, e) =>
        {
            if (e.Source is Visual source && source != this && !this.IsVisualAncestorOf(source))
            {
                MainWindow_KeyDown(sender, e);
            }
        });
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

                case >= Key.D1 and <= Key.D8:
                    SelectPage((EPage)(e.Key - Key.D1));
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

    private void ShowSelectedPage()
    {
        if (ViewModel is null)
        {
            return;
        }

        pageContent.Content = CurrentPage switch
        {
            EPage.Servers => GetServersPage(ViewModel),
            EPage.AddConfig => _addConfigView ??= new AddConfigView { DataContext = ViewModel },
            EPage.Subscriptions => GetSubscriptionsPage(ViewModel),
            EPage.Rules => GetRulesPage(ViewModel),
            EPage.Logs => _msgView ??= new MsgView { DataContext = ViewModel.MsgViewModel },
            EPage.Tools => GetToolsPage(ViewModel),
            EPage.Settings => GetSettingsPage(ViewModel),
            _ => GetHomePage(ViewModel),
        };
    }

    private EPage CurrentPage => navBottom.SelectedIndex >= 0
        ? EPage.Tools + navBottom.SelectedIndex
        : (EPage)Math.Max(0, navList.SelectedIndex);

    private void SelectPage(EPage page)
    {
        if (page >= EPage.Tools)
        {
            navBottom.SelectedIndex = page - EPage.Tools;
        }
        else
        {
            navList.SelectedIndex = (int)page;
        }
        ShowSelectedPage();
    }

    /// <summary>
    /// The sidebar consists of two lists of which only one has a selection.
    /// </summary>
    private void ConnectNavigation(ListBox list, ListBox other)
    {
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                other.SelectedIndex = -1;
                ShowSelectedPage();
            }
        };
        // An entry stays selected while one of its sub pages is open; choosing it again leads back.
        list.Tapped += (_, _) => ShowSelectedPage();
    }

    private async Task<List<SearchResult>> FindAsync(string text)
    {
        if (ViewModel is not { } main)
        {
            return [];
        }

        var pages = new (EPage Page, string Title, string Icon)[]
        {
            (EPage.Home, ResUI.GbNavHome, "IconHome"),
            (EPage.Servers, ResUI.GbNavServers, "IconServers"),
            (EPage.AddConfig, ResUI.GbNavAdd, "IconPlus"),
            (EPage.Subscriptions, ResUI.GbNavSubscriptions, "IconSubscriptions"),
            (EPage.Rules, ResUI.GbNavRules, "IconRules"),
            (EPage.Logs, ResUI.GbNavLogs, "IconLogs"),
            (EPage.Tools, ResUI.GbTools, "IconTools"),
            (EPage.Settings, ResUI.GbNavSettings, "IconSettings"),
        };
        var results = pages
            .Where(t => t.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .Select(t => new SearchResult(t.Title, ResUI.GbKeyPages, GetIcon(t.Icon), () => SelectPage(t.Page)))
            .ToList();

        var servers = await ConfigDbQuery.ProfileModels(string.Empty, text) ?? [];
        results.AddRange(servers.Take(MaxServerResults)
            .Select(t => new SearchResult(t.Remarks, $"{t.ConfigType} · {t.Address}", GetIcon("IconServers"), () => ShowServer(main, t))));

        var rules = await ConfigDbQuery.RoutingItems() ?? [];
        results.AddRange(rules
            .Where(t => $"{t.Remarks} {t.RuleSet}".Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .Take(MaxRuleResults)
            .Select(t => new SearchResult(t.Remarks, ResUI.GbNavRules, GetIcon("IconRules"), () => ShowRuleSet(t.Id))));
        return results;
    }

    private Geometry? GetIcon(string key)
    {
        return this.TryFindResource(key, out var icon) ? icon as Geometry : null;
    }

    private async void ShowServer(MainWindowViewModel main, ProfileItemModel server)
    {
        try
        {
            SelectPage(EPage.Servers);
            var profiles = main.ProfilesViewModel;
            // The server can belong to any group.
            profiles.SelectedSub = profiles.SubItems.FirstOrDefault() ?? profiles.SelectedSub;
            profiles.ServerFilter = server.Remarks.IsNullOrEmpty() ? server.Address : server.Remarks;
            await profiles.RefreshServers();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindow", ex);
        }
    }

    private async void ShowRuleSet(string id)
    {
        try
        {
            SelectPage(EPage.Rules);
            if (_rulesView?.ViewModel is { } rules)
            {
                await rules.RefreshRoutingItems();
                rules.SelectedSource = rules.RoutingItems.FirstOrDefault(t => t.Id == id) ?? rules.SelectedSource;
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MainWindow", ex);
        }
    }

    private Control GetHomePage(MainWindowViewModel main)
    {
        if (_homeView is null)
        {
            var view = new HomeView { DataContext = main.HomeViewModel };
            view.btnServer.Click += (_, _) => SelectPage(EPage.Servers);
            view.btnAllServers.Click += (_, _) => SelectPage(EPage.Servers);
            view.btnImport.Click += (_, _) => SelectPage(EPage.AddConfig);
            view.btnScanQr.Command = main.AddServerViaScanCmd;
            view.btnScanQr.IsVisible = Utils.IsWindows();
            view.btnClipboard.Command = main.AddServerViaClipboardCmd;
            view.btnScanner.Click += (_, _) =>
            {
                SelectPage(EPage.Tools);
                _toolsView?.ShowScanner();
            };
            view.btnTestAll.Command = main.ProfilesViewModel.FastRealPingCmd;
            _homeView = view;
        }
        return _homeView;
    }

    private Control GetServersPage(MainWindowViewModel main)
    {
        if (_profilesView is null)
        {
            var view = new ProfilesView { DataContext = main.ProfilesViewModel };
            view.btnImport.Click += (_, _) => SelectPage(EPage.AddConfig);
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
            _subscriptionsView.btnUpdate.Click += BtnUpdate_Click;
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
            _settingsView.btnProxies.Click += (_, _) => pageContent.Content = GetProxiesPage(main);
            _settingsView.btnConnections.Click += (_, _) => pageContent.Content = GetConnectionsPage(main);
        }
        return _settingsView;
    }

    private Control GetToolsPage(MainWindowViewModel main)
    {
        return _toolsView ??= new ToolsView { DataContext = main.ToolsViewModel };
    }

    private Control GetProxiesPage(MainWindowViewModel main)
    {
        if (_clashProxiesView is null)
        {
            _clashProxiesView = new ClashProxiesView { DataContext = main.ClashProxiesViewModel };
            _clashProxiesView.btnBack.Click += (_, _) => ShowSelectedPage();
        }
        return _clashProxiesView;
    }

    private Control GetConnectionsPage(MainWindowViewModel main)
    {
        if (_clashConnectionsView is null)
        {
            _clashConnectionsView = new ClashConnectionsView { DataContext = main.ClashConnectionsViewModel };
            _clashConnectionsView.btnBack.Click += (_, _) => ShowSelectedPage();
        }
        return _clashConnectionsView;
    }

    #endregion UI
}
