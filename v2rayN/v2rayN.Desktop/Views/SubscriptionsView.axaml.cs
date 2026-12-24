using Avalonia.VisualTree;
using DialogHostAvalonia;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class SubscriptionsView : ReactiveUserControl<SubSettingViewModel>
{
    private bool _isDndRegistered;
    private SubscriptionWorkflowView? _workflowView;
    private MainWindowViewModel? _main;

    public SubscriptionsView()
    {
        InitializeComponent();

        lstSubscription.DoubleTapped += (_, e) =>
        {
            var source = e.Source as Visual;
            if (source?.FindAncestorOfType<ListBoxItem>(true) != null && source.FindAncestorOfType<Button>(true) is null)
            {
                ViewModel?.EditSubAsync(false);
            }
        };
        lstSubscription.SelectionChanged += (_, _) =>
        {
            if (ViewModel != null)
            {
                ViewModel.SelectedSources = lstSubscription.SelectedItems.Cast<SubItem>().ToList();
            }
        };

        this.WhenActivated(disposables =>
        {
            this.Bind(ViewModel, vm => vm.SelectedSource, v => v.lstSubscription.SelectedItem).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.SubAddCmd, v => v.menuAddManual).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubDeleteCmd, v => v.menuSubDelete).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubEditCmd, v => v.menuSubEdit).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.SubShareCmd, v => v.menuSubShare).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveTopCmd, v => v.menuMoveTop).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveUpCmd, v => v.menuMoveUp).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveDownCmd, v => v.menuMoveDown).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.MoveBottomCmd, v => v.menuMoveBottom).DisposeWith(disposables);

            if (ConfigTextHandler.Config.UiItem.EnableDragDropSort && !_isDndRegistered)
            {
                ListBoxReorder.Attach(lstSubscription, MoveAsync);
                _isDndRegistered = true;
            }

            ViewModel.ShowYesNoInteraction.RegisterHandler(async interaction =>
            {
                var result = await UI.ShowYesNo(interaction.Input);
                interaction.SetOutput(result == ButtonResult.Yes);
            }).DisposeWith(disposables);

            ViewModel.ShareSubInteraction.RegisterHandler(async interaction =>
            {
                var url = interaction.Input;
                if (url.IsNotEmpty())
                {
                    await DialogHost.Show(new QrcodeView(url));
                }
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);
        });
    }

    public void Attach(MainWindowViewModel main)
    {
        _main = main;
        btnAddLink.Click += async (_, _) => await AddLinkAsync();
        txtSubLink.KeyDown += async (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Return)
            {
                e.Handled = true;
                await AddLinkAsync();
            }
        };
        main.WhenAnyValue(x => x.IsUpdatingSubscriptions)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(busy =>
            {
                btnAddLink.IsEnabled = !busy;
                btnUpdate.IsEnabled = !busy;
                txtSubBusy.IsVisible = busy;
                txtSubHint.IsVisible = !busy;
            });
        menuWorkflow.Click += (_, _) =>
        {
            _workflowView ??= new SubscriptionWorkflowView();
            _workflowView.ViewModel = main.SubscriptionWorkflowViewModel;
            DialogHost.Show(_workflowView);
        };
    }

    private async Task MoveAsync(int from, int to)
    {
        if (ViewModel != null)
        {
            ViewModel.SubItems.Move(from, to);
            await ViewModel.SaveSortAsync();
        }
    }

    private async Task AddLinkAsync()
    {
        try
        {
            if (_main is null || !await _main.AddSubscriptionAsync(txtSubLink.Text))
            {
                return;
            }
            txtSubLink.Text = string.Empty;
            if (ViewModel != null)
            {
                await ViewModel.RefreshSubItems();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SubscriptionsView", ex);
        }
    }

    private async void BtnUpdateOne_Click(object? sender, RoutedEventArgs e)
    {
        if (_main != null && sender is Button { DataContext: SubItem item })
        {
            await _main.UpdateSubscriptionsAsync(item.Id);
        }
    }

    private async void BtnEdit_Click(object? sender, RoutedEventArgs e)
    {
        if (ViewModel != null && sender is Button { DataContext: SubItem item })
        {
            lstSubscription.SelectedItems?.Clear();
            lstSubscription.SelectedItem = item;
            await ViewModel.EditSubAsync(false);
        }
    }

    private void BtnMore_Click(object? sender, RoutedEventArgs e)
    {
        RowMenu.Open(lstSubscription, sender);
    }
}
