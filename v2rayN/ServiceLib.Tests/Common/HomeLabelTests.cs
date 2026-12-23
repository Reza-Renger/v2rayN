namespace ServiceLib.Tests.Common;

public class HomeLabelTests
{
    [Test]
    [Arguments("DE-Frankfurt-01", null, "DE")]
    [Arguments("🇳🇱 fast server", null, "NL")]
    [Arguments("🚀 UK | premium", null, "GB")]
    [Arguments("سرور فنلاند ۲", null, "FI")]
    [Arguments("my server", "(tr) 1.2.3.4", "TR")]
    [Arguments("VLESS WS TLS", null, null)]
    [Arguments(null, null, null)]
    public async Task CountryComesFromTheNameOrTheTestedAddress(string? remarks, string? ipInfo, string? expected)
    {
        await CountryDetector.Detect(remarks, ipInfo).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments("https://cloudflare-dns.com/dns-query", "DoH (Cloudflare)")]
    [Arguments("https://1.1.1.1/dns-query,https://8.8.8.8/dns-query", "DoH (Cloudflare) +1")]
    [Arguments("tls://dns.google", "DoT (Google)")]
    [Arguments("8.8.8.8", "UDP (Google)")]
    [Arguments("https://dns.example.org/dns-query", "DoH (dns.example.org)")]
    [Arguments("", "-")]
    public async Task DnsSettingIsDescribedByTypeAndProvider(string setting, string expected)
    {
        await DnsLabel.Describe(setting).Should().BeEqualTo(expected);
    }
}
