using System.Collections.Concurrent;
using Avalonia.Data.Converters;

namespace v2rayN.Desktop.Converters;

/// <summary>
/// Windows has no flag emoji, so small flag images are bundled with the app.
/// </summary>
public static class FlagConverter
{
    private static readonly ConcurrentDictionary<string, Bitmap?> _cache = new();

    public static readonly FuncValueConverter<string?, Bitmap?> ToImage = new(Load);

    /// <summary>
    /// Takes the name of a server and its tested IP information.
    /// </summary>
    public static readonly FuncMultiValueConverter<string?, Bitmap?> ForServer =
        new((IReadOnlyList<string?> values) => Load(CountryDetector.Detect(values.ElementAtOrDefault(0), values.ElementAtOrDefault(1))));

    public static readonly FuncValueConverter<string?, string?> NameWithoutFlag = new(CountryDetector.WithoutFlag);

    private static Bitmap? Load(string? code)
    {
        return code is { Length: 2 } ? _cache.GetOrAdd(code.ToLowerInvariant(), Open) : null;
    }

    private static Bitmap? Open(string code)
    {
        try
        {
            var uri = new Uri($"{Global.AvaAssets}Flags/{code}.png");
            if (!AssetLoader.Exists(uri))
            {
                return null;
            }
            using var stream = AssetLoader.Open(uri);
            return new Bitmap(stream);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("FlagConverter", ex);
            return null;
        }
    }
}
