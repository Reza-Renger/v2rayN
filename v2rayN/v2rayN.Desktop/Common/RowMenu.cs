namespace v2rayN.Desktop.Common;

/// <summary>
/// Opens the context menu of a list from the button at the end of a row.
/// </summary>
public static class RowMenu
{
    public static void Open(ListBox list, object? sender)
    {
        if (sender is not Button { DataContext: { } item })
        {
            return;
        }
        // Keep a selection of several rows, the menu then applies to all of them.
        if (list.SelectedItems?.Contains(item) != true)
        {
            list.SelectedItem = item;
        }
        list.ContextMenu?.Open(list);
    }
}
