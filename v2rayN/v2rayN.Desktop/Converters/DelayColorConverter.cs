using Avalonia.Data.Converters;

namespace v2rayN.Desktop.Converters;

public class DelayColorConverter : IValueConverter
{
    private static readonly IBrush _reachable = new SolidColorBrush(Color.FromRgb(0x10, 0xB9, 0x81));
    private static readonly IBrush _unreachable = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80));

    public static readonly FuncValueConverter<int, bool> IsReachable = new(delay => delay > 0);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return (value?.ToString()).ToInt() > 0 ? _reachable : _unreachable;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return null;
    }
}
