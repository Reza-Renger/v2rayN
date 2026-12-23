namespace ServiceLib.Tests.Services;

public class CdnScanServiceTests
{
    [Test]
    public async Task SmallRangesAreListedCompletely()
    {
        var ips = CdnScanService.GenerateCandidates("10.0.0.7/30, 192.168.1.1", 100, new Random(1));

        await string.Join(",", ips.Order(StringComparer.Ordinal)).Should()
            .BeEqualTo("10.0.0.4,10.0.0.5,10.0.0.6,10.0.0.7,192.168.1.1");
    }

    [Test]
    public async Task LargeRangesAreSampledWithoutDuplicates()
    {
        var ips = CdnScanService.GenerateCandidates("104.16.0.0/13", 200, new Random(1));

        await ips.Count.Should().BeEqualTo(200);
        await ips.Distinct().Count().Should().BeEqualTo(200);
        await ips.All(ip => ip.StartsWith("104.") && int.Parse(ip.Split('.')[1]) is >= 16 and <= 23).Should().BeTrue();
    }

    [Test]
    public async Task HighAddressesDoNotOverflow()
    {
        var ips = CdnScanService.GenerateCandidates("255.255.255.255", 1, new Random(1));

        await ips.Single().Should().BeEqualTo("255.255.255.255");
    }

    [Test]
    [Arguments("")]
    [Arguments("not-an-ip")]
    [Arguments("10.0.0.0/33")]
    [Arguments("0.0.0.0/0")]
    [Arguments("2606:4700::/32")]
    public async Task InvalidRangesAreIgnored(string ranges)
    {
        await CdnScanService.GenerateCandidates(ranges, 10, new Random(1)).Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ColoIsReadOnlyFromSuccessfulResponses()
    {
        await CdnScanService.ParseColo("HTTP/1.1 200 OK\r\n\r\nfl=1\r\ncolo=FRA\r\nhttp=1\r\n").Should().BeEqualTo("FRA");
        await CdnScanService.ParseColo("HTTP/1.1 403 Forbidden\r\n\r\ncolo=FRA\r\n").Should().BeNull();
        await CdnScanService.ParseColo("HTTP/1.1 200 OK\r\n\r\nhello").Should().BeNull();
        await CdnScanService.ParseColo(null).Should().BeNull();
    }

    [Test]
    [Arguments("example.com", true)]
    [Arguments("example.com\r\nX-Injected: 1", false)]
    [Arguments("1.1.1.1", false)]
    [Arguments("", false)]
    public async Task HostMustBeADomainName(string host, bool expected)
    {
        await CdnScanService.IsValidHost(host).Should().BeEqualTo(expected);
    }
}
