using Avalonia.VisualTree;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

/// <summary>
/// Search box of the title bar with its list of results.
/// </summary>
public partial class GlobalSearch : UserControl
{
    private readonly DispatcherTimer _delay = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private int _version;

    public Func<string, Task<List<SearchResult>>>? Source { get; set; }

    public GlobalSearch()
    {
        InitializeComponent();

        // The title bar around this control is always left to right.
        txtSearch.FlowDirection = Rtl.Flow;
        if (popup.Child is Control child)
        {
            child.FlowDirection = Rtl.Flow;
        }

        _delay.Tick += async (_, _) => await RefreshAsync();
        txtSearch.TextChanged += (_, _) =>
        {
            _delay.Stop();
            _delay.Start();
        };
        txtSearch.AddHandler(KeyDownEvent, TxtSearch_KeyDown, RoutingStrategies.Tunnel);
        lstSearch.Tapped += (_, e) =>
        {
            if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) != null)
            {
                OpenSelected();
            }
        };
    }

    private async Task RefreshAsync()
    {
        _delay.Stop();
        var version = ++_version;
        var text = txtSearch.Text?.Trim();
        if (text.IsNullOrEmpty() || Source is null)
        {
            popup.IsOpen = false;
            return;
        }

        try
        {
            var results = await Source(text);
            // A newer search started while the database was read.
            if (version != _version)
            {
                return;
            }
            lstSearch.ItemsSource = results;
            lstSearch.SelectedIndex = results.Count > 0 ? 0 : -1;
            lstSearch.IsVisible = results.Count > 0;
            txtNone.IsVisible = results.Count == 0;
            popup.IsOpen = true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("GlobalSearch", ex);
        }
    }

    private async void TxtSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down or Key.Up when popup.IsOpen && lstSearch.ItemCount > 0:
                e.Handled = true;
                lstSearch.SelectedIndex = Math.Clamp(lstSearch.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, lstSearch.ItemCount - 1);
                lstSearch.ScrollIntoView(lstSearch.SelectedIndex);
                break;

            case Key.Enter:
                e.Handled = true;
                if (_delay.IsEnabled || !popup.IsOpen)
                {
                    await RefreshAsync();
                }
                OpenSelected();
                break;

            case Key.Escape:
                e.Handled = true;
                Reset();
                break;
        }
    }

    private void OpenSelected()
    {
        if (popup.IsOpen && lstSearch.SelectedItem is SearchResult result)
        {
            Reset();
            result.Open();
        }
    }

    private void Reset()
    {
        _version++;
        popup.IsOpen = false;
        txtSearch.Text = string.Empty;
    }
}
