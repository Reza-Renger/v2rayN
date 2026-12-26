using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class ToolsView : ReactiveUserControl<ToolsViewModel>
{
    public ToolsView()
    {
        InitializeComponent();

        btnSpeedActive.Click += async (_, _) => await RunAsync(vm => vm.TestActiveSpeedAsync());
        btnAllDelay.Click += async (_, _) => await RunAsync(vm => vm.TestAllDelayAsync());
        btnAllSpeed.Click += async (_, _) => await RunAsync(async vm =>
        {
            if (await UI.ShowYesNo(ProfilesViewModel.DescribeSpeedTestCost(vm.ServerCount)) == ButtonResult.Yes)
            {
                await vm.TestAllSpeedAsync();
            }
        });
        btnStopTests.Click += (_, _) => ViewModel?.StopBulkTest();
        btnSaveFailover.Click += async (_, _) => await RunAsync(vm => vm.SaveFailoverAsync());
        btnScan.Click += async (_, _) => await RunAsync(vm => vm.ToggleScanAsync());
        btnApplyIp.Click += async (_, _) => await RunAsync(vm => vm.ApplySelectedIpAsync());
        btnCopyIp.Click += async (_, _) => await RunAsync(async vm =>
        {
            if (vm.SelectedResult is { } result)
            {
                await AvaUtils.SetClipboardData(this, result.Ip);
            }
        });
    }

    public void ShowScanner()
    {
        expScan.IsExpanded = true;
        // The card has its full height only after the next layout.
        Dispatcher.UIThread.Post(expScan.BringIntoView, DispatcherPriority.Background);
    }

    private async Task RunAsync(Func<ToolsViewModel, Task> action)
    {
        try
        {
            if (ViewModel is { } vm)
            {
                await action(vm);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("ToolsView", ex);
            NoticeManager.Instance.Enqueue(ex.Message);
        }
    }
}
