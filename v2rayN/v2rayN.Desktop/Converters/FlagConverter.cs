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
