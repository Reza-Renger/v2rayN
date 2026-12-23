namespace ServiceLib.Common;

/// <summary>
/// Short description of a DNS setting, such as "DoH (Cloudflare)".
/// </summary>
public static class DnsLabel
{
    private static readonly (string Part, string Provider)[] _providers =
    [
        ("cloudflare", "Cloudflare"), ("1.1.1.1", "Cloudflare"), ("1.0.0.1", "Cloudflare"),
        ("google", "Google"), ("8.8.8.8", "Google"), ("8.8.4.4", "Google"),
        ("quad9", "Quad9"), ("9.9.9.9", "Quad9"),
        ("adguard", "AdGuard"), ("opendns", "OpenDNS"), ("dns.sb", "DNS.SB"), ("yandex", "Yandex")
    ];

    public static string Describe(string? setting)
    {
        var servers = (setting ?? string.Empty).Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (servers.Length == 0)
        {
            return "-";
        }

        var server = servers[0];
        var separator = server.IndexOf("://", StringComparison.Ordinal);
        var scheme = separator < 0 ? "udp" : server[..separator].ToLowerInvariant();
        var host = (separator < 0 ? server : server[(separator + 3)..]).Split('/')[0];
        var type = scheme switch
        {
            _ when scheme.StartsWith("https") || scheme.StartsWith("h2c") || scheme == "h3" => "DoH",
            _ when scheme.StartsWith("tls") => "DoT",
            _ when scheme.StartsWith("quic") => "DoQ",
            _ when scheme.StartsWith("tcp") => "TCP",
            _ => "UDP"
        };

        var provider = _providers.FirstOrDefault(t => host.Contains(t.Part, StringComparison.OrdinalIgnoreCase)).Provider ?? host;
        var more = servers.Length > 1 ? $" +{servers.Length - 1}" : string.Empty;
        return $"{type} ({provider}){more}";
    }
}
