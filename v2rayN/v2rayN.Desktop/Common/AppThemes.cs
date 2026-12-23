namespace v2rayN.Desktop.Common;

public static class AppThemes
{
    private static readonly Dictionary<ThemeVariant, (string Accent, string Hover, string Pressed)> Accents = new()
    {
        [ThemeVariant.Light] = ("#0067C0", "#005BA8", "#004F93"),
        [ThemeVariant.Dark] = ("#60CDFF", "#7AD6FF", "#4FBCEC"),
    };

    public static readonly ThemeVariant Amoled = new(nameof(Amoled), ThemeVariant.Dark);

    /// <summary>
    /// Semi's control brushes are aliases of its palette brushes, so changing the palette brushes
    /// themselves recolors every control. Unknown keys are skipped.
    /// </summary>
    public static void ApplyPalette()
    {
        foreach (var (variant, (accent, hover, pressed)) in Accents)
        {
            foreach (var name in new[] { "Primary", "Success" })
            {
                Recolor($"SemiColor{name}", variant, accent);
                Recolor($"SemiColor{name}Pointerover", variant, hover);
                Recolor($"SemiColor{name}Active", variant, pressed);
                Recolor($"SemiColor{name}Light", variant, accent);
                Recolor($"SemiColor{name}LightPointerover", variant, accent);
                Recolor($"SemiColor{name}LightActive", variant, accent);
            }
            Recolor("SemiColorFocusBorder", variant, accent);
            Recolor("SemiColorLink", variant, accent);
            Recolor("SemiColorLinkPointerover", variant, hover);
            Recolor("SemiColorLinkActive", variant, pressed);
        }

        Recolor("SemiColorBackground0", ThemeVariant.Dark, "#202020");
        Recolor("SemiColorBackground1", ThemeVariant.Dark, "#2B2B2B");
        Recolor("SemiColorBackground2", ThemeVariant.Dark, "#2B2B2B");
        Recolor("SemiColorBackground3", ThemeVariant.Dark, "#353535");
        Recolor("SemiColorBackground4", ThemeVariant.Dark, "#3C3C3C");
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
