using Avalonia.VisualTree;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class RulesView : ReactiveUserControl<RoutingSettingViewModel>
{
    private bool _isDndRegistered;

    public RulesView()
    {
        InitializeComponent();

        lstRoutings.DoubleTapped += (_, e) =>
        {
            var source = e.Source as Visual;
            if (source?.FindAncestorOfType<ListBoxItem>(true) != null && source.FindAncestorOfType<Button>(true) is null)
            {
                ViewModel?.RoutingAdvancedEditAsync(false);
            }
        };
        lstRoutings.SelectionChanged += (_, _) =>
        {
            if (ViewModel != null)
            {
                ViewModel.SelectedSources = lstRoutings.SelectedItems.Cast<RoutingItemModel>().ToList();
            }
        };

        cmbdomainStrategy.ItemsSource = Global.DomainStrategies;
        cmbdomainStrategy4Singbox.ItemsSource = Global.DomainStrategies4Sbox;

        this.WhenActivated(disposables =>
        {
            this.Bind(ViewModel, vm => vm.SelectedSource, v => v.lstRoutings.SelectedItem).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.DomainStrategy, v => v.cmbdomainStrategy.SelectedValue).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.DomainStrategy4Singbox, v => v.cmbdomainStrategy4Singbox.SelectedValue).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.RoutingAdvancedAddCmd, v => v.btnAdd).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RoutingAdvancedImportRulesCmd, v => v.btnImport).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RoutingAdvancedRemoveCmd, v => v.menuRemove).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.RoutingAdvancedSetDefaultCmd, v => v.menuSetDefault).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveTopCmd, v => v.menuMoveTop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveUpCmd, v => v.menuMoveUp).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveDownCmd, v => v.menuMoveDown).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveBottomCmd, v => v.menuMoveBottom).DisposeWith(disposables);

            if (ConfigTextHandler.Config.UiItem.EnableDragDropSort && !_isDndRegistered)
            {
                ListBoxReorder.Attach(lstRoutings, MoveAsync);
                _isDndRegistered = true;
            }

            ViewModel.ShowYesNoInteraction.RegisterHandler(async interaction =>
            {
                var result = await UI.ShowYesNo(interaction.Input);
                interaction.SetOutput(result == ButtonResult.Yes);
            }).DisposeWith(disposables);
        });
    }

    private async Task MoveAsync(int from, int to)
    {
        if (ViewModel != null)
        {
            ViewModel.RoutingItems.Move(from, to);
            await ViewModel.SaveSortAsync();
        }
    }

    private void BtnMore_Click(object? sender, RoutedEventArgs e)
    {
        RowMenu.Open(lstRoutings, sender);
    }

    private async void BtnEdit_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel != null)
        {
            // The menu entry works on the selection, the button on its own row.
            if (sender is Button { DataContext: RoutingItemModel item })
            {
                lstRoutings.SelectedItems?.Clear();
                lstRoutings.SelectedItem = item;
            }
            await ViewModel.RoutingAdvancedEditAsync(false);
        }
    }

    private async void BtnUse_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel != null && sender is Button { DataContext: RoutingItemModel item })
        {
            lstRoutings.SelectedItem = item;
            ViewModel.SelectedSource = item;
            await ViewModel.RoutingAdvancedSetDefault();
        }
    }
}
