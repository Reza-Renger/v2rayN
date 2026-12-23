namespace v2rayN.Desktop.Common;

public sealed record SearchResult(string Title, string? Detail, Geometry? Icon, Action Open);
