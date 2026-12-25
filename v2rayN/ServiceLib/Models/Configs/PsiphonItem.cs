namespace ServiceLib.Models.Configs;

/// <summary>
/// The built-in Psiphon connection, which needs no server of the user.
/// </summary>
public class PsiphonItem
{
    public bool Enabled { get; set; }

    /// <summary>The selected server is reached through Psiphon.</summary>
    public bool WithServer { get; set; }

    /// <summary>
    /// Psiphon used alone is reached through the selected server, when there is one. Many networks block
    /// the servers of Psiphon, or let them connect and then carry nothing.
    /// </summary>
    public bool ViaServer { get; set; } = true;

    /// <summary>Two-letter country of the Psiphon exit; empty for the fastest one.</summary>
    public string? Region { get; set; }
}
