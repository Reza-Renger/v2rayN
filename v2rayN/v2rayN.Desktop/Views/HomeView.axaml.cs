namespace v2rayN.Desktop.Views;

public partial class HomeView : ReactiveUserControl<HomeViewModel>
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public HomeView()
    {
        InitializeComponent();

        btnConnect.Click += BtnConnect_Click;
        lstQuick.DoubleTapped += LstQuick_DoubleTapped;

        // Runs for the lifetime of the window so that the graph has no gaps after visiting other pages.
        _timer.Tick += Timer_Tick;
        _timer.Start();
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }
        var (up, down) = ViewModel.Tick();
        graph.Push(up, down);
        UpdateStateClasses();
    }

    private void UpdateStateClasses()
    {
        var state = ViewModel?.State ?? EConnectionState.Disconnected;
        foreach (var classes in new[] { btnConnect.Classes, ring.Classes })
        {
            classes.Set("connected", state == EConnectionState.Connected);
            classes.Set("connecting", state == EConnectionState.Connecting);
            classes.Set("failed", state == EConnectionState.Failed);
        }
    }

    private async void BtnConnect_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel != null)
            {
                await ViewModel.ToggleConnectionAsync();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeView", ex);
        }
    }

    private async void LstQuick_DoubleTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (ViewModel != null && lstQuick.SelectedItem is ProfileItemModel item)
            {
                await ViewModel.SwitchServerAsync(item.IndexId);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("HomeView", ex);
        }
    }
}
