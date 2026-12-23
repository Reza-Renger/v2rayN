namespace ServiceLib.Tests.Handler;

public class SysProxyStateTests
{
    [Test]
    public async Task Uses_MatchesProxyAndPacOnly()
    {
        await new SysProxyState { Server = "127.0.0.1:10808" }.Uses("127.0.0.1:10808").Should().BeTrue();
        await new SysProxyState { PacUrl = "http://127.0.0.1:10811/pac?t=1" }.Uses("http://127.0.0.1:10811/pac?t=1").Should().BeTrue();
        await new SysProxyState { Server = "proxy.office:8080" }.Uses("127.0.0.1:10808").Should().BeFalse();
        await new SysProxyState().Uses(null).Should().BeFalse();
    }

    [Test]
    public async Task WorthRestoring_KeepsOnlyProxiesOfOtherComputers()
    {
        var office = new SysProxyState { Server = "proxy.office:8080", Exceptions = "<local>" };

        await (office.WorthRestoring() == office).Should().BeTrue();
        await (new SysProxyState { Server = "127.0.0.1:7890" }.WorthRestoring() is null).Should().BeTrue();
        await (new SysProxyState { PacUrl = "http://localhost:1080/pac" }.WorthRestoring() is null).Should().BeTrue();
        await (new SysProxyState().WorthRestoring() is null).Should().BeTrue();
    }

    [Test]
    public async Task Marker_SurvivesSerialization()
    {
        var marker = new SysProxyMarker
        {
            OwnerPid = 42,
            Applied = "127.0.0.1:10808",
            Previous = new SysProxyState { Server = "proxy.office:8080" },
        };

        var copy = JsonUtils.Deserialize<SysProxyMarker>(JsonUtils.Serialize(marker))!;

        await copy.OwnerPid.Should().BeEqualTo(42);
        await copy.Applied.Should().BeEqualTo("127.0.0.1:10808");
        await copy.Previous!.Server.Should().BeEqualTo("proxy.office:8080");
    }
}
