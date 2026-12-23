using Avalonia.VisualTree;

namespace v2rayN.Desktop.Views;

public partial class HomeView : ReactiveUserControl<HomeViewModel>
{
    private const double MinContentHeight = 740;

    public HomeView()
    {
        InitializeComponent();

        btnConnect.Click += async (_, _) => await RunAsync(vm => vm.ToggleConnectionAsync());
        // The cards share the height of the window and only scroll when it is too small for them.
        scroller.SizeChanged += (_, e) => viewport.Height = Math.Max(e.NewSize.Height, MinContentHeight);
        lstQuick.DoubleTapped += LstQuick_DoubleTapped;
    }

    private async void LstQuick_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // Two quick clicks on the star are not a request to switch.
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(true) != null)
        {
            return;
        }
        await RunAsync(vm => vm.SwitchServerAsync((lstQuick.SelectedItem as HomeServerItem)?.Profile.IndexId));
    }

    private async void BtnFavorite_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HomeServerItem item })
        {
            await RunAsync(vm => vm.ToggleFavoriteAsync(item.Profile.IndexId));
        }
    }

    private async Task RunAsync(Func<HomeViewModel, Task> action)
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
            Logging.SaveLog("HomeView", ex);
        }
    }
}
