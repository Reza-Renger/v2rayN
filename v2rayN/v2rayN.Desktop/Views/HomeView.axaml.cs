using Avalonia.VisualTree;

namespace v2rayN.Desktop.Views;

public partial class HomeView : ReactiveUserControl<HomeViewModel>
{
    public HomeView()
    {
        InitializeComponent();

        btnConnect.Click += async (_, _) => await RunAsync(vm => vm.ToggleConnectionAsync());
        btnPsiphon.Click += async (_, _) => await RunAsync(vm => vm.TogglePsiphonAsync());
        btnAllowInternet.Click += async (_, _) => await RunAsync(vm => vm.AllowInternetAsync());
        btnChainEntry.Click += async (_, _) => await RunAsync(vm => vm.PickChainEntryAsync());
        btnChainExit.Click += async (_, _) => await RunAsync(vm => vm.PickChainExitAsync());
        lstQuick.DoubleTapped += LstQuick_DoubleTapped;
    }

    private async void LstQuick_DoubleTapped(object? sender, TappedEventArgs e)
    {
        // Two quick clicks on the star are not a request to switch.
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(true) != null)
        {
            return;
        }
        await RunAsync(vm => vm.ConnectToAsync((lstQuick.SelectedItem as HomeServerItem)?.Profile.IndexId));
    }

    private async void BtnUse_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HomeServerItem item })
        {
            await RunAsync(vm => vm.ConnectToAsync(item.Profile.IndexId));
        }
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
