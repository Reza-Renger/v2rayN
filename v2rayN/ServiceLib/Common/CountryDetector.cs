namespace ServiceLib.Common;

/// <summary>
/// Guesses the country of a server from its name, or from the exit address found by an earlier test.
/// </summary>
public static partial class CountryDetector
{
    private const int RegionalIndicatorA = 0x1F1E6;

    // Two-letter words are only trusted for places that commonly host servers.
    private static readonly HashSet<string> _codes =
    [
        "AE", "AL", "AM", "AR", "AT", "AU", "AZ", "BA", "BE", "BG", "BR", "CA", "CH", "CL", "CN", "CY", "CZ", "DE", "DK",
        "EE", "EG", "ES", "FI", "FR", "GB", "GE", "GR", "HK", "HR", "HU", "IE", "IL", "IN", "IR", "IS", "IT", "JP", "KR",
        "KZ", "LT", "LU", "LV", "MD", "MX", "MY", "NL", "NO", "NZ", "PL", "PT", "QA", "RO", "RS", "RU", "SA", "SE", "SG",
        "SI", "SK", "TH", "TR", "TW", "UA", "US", "VN", "ZA"
    ];

    private static readonly (string Name, string Code)[] _names =
    [
        ("germany", "DE"), ("frankfurt", "DE"), ("آلمان", "DE"),
        ("netherlands", "NL"), ("amsterdam", "NL"), ("هلند", "NL"),
        ("finland", "FI"), ("helsinki", "FI"), ("فنلاند", "FI"),
        ("france", "FR"), ("paris", "FR"), ("فرانسه", "FR"),
        ("united kingdom", "GB"), ("london", "GB"), ("انگلیس", "GB"),
        ("united states", "US"), ("america", "US"), ("آمریکا", "US"), ("امریکا", "US"),
        ("turkey", "TR"), ("istanbul", "TR"), ("ترکیه", "TR"),
        ("emirates", "AE"), ("dubai", "AE"), ("امارات", "AE"),
        ("sweden", "SE"), ("سوئد", "SE"),
        ("switzerland", "CH"), ("سوئیس", "CH"),
        ("austria", "AT"), ("اتریش", "AT"),
        ("poland", "PL"), ("لهستان", "PL"),
        ("russia", "RU"), ("روسیه", "RU"),
        ("canada", "CA"), ("کانادا", "CA"),
        ("japan", "JP"), ("ژاپن", "JP"),
        ("singapore", "SG"), ("سنگاپور", "SG"),
        ("hong kong", "HK"), ("هنگ کنگ", "HK"),
        ("armenia", "AM"), ("ارمنستان", "AM"),
        ("iran", "IR"), ("ایران", "IR"),
        ("italy", "IT"), ("spain", "ES"), ("india", "IN"), ("korea", "KR"), ("australia", "AU")
    ];

    [GeneratedRegex(@"\(([A-Za-z]{2})\)")]
    private static partial Regex TestedCountryRegex();

    [GeneratedRegex("(?<![A-Za-z])[A-Z]{2}(?![A-Za-z])")]
    private static partial Regex CodeRegex();

    [GeneratedRegex(@"(?:\uD83C[\uDDE6-\uDDFF]){2}\s*")]
    private static partial Regex FlagEmojiRegex();

    /// <summary>
    /// Windows shows a flag emoji as two letters, so the name is shown without it next to the picture.
    /// </summary>
    public static string? WithoutFlag(string? remarks)
    {
        if (remarks.IsNullOrEmpty())
        {
            return remarks;
        }
        var name = FlagEmojiRegex().Replace(remarks, string.Empty).Trim();
        return name.Length > 0 ? name : remarks;
    }

    /// <returns>Upper-case ISO code, or null when nothing reliable was found</returns>
    public static string? Detect(string? remarks, string? ipInfo = null)
    {
        remarks ??= string.Empty;

        var flag = FromFlagEmoji(remarks);
        if (flag != null)
        {
            return flag;
        }

        var tested = TestedCountryRegex().Match(ipInfo ?? string.Empty);
        if (tested.Success)
        {
            return tested.Groups[1].Value.ToUpperInvariant();
        }

        foreach (var (name, code) in _names)
        {
            if (remarks.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        foreach (Match match in CodeRegex().Matches(remarks))
        {
            var code = match.Value == "UK" ? "GB" : match.Value;
            if (_codes.Contains(code))
            {
                return code;
            }
        }
        return null;
    }

    private static string? FromFlagEmoji(string text)
    {
        char? first = null;
        foreach (var rune in text.EnumerateRunes())
        {
            var offset = rune.Value - RegionalIndicatorA;
            if (offset is < 0 or > 25)
            {
                first = null;
                continue;
            }
            var letter = (char)('A' + offset);
            if (first is { } previous)
            {
                return $"{previous}{letter}";
            }
            first = letter;
        }
        return null;
    }
}
