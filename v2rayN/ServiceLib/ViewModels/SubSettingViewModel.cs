namespace ServiceLib.ViewModels;

public partial class SubSettingViewModel : MyReactiveObject
{
    public Interaction<string, bool> ShowYesNoInteraction { get; } = new();
    public Interaction<string, RxVoid> ShareSubInteraction { get; } = new();

    public BulkObservableCollection<SubItem> SubItems { get; } = [];

    [Reactive]
    public partial SubItem SelectedSource { get; set; }

    public IList<SubItem> SelectedSources { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SubAddCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubDeleteCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubEditCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubShareCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveTopCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveUpCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveDownCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> MoveBottomCmd { get; }
    /// <summary>
    /// Raised after each saved change, for pages that have no closing dialog to report it.
    /// </summary>
    public EventChannel<RxVoid> Modified { get; } = new();

    /// <summary>
    /// Raised with the id of a new subscription, so that its servers can be fetched right away.
    /// </summary>
    public EventChannel<string> Added { get; } = new();

    public bool IsModified
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                Modified.Publish();
            }
        }
    }

    public SubSettingViewModel()
    {
        _config = ConfigTextHandler.Config;

        var canEditRemove = this.WhenAnyValue(
           x => x.SelectedSource,
           selectedSource => selectedSource != null && !selectedSource.Id.IsNullOrEmpty());

        SubAddCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(true);
        });
        SubDeleteCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await DeleteSubAsync();
        }, canEditRemove);
        SubEditCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await EditSubAsync(false);
        }, canEditRemove);
        SubShareCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ShareSubInteraction.HandleSafe(SelectedSource?.Url);
        }, canEditRemove);
        MoveTopCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveSub(EMove.Top);
        }, canEditRemove);
        MoveUpCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveSub(EMove.Up);
        }, canEditRemove);
        MoveDownCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveSub(EMove.Down);
        }, canEditRemove);
        MoveBottomCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await MoveSub(EMove.Bottom);
        }, canEditRemove);

        _ = Init();
    }

    private async Task Init()
    {
        SelectedSource = new();

        await RefreshSubItems();
    }

    public async Task RefreshSubItems()
    {
        SubItems.ReplaceRange(await ConfigDbQuery.SubItems());
    }

    public async Task EditSubAsync(bool blNew)
    {
        SubItem item;
        if (blNew)
        {
            item = new();
        }
        else
        {
            item = await ConfigDbQuery.GetSubItem(SelectedSource?.Id);
            if (item is null)
            {
                return;
            }
        }
        var subEditViewModel = new SubEditViewModel(item);
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(subEditViewModel) == true)
        {
            await RefreshSubItems();
            IsModified = true;
            if (blNew && item.IsSubscription() && item.Id.IsNotEmpty())
            {
                Added.Publish(item.Id);
            }
        }
    }

    private async Task DeleteSubAsync()
    {
        if (await ShowYesNoInteraction.HandleSafe(ResUI.RemoveServer) == false)
        {
            return;
        }

        foreach (var it in SelectedSources ?? [SelectedSource])
        {
            await ConfigDbHandler.DeleteSubItem(it.Id);
        }
        await RefreshSubItems();
        NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
        IsModified = true;
    }

    public async Task MoveSub(EMove eMove)
    {
        if (SelectedSource is null || SelectedSource.Id.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.PleaseSelectServer);
            return;
        }
        var index = SubItems.IndexOf(SelectedSource);
        if (index < 0)
        {
            return;
        }
        var targetIndex = eMove switch
        {
            EMove.Top => 0,
            EMove.Up => index - 1,
            EMove.Down => index + 1,
            EMove.Bottom => SubItems.Count - 1,
            _ => index,
        };
        if (targetIndex == index || targetIndex < 0 || targetIndex >= SubItems.Count)
        {
            return;
        }
        var item = SubItems[index];
        SubItems.RemoveAt(index);
        SubItems.Insert(targetIndex, item);
        SelectedSource = item;
        await SaveSortAsync();
    }

    /// <summary>
    /// Persist the current row order of SubItems as sort values.
    /// </summary>
    public async Task SaveSortAsync()
    {
        try
        {
            for (var i = 0; i < SubItems.Count; i++)
            {
                var item = SubItems[i];
                item.Sort = (i + 1) * 10;
                await ConfigDbHandler.AddSubItem(item);
            }
            IsModified = true;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(SubSettingViewModel), ex);
        }
    }
}
