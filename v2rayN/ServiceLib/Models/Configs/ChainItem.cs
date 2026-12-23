namespace ServiceLib.Models.Configs;

/// <summary>
/// Two-stage connection: the active server is reached through the entry server.
/// </summary>
public class ChainItem
{
    public bool Enabled { get; set; }
    public string? EntryId { get; set; }
}
