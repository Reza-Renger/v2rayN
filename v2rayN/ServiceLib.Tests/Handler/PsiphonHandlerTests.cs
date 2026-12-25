using ServiceLib.Services.CoreConfig;
using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.Handler;

public class PsiphonHandlerTests
{
    [Test]
    public async Task Modes_DecideWhichServerComesFirst()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        config.ChainItem = new() { Enabled = true, EntryId = "own" };
        await ProxyChainHandler.IsEnabled(config).Should().BeTrue();
        await ProxyChainHandler.GetEntryId(config).Should().BeEqualTo("own");

        config.PsiphonItem = new() { Enabled = true };
        await PsiphonHandler.IsAlone(config).Should().BeTrue();
        await PsiphonHandler.IsViaServer(config).Should().BeTrue();
        await PsiphonHandler.LeaveAlone(config).Should().BeFalse();
        await ProxyChainHandler.IsEnabled(config).Should().BeFalse();

        config.PsiphonItem.WithServer = true;
        await PsiphonHandler.IsViaServer(config).Should().BeFalse();
        await ProxyChainHandler.IsEnabled(config).Should().BeTrue();
        await ProxyChainHandler.GetEntryId(config).Should().BeEqualTo(PsiphonHandler.ServerId);

        config.PsiphonItem.Enabled = false;
        await ProxyChainHandler.GetEntryId(config).Should().BeEqualTo("own");
    }

    [Test]
    public async Task CanCarry_NeedsOneRealServer()
    {
        await PsiphonHandler.CanCarry(null).Should().BeFalse();
        await PsiphonHandler.CanCarry(CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray)).Should().BeTrue();
        await PsiphonHandler.CanCarry(new ProfileItem { ConfigType = EConfigType.PolicyGroup, Port = 443 }).Should().BeFalse();
        // The setting is on for everyone whose saved settings do not have it yet.
        await JsonUtils.Deserialize<PsiphonItem>("""{"Enabled":true}""")!.ViaServer.Should().BeTrue();
    }

    [Test]
    [Arguments(ECoreType.Xray)]
    [Arguments(ECoreType.sing_box)]
    public async Task Build_RefusesExitsThatNeedUdp(ECoreType core)
    {
        var psiphon = PsiphonHandler.CreateServer();
        var tcp = CoreConfigTestFactory.CreateVmessNode(core);
        var udp = new ProfileItem { IndexId = "h", ConfigType = EConfigType.Hysteria2, Remarks = "H", Address = "h.example.com", Port = 443, Password = "p" };

        await (ProxyChainHandler.Build(psiphon, tcp, core).Node is not null).Should().BeTrue();
        var (node, error) = ProxyChainHandler.Build(psiphon, udp, core);
        await (node is null).Should().BeTrue();
        await (error ?? string.Empty).Should().BeEqualTo(string.Format(ResUI.GbPsiphonNeedsTcp, "H"));
    }

    [Test]
    public async Task Singbox_AloneKeepsUdpAwayFromPsiphon()
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.sing_box);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = PsiphonHandler.CreateServer();

        var result = new CoreConfigSingboxService(CoreConfigTestFactory.CreateContext(config, node, ECoreType.sing_box)).GenerateClientConfigContent();

        await result.Success.Should().BeTrue();
        var core = JsonUtils.Deserialize<SingboxConfig>(result.Data!.ToString())!;
        var proxy = core.outbounds.First(o => o.tag == Global.ProxyTag);
        await proxy.server_port!.Value.Should().BeEqualTo(PsiphonHandler.Port);
        await proxy.network!.Should().BeEqualTo("tcp");
        await core.route.rules.Any(r => r.action == "reject" && r.network?.Contains("udp") == true).Should().BeTrue();
    }

    [Test]
    public async Task UseTcpDns_ReplacesUdpServers()
    {
        var item = new SimpleDNSItem { RemoteDNS = "8.8.8.8,udp://1.1.1.1,https://dns.google/dns-query" };

        await PsiphonHandler.UseTcpDns(item).RemoteDNS!.Should().BeEqualTo("tcp://8.8.8.8,tcp://1.1.1.1,https://dns.google/dns-query");
        await item.RemoteDNS!.Should().BeEqualTo("8.8.8.8,udp://1.1.1.1,https://dns.google/dns-query");
    }

    [Test]
    public async Task ParseNotice_ReadsOnlyNotices()
    {
        var notice = PsiphonService.ParseNotice("""{"noticeType":"Tunnels","data":{"count":1}}""")!.Value;

        await notice.Type.Should().BeEqualTo("Tunnels");
        await notice.Data!["count"]!.GetValue<int>().Should().BeEqualTo(1);
        await (PsiphonService.ParseNotice("panic: something") is null).Should().BeTrue();
        await (PsiphonService.ParseNotice("[1]") is null).Should().BeTrue();
    }

    [Test]
    public async Task CreateConfig_IsCompleteJson()
    {
        var config = JsonNode.Parse(PsiphonService.CreateConfig("DE", 1234, "data"))!;

        await config["EgressRegion"]!.GetValue<string>().Should().BeEqualTo("DE");
        await config["LocalSocksProxyPort"]!.GetValue<int>().Should().BeEqualTo(1234);
        await config["RemoteServerListSignaturePublicKey"]!.GetValue<string>().EndsWith("AQM=").Should().BeTrue();
        await (config["UpstreamProxyURL"] is null).Should().BeTrue();

        // A country that is reached through another Psiphon server
        var relay = JsonNode.Parse(PsiphonService.CreateConfig("DE", 1234, "data", 4321))!;
        await relay["UpstreamProxyURL"]!.GetValue<string>().Should().BeEqualTo("socks5://127.0.0.1:4321");
    }
}
