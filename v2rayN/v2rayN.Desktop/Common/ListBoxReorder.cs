using Avalonia.VisualTree;

namespace v2rayN.Desktop.Common;

/// <summary>
/// Lets the rows of a list be dragged to another position with the mouse.
/// </summary>
public sealed class ListBoxReorder
{
    private const double DragThreshold = 8;
    private const string TargetClass = "dropTarget";

    private readonly ListBox _list;
    private readonly Func<int, int, Task> _move;
    private Point _start;
    private int _from = -1;
    private bool _isDragging;
    private ListBoxItem? _target;

    private ListBoxReorder(ListBox list, Func<int, int, Task> move)
    {
        _list = list;
        _move = move;
        list.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        list.PointerCaptureLost += (_, _) => Reset();
    }

    /// <param name="list">List whose rows can be dragged</param>
    /// <param name="move">Receives the old and the new index of the row</param>
    public static void Attach(ListBox list, Func<int, int, Task> move)
    {
        _ = new ListBoxReorder(list, move);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        Reset();
        if (e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed
            && (e.Source as Visual)?.FindAncestorOfType<Button>(true) is null
            && FindRow(e.GetPosition(_list)) is { } row)
        {
            _start = e.GetPosition(_list);
            _from = _list.IndexFromContainer(row);
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_from < 0)
        {
            return;
        }
        var position = e.GetPosition(_list);
        if (!_isDragging && Math.Abs(position.Y - _start.Y) < DragThreshold)
        {
            return;
        }
        _isDragging = true;
        SetTarget(FindRow(position));
    }

    private async void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var from = _from;
        var to = _isDragging && _target is { } target ? _list.IndexFromContainer(target) : -1;
        Reset();
        if (from < 0 || to < 0 || from == to)
        {
            return;
        }

        try
        {
            await _move(from, to);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("ListBoxReorder", ex);
        }
    }

    private ListBoxItem? FindRow(Point position)
    {
        return (_list.InputHitTest(position) as Visual)?.FindAncestorOfType<ListBoxItem>(true);
    }

    private void SetTarget(ListBoxItem? row)
    {
        if (ReferenceEquals(_target, row))
        {
            return;
        }
        _target?.Classes.Remove(TargetClass);
        _target = row;
        _target?.Classes.Add(TargetClass);
    }

    private void Reset()
    {
        SetTarget(null);
        _from = -1;
        _isDragging = false;
    }
}
