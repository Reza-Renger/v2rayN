using System.Globalization;

namespace ServiceLib.Handler;

/// <summary>
/// Psiphon runs as its own program with a local SOCKS port. The cores see that port as an ordinary server,
/// either the only one or the first stage in front of the user's server.
/// </summary>
public static class PsiphonHandler
{
    public const string ServerId = "gorbeng-psiphon";

    // Psiphon carries TCP only.
    private static readonly HashSet<EConfigType> _udpProtocols =
        [EConfigType.Hysteria2, EConfigType.TUIC, EConfigType.WireGuard, EConfigType.MASQUE];

    private static readonly string[] _regions =
        ["AT", "BE", "BR", "CA", "CH", "CZ", "DE", "DK", "ES", "FI", "FR", "GB", "IE", "IN", "IT", "JP", "NL", "NO", "PL", "RO", "SE", "SG", "US"];

    private static readonly Lock _portLock = new();
    private static int _port;

    /// <summary>The local SOCKS port of Psiphon, chosen once per run of the app.</summary>
    public static int Port
    {
        get
        {
            lock (_portLock)
            {
                if (_port == 0)
                {
                    _port = FindFreePort();
                }
                return _port;
            }
        }
    }

    public static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Another program took the port; the next attempt uses a new one.</summary>
    public static void ResetPort()
    {
        lock (_portLock)
        {
            _port = 0;
        }
    }

    public static bool IsEnabled(Config? config)
    {
        return config?.PsiphonItem?.Enabled == true;
    }

    public static bool IsAlone(Config? config)
    {
        return config?.PsiphonItem is { Enabled: true, WithServer: false };
    }

    public static bool IsChained(Config? config)
    {
        return config?.PsiphonItem is { Enabled: true, WithServer: true };
    }

    /// <summary>Psiphon used alone goes through the selected server, if that one is suitable.</summary>
    public static bool IsViaServer(Config? config)
    {
        return config?.PsiphonItem is { Enabled: true, WithServer: false, ViaServer: true };
    }

    /// <summary>A single server that can carry the connections of Psiphon.</summary>
    public static bool CanCarry(ProfileItem? server)
    {
        return server is { Port: > 1 } && !server.ConfigType.IsComplexType();
    }

    /// <returns>The server through which Psiphon has to be reached, or null for a direct connection</returns>
    public static async Task<ProfileItem?> GetCarrierAsync(Config? config)
    {
        if (!IsViaServer(config) || config!.IndexId.IsNullOrEmpty())
        {
            return null;
        }
        var server = await ConfigDbQuery.GetProfileItem(config.IndexId);
        return CanCarry(server) ? server : null;
    }

    /// <summary>
    /// Choosing one of the own servers ends the connection that uses only Psiphon, unless Psiphon goes
    /// through the chosen server.
    /// </summary>
    /// <returns>True when something changed; the caller saves the configuration</returns>
    public static bool LeaveAlone(Config? config)
    {
        if (!IsAlone(config) || IsViaServer(config))
        {
            return false;
        }
        config!.PsiphonItem!.Enabled = false;
        return true;
    }

    public static ProfileItem CreateServer()
    {
        return new ProfileItem
        {
            IndexId = ServerId,
            ConfigType = EConfigType.SOCKS,
            CoreType = ECoreType.sing_box,
            Remarks = "Psiphon",
            Address = Global.Loopback,
            Port = Port,
            Network = nameof(ETransport.raw),
            StreamSecurity = string.Empty,
            Subid = string.Empty,
        };
    }

    /// <summary>
    /// Servers that are reached over UDP cannot be placed behind Psiphon.
    /// </summary>
    public static bool NeedsUdp(ProfileItem server)
    {
        return _udpProtocols.Contains(server.ConfigType)
            || server.GetNetwork() is nameof(ETransport.kcp) or nameof(ETransport.quic)
            || (server.GetNetwork() == nameof(ETransport.xhttp) && server.GetAlpn() is { Count: 1 } alpn && alpn[0] == "h3");
    }

    /// <summary>
    /// The same DNS servers over TCP, because questions over UDP would never be answered.
    /// </summary>
    public static SimpleDNSItem UseTcpDns(SimpleDNSItem item)
    {
        if (item.RemoteDNS.IsNullOrEmpty() || JsonUtils.DeepCopy(item) is not { } copy)
        {
            return item;
        }
        var servers = Utils.String2List(item.RemoteDNS) ?? [];
        copy.RemoteDNS = string.Join(",", servers.Select(ToTcp).Distinct());
        return copy;
    }

    private static string ToTcp(string address)
    {
        address = address.Trim();
        if (address.StartsWith("udp://", StringComparison.OrdinalIgnoreCase))
        {
            return $"tcp://{address[6..]}";
        }
        if (address.StartsWith("quic://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("h3://", StringComparison.OrdinalIgnoreCase))
        {
            return Global.DomainRemoteDNSAddress.First();
        }
        if (IPAddress.TryParse(address, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return $"tcp://[{address}]";
        }
        return address.Contains("://") || address is "local" or "localhost"
            ? address
            : $"tcp://{address}";
    }

    public static List<PsiphonRegion> GetRegions()
    {
        return
        [
            new PsiphonRegion(string.Empty, ResUI.GbPsiphonAuto),
            .. _regions.Select(code => new PsiphonRegion(code, GetRegionName(code))).OrderBy(t => t.Name, StringComparer.CurrentCulture)
        ];
    }

    public static string GetRegionName(string code)
    {
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            if (culture.Name == Global.SouthAzerbaijani)
            {
                // There are no country names in South Azerbaijani.
                CultureInfo.CurrentUICulture = new("fa");
            }
            return new RegionInfo(code).DisplayName;
        }
        catch (ArgumentException)
        {
            return code;
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }
}
