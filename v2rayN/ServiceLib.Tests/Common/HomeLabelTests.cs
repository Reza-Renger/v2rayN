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
    [Arguments("🇳🇱 fast server", "fast server")]
    [Arguments("🇩🇪 کانکشن 6 | آلمان", "کانکشن 6 | آلمان")]
    [Arguments("🚀 UK | premium", "🚀 UK | premium")]
    [Arguments("🇩🇪", "🇩🇪")]
    public async Task FlagEmojiIsLeftOutOfTheName(string remarks, string expected)
    {
        await CountryDetector.WithoutFlag(remarks).Should().BeEqualTo(expected);
    }

    [Test]
    [Arguments("https://example.com/sub/token", "example.com")]
    [Arguments("https://example.com/sub/token#My%20VPN", "My VPN")]
    [Arguments("https://example.com/sub?remarks=Home#other", "Home")]
    public async Task SubscriptionIsNamedAfterItsLink(string url, string expected)
    {
        await ConfigDbHandler.GetSubscriptionName(new Uri(url)).Should().BeEqualTo(expected);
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
