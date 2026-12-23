namespace v2rayN.Desktop.Controls;

/// <summary>
/// Download and upload of the last minute as two smooth lines on one scale; samples are in KB per second.
/// </summary>
public class TrafficChart : Control
{
    private const int Capacity = 60;
    private const int GridRows = 4;
    private const double LabelSize = 11;

    // Keeps background chatter from filling the whole height
    private const double MinPeak = 32;

    public static readonly StyledProperty<IReadOnlyList<double>?> DownProperty =
        AvaloniaProperty.Register<TrafficChart, IReadOnlyList<double>?>(nameof(Down));

    public static readonly StyledProperty<IReadOnlyList<double>?> UpProperty =
        AvaloniaProperty.Register<TrafficChart, IReadOnlyList<double>?>(nameof(Up));

    public static readonly StyledProperty<IBrush?> DownBrushProperty =
        AvaloniaProperty.Register<TrafficChart, IBrush?>(nameof(DownBrush));

    public static readonly StyledProperty<IBrush?> UpBrushProperty =
        AvaloniaProperty.Register<TrafficChart, IBrush?>(nameof(UpBrush));

    public static readonly StyledProperty<IBrush?> GridBrushProperty =
        AvaloniaProperty.Register<TrafficChart, IBrush?>(nameof(GridBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<TrafficChart, IBrush?>(nameof(LabelBrush));

    static TrafficChart()
    {
        AffectsRender<TrafficChart>(DownProperty, UpProperty, DownBrushProperty, UpBrushProperty, GridBrushProperty, LabelBrushProperty);
    }

    public IReadOnlyList<double>? Down
    {
        get => GetValue(DownProperty);
        set => SetValue(DownProperty, value);
    }

    public IReadOnlyList<double>? Up
    {
        get => GetValue(UpProperty);
        set => SetValue(UpProperty, value);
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

    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    // Time runs from left to right in every language.
    protected override bool BypassFlowDirectionPolicies => true;

    public static string ToMbps(double kiloBytes)
    {
        return (kiloBytes * 1024 * 8 / 1_000_000).ToString("0.00", CultureInfo.InvariantCulture) + " Mbps";
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 2)
        {
            return;
        }

        if (GridBrush is { } gridBrush)
        {
            var pen = new Pen(gridBrush);
            for (var i = 0; i <= GridRows; i++)
            {
                var y = Math.Round(i * (height - 1) / GridRows) + 0.5;
                context.DrawLine(pen, new Point(0, y), new Point(width, y));
            }
        }

        var peak = Math.Max(MinPeak, Math.Max(GetPeak(Down), GetPeak(Up)));
        DrawLine(context, Up, UpBrush, peak);
        DrawLine(context, Down, DownBrush, peak);

        if (LabelBrush is { } labelBrush)
        {
            var label = new FormattedText(ToMbps(peak), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                Typeface.Default, LabelSize, labelBrush);
            context.DrawText(label, new Point(0, 3));
        }
    }

    private static double GetPeak(IReadOnlyList<double>? values)
    {
        return values is { Count: > 0 } ? values.Max() : 0;
    }

    private void DrawLine(DrawingContext context, IReadOnlyList<double>? values, IBrush? brush, double peak)
    {
        if (brush is null)
        {
            return;
        }

        values ??= [];
        var step = Bounds.Width / (Capacity - 1);
        var missing = Capacity - values.Count;
        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            var last = GetPoint(0);
            ctx.BeginFigure(last, false);
            for (var i = 1; i < Capacity; i++)
            {
                var point = GetPoint(i);
                // Level at every sample, so the curve never swings past a value.
                var middle = (last.X + point.X) / 2;
                ctx.CubicBezierTo(new Point(middle, last.Y), new Point(middle, point.Y), point);
                last = point;
            }
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(brush, 1.75), line);

        Point GetPoint(int i)
        {
            var value = i < missing ? 0 : values[i - missing];
            return new Point(i * step, Bounds.Height - 1.5 - ((Bounds.Height - 3) * value / peak));
        }
    }
}
