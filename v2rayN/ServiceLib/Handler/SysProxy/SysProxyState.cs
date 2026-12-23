namespace ServiceLib.Handler.SysProxy;

/// <summary>
/// The proxy settings of the current Windows user.
/// </summary>
public class SysProxyState
{
    /// <summary>Null when the fixed proxy is switched off.</summary>
    public string? Server { get; set; }
    public string? Exceptions { get; set; }
    public string? PacUrl { get; set; }

    public bool IsSet => Server.IsNotEmpty() || PacUrl.IsNotEmpty();

    public bool Uses(string? address)
    {
        return address.IsNotEmpty() && (Server == address || PacUrl == address);
    }

    /// <summary>
    /// A proxy on this computer belongs to a program that may be gone, so it is not worth restoring.
    /// </summary>
    public SysProxyState? WorthRestoring()
    {
        return IsSet && !IsLocal(Server) && !IsLocal(PacUrl) ? this : null;
    }

    private static bool IsLocal(string? address)
    {
        return address.IsNotEmpty()
            && (address.Contains("127.0.0.1") || address.Contains("[::1]") || address.Contains("localhost", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Kept on disk while this app owns the system proxy, so that the next process can undo it after a crash.
/// </summary>
public class SysProxyMarker
{
    public int OwnerPid { get; set; }
    public string? Applied { get; set; }
    public SysProxyState? Previous { get; set; }
}
