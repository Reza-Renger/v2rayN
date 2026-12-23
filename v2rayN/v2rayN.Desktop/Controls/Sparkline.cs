namespace v2rayN.Desktop.Controls;

/// <summary>
/// A single thin line, right-aligned while fewer than <see cref="Capacity"/> samples exist.
/// </summary>
public class Sparkline : Control
{
    private const int Capacity = 60;

    // KB/s; keeps background chatter from filling the whole height
    private const double MinScale = 32;

    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<Sparkline, IReadOnlyList<double>?>(nameof(Values));

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(Stroke));

    static Sparkline()
    {
        AffectsRender<Sparkline>(ValuesProperty, StrokeProperty);
    }

    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (Stroke is not { } stroke || Values is not { Count: > 1 } values || width <= 0 || height <= 2)
        {
            return;
        }

        var peak = Math.Max(MinScale, values.Max());
        var step = width / (Capacity - 1);
        var offset = Capacity - values.Count;

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            for (var i = 0; i < values.Count; i++)
            {
                var point = new Point((offset + i) * step, height - 1 - ((height - 2) * values[i] / peak));
                if (i == 0)
                {
                    ctx.BeginFigure(point, false);
                }
                else
                {
                    ctx.LineTo(point);
                }
            }
            ctx.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(stroke, 1.2), line);
    }
}
