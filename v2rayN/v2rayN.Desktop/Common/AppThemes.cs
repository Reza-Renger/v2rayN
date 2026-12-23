namespace v2rayN.Desktop.Common;

public static class AppThemes
{
    public const string DefaultAccent = "Violet";

    public static readonly ThemeVariant Amoled = new(nameof(Amoled), ThemeVariant.Dark);

    public static readonly IReadOnlyDictionary<string, Color> Accents = new Dictionary<string, Color>
    {
        [DefaultAccent] = Color.FromRgb(0x8B, 0x7C, 0xF6),
        ["Teal"] = Color.FromRgb(0x14, 0xB8, 0xA6),
        ["Blue"] = Color.FromRgb(0x3B, 0x82, 0xF6),
        ["Green"] = Color.FromRgb(0x22, 0xC5, 0x5E),
        ["Orange"] = Color.FromRgb(0xF9, 0x73, 0x16),
        ["Pink"] = Color.FromRgb(0xEC, 0x48, 0x99),
    };

    public static void ApplyAccent(string? name)
    {
        if (Application.Current is not { } app)
        {
            return;
        }
        var color = Accents.TryGetValue(name ?? string.Empty, out var found) ? found : Accents[DefaultAccent];
        app.Resources["GorbeAccentBrush"] = new SolidColorBrush(color);
        app.Resources["GorbeAccentSoftBrush"] = new SolidColorBrush(color, 0.16);
    }
}
