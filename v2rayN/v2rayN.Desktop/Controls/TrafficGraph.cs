namespace v2rayN.Desktop.Controls;

/// <summary>
/// Draws the last minute of upload and download speed.
/// </summary>
public class TrafficGraph : Control
{
    private const int Capacity = 60;
    private const long MinScale = 64;

    public static readonly StyledProperty<IBrush?> DownBrushProperty =
        AvaloniaProperty.Register<TrafficGraph, IBrush?>(nameof(DownBrush));

    public static readonly StyledProperty<IBrush?> UpBrushProperty =
        AvaloniaProperty.Register<TrafficGraph, IBrush?>(nameof(UpBrush));

    public static readonly StyledProperty<IBrush?> GridBrushProperty =
        AvaloniaProperty.Register<TrafficGraph, IBrush?>(nameof(GridBrush));

    private readonly Queue<(long Up, long Down)> _samples = new();

    static TrafficGraph()
    {
        AffectsRender<TrafficGraph>(DownBrushProperty, UpBrushProperty, GridBrushProperty);
    }

    public IBrush? DownBrush
    {
        get => GetValue(DownBrushProperty);
        set => SetValue(DownBrushProperty, value);
    }

    public IBrush? UpBrush
    {
        get => GetValue(UpBrushProperty);
        set => SetValue(UpBrushProperty, value);
    }

    public IBrush? GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public void Push(long up, long down)
    {
        _samples.Enqueue((up, down));
        while (_samples.Count > Capacity)
        {
            _samples.Dequeue();
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (GridBrush is { } gridBrush)
        {
            var gridPen = new Pen(gridBrush, 1);
            for (var i = 1; i <= 3; i++)
            {
                var y = height * i / 4;
                context.DrawLine(gridPen, new Point(0, y), new Point(width, y));
            }
        }

        var samples = _samples.ToArray();
        if (samples.Length < 2)
        {
            return;
        }

        var peak = Math.Max(MinScale, samples.Max(t => Math.Max(t.Up, t.Down)));
        DrawSeries(context, samples.Select(t => t.Down).ToArray(), peak, DownBrush, true);
        DrawSeries(context, samples.Select(t => t.Up).ToArray(), peak, UpBrush, false);
    }

    private void DrawSeries(DrawingContext context, long[] values, long peak, IBrush? brush, bool fill)
    {
        if (brush is null)
        {
            return;
        }

        var width = Bounds.Width;
        var height = Bounds.Height;
        var step = width / (Capacity - 1);
        var offset = Capacity - values.Length;
        var points = values
            .Select((value, i) => new Point((offset + i) * step, height - 2 - ((height - 6) * value / peak)))
            .ToArray();

        if (fill)
        {
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(points[0].X, height), true);
                foreach (var point in points)
                {
                    ctx.LineTo(point);
                }
                ctx.LineTo(new Point(points[^1].X, height));
                ctx.EndFigure(true);
            }
            using (context.PushOpacity(0.18))
            {
                context.DrawGeometry(brush, null, area);
            }
        }

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(points[0], false);
            foreach (var point in points.Skip(1))
            {
                ctx.LineTo(point);
            }
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(brush, 2), line);
    }
}
