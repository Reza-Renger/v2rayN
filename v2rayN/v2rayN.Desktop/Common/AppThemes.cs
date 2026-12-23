namespace v2rayN.Desktop.Common;

public static class AppThemes
{
    private const string Accent = "#3D70E6";
    private const string AccentHover = "#4C7DEE";
    private const string AccentPressed = "#3464D3";

    public static readonly ThemeVariant Amoled = new(nameof(Amoled), ThemeVariant.Dark);

    /// <summary>
    /// Semi's control brushes are aliases of its palette brushes, so changing the palette brushes
    /// themselves recolors every control. Unknown keys are skipped.
    /// </summary>
    public static void ApplyPalette()
    {
        foreach (var variant in new[] { ThemeVariant.Dark, ThemeVariant.Light })
        {
            foreach (var name in new[] { "Primary", "Success" })
            {
                Recolor($"SemiColor{name}", variant, Accent);
                Recolor($"SemiColor{name}Pointerover", variant, AccentHover);
                Recolor($"SemiColor{name}Active", variant, AccentPressed);
                Recolor($"SemiColor{name}Light", variant, Accent);
                Recolor($"SemiColor{name}LightPointerover", variant, Accent);
                Recolor($"SemiColor{name}LightActive", variant, Accent);
            }
            Recolor("SemiColorFocusBorder", variant, Accent);
            Recolor("SemiColorLink", variant, Accent);
            Recolor("SemiColorLinkPointerover", variant, AccentHover);
            Recolor("SemiColorLinkActive", variant, AccentPressed);
        }

        Recolor("SemiColorBackground0", ThemeVariant.Dark, "#17181B");
        Recolor("SemiColorBackground1", ThemeVariant.Dark, "#1F2124");
        Recolor("SemiColorBackground2", ThemeVariant.Dark, "#1F2124");
        Recolor("SemiColorBackground3", ThemeVariant.Dark, "#2A2C31");
        Recolor("SemiColorBackground4", ThemeVariant.Dark, "#33363C");
    }

    private static void Recolor(string key, ThemeVariant variant, string color)
    {
        if (Application.Current is { } app
            && app.TryGetResource(key, variant, out var value)
            && value is SolidColorBrush brush)
        {
            brush.Color = Color.Parse(color);
        }
    }
}
