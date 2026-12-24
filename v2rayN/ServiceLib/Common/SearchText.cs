namespace ServiceLib.Common;

/// <summary>
/// Matches what people type against names: every word has to appear, in any order, and the Arabic
/// and Persian forms of the same letter are equal.
/// </summary>
public static class SearchText
{
    public static bool Matches(string? query, params string?[] fields)
    {
        var text = Normalize(string.Join(' ', fields));
        return Normalize(query)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty)
            .Replace('\u064A', '\u06CC') // Yeh
            .Replace('\u0643', '\u06A9') // Kaf
            .Replace('\u200C', ' ');     // Half space
    }
}
