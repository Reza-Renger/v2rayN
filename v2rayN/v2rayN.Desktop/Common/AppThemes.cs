namespace v2rayN.Desktop.Common;

public static class AppThemes
{
    private const string Accent = "#10B981";
    private const string AccentHover = "#34D399";
    private const string AccentPressed = "#059669";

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

        Recolor("SemiColorBackground0", ThemeVariant.Dark, "#111318");
        Recolor("SemiColorBackground1", ThemeVariant.Dark, "#15171D");
        Recolor("SemiColorBackground2", ThemeVariant.Dark, "#191C23");
        Recolor("SemiColorBackground3", ThemeVariant.Dark, "#1D2028");
        Recolor("SemiColorBackground4", ThemeVariant.Dark, "#23262F");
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
