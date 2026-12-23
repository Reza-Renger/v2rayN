using DialogHostAvalonia;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class SettingsView : ReactiveUserControl<MainWindowViewModel>
{
    private CheckUpdateView? _checkUpdateView;
    private BackupAndRestoreView? _backupAndRestoreView;

    public SettingsView()
    {
        InitializeComponent();

        btnTunOptions.Click += (_, _) => OptionSettingWindow.StartTab = OptionSettingWindow.TabTun;
        btnProxyOptions.Click += (_, _) => OptionSettingWindow.StartTab = OptionSettingWindow.TabSystemProxy;
        btnAppOptions.Click += (_, _) => OptionSettingWindow.StartTab = OptionSettingWindow.TabApp;
        btnUwp.Click += (_, _) => ProcUtils.StartUwpLoopbackTool();
        btnCheckUpdate.Click += BtnCheckUpdate_Click;
        btnBackup.Click += BtnBackup_Click;
        AddProjectLinks();
    }

    private void BtnCheckUpdate_Click(object? sender, RoutedEventArgs e)
    {
        _checkUpdateView ??= new CheckUpdateView();
        _checkUpdateView.ViewModel = ViewModel?.CheckUpdateViewModel;
        DialogHost.Show(_checkUpdateView);

        AppEvents.HasUpdateNotified.Publish(false);
    }

    private void BtnBackup_Click(object? sender, RoutedEventArgs e)
    {
        _backupAndRestoreView ??= new BackupAndRestoreView();
        _backupAndRestoreView.ViewModel = ViewModel?.BackupAndRestoreViewModel;
        DialogHost.Show(_backupAndRestoreView);
    }

    private void AddProjectLinks()
    {
        foreach (var it in CoreInfoManager.Instance.GetCoreInfo()
            .Where(t => t.CoreType is not ECoreType.v2fly and not ECoreType.hysteria and not ECoreType.v2rayN))
        {
            var url = it.Url?.Replace("/releases", "");
            var link = new Button { Content = it.CoreType.ToString().Replace("_", "-") };
            link.Classes.Add("ghost");
            link.Click += (_, _) => ProcUtils.ProcessStart(url);
            panelLinks.Children.Add(link);
        }
    }
}
