using Avalonia.VisualTree;
using v2rayN.Desktop.Base;

namespace v2rayN.Desktop.Views;

public partial class ProfilesSelectWindow : WindowBase<ProfilesSelectViewModel>
{
    public ProfilesSelectWindow()
    {
        InitializeComponent();

        btnCancel.Click += (_, _) => Close();
        Opened += (_, _) => txtServerFilter.Focus();
        txtServerFilter.KeyDown += TxtServerFilter_KeyDown;
        // Before the default button of the window reacts to Enter
        lstProfiles.AddHandler(KeyDownEvent, LstProfiles_KeyDown, RoutingStrategies.Tunnel);
        lstProfiles.SelectionChanged += LstProfiles_SelectionChanged;
        lstProfiles.DoubleTapped += LstProfiles_DoubleTapped;

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.ProfileItems, v => v.lstProfiles.ItemsSource).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.SelectedProfile, v => v.lstProfiles.SelectedItem).DisposeWith(disposables);

            this.Bind(ViewModel, vm => vm.SelectedSub, v => v.lstGroup.SelectedItem).DisposeWith(disposables);
            this.Bind(ViewModel, vm => vm.ServerFilter, v => v.txtServerFilter.Text).DisposeWith(disposables);

            this.BindCommand(ViewModel, vm => vm.SaveCmd, v => v.btnSave).DisposeWith(disposables);

            this.WhenAnyValue(x => x.ViewModel.MultiSelect)
                .Subscribe(AllowMultiSelect)
                .DisposeWith(disposables);

            ViewModel.ProfilesFocusInteraction.RegisterHandler(interaction =>
            {
                lstProfiles.Focus();
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);
        });
    }

    private void AllowMultiSelect(bool allow)
    {
        if (allow)
        {
            lstProfiles.SelectionMode = SelectionMode.Multiple;
            lstProfiles.SelectedItems?.Clear();
        }
        else
        {
            lstProfiles.SelectionMode = SelectionMode.Single;
        }
    }

    private void LstProfiles_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ViewModel != null)
        {
            ViewModel.SelectedProfiles = lstProfiles.SelectedItems.Cast<ProfileItemModel>().ToList();
        }
    }

    private void LstProfiles_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) != null)
        {
            ViewModel?.SelectFinish();
            e.Handled = true;
        }
    }

    private void LstProfiles_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            if (e.Key == Key.A)
            {
                if (ViewModel?.MultiSelect == true)
                {
                    lstProfiles.SelectAll();
                }
                e.Handled = true;
            }
        }
        else
        {
            if (e.Key is Key.Enter or Key.Return)
            {
                ViewModel?.SelectFinish();
                e.Handled = true;
            }
        }
    }

    private async void TxtServerFilter_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return or Key.Down) || ViewModel is null)
        {
            return;
        }
        // Otherwise Enter would confirm the server that was selected before the search
        e.Handled = true;
        try
        {
            await ViewModel.ApplyFilterNow();
            Dispatcher.UIThread.Post(FocusSelected, DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("ProfilesSelectWindow", ex);
        }
    }

    private void FocusSelected()
    {
        var index = lstProfiles.SelectedIndex;
        if (index < 0)
        {
            return;
        }
        lstProfiles.ScrollIntoView(index);
        lstProfiles.ContainerFromIndex(index)?.Focus();
    }
}
