using ServiceLib.Services.CoreConfig;
using ServiceLib.Tests.CoreConfig;

namespace ServiceLib.Tests.Handler;

public class ProxyChainHandlerTests
{
    [Test]
    public async Task Build_RefusesIncompleteChains()
    {
        var server = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "a", "A");
        var custom = new ProfileItem { IndexId = "c", ConfigType = EConfigType.Custom, Remarks = "C" };

        await (ProxyChainHandler.Build(null, server, ECoreType.Xray).Node is null).Should().BeTrue();
        await (ProxyChainHandler.Build(server, server, ECoreType.Xray).Node is null).Should().BeTrue();
        await (ProxyChainHandler.Build(custom, server, ECoreType.Xray).Node is null).Should().BeTrue();
        await (ProxyChainHandler.Build(server, custom, ECoreType.Xray).Node is null).Should().BeTrue();
    }

    [Test]
    public async Task Build_KeepsTheOrderOfTheStages()
    {
        var entry = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "a", "A");
        var exit = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "b", "B");

        var node = ProxyChainHandler.Build(entry, exit, ECoreType.Xray).Node!;

        await node.GetProtocolExtra().ChildItems!.Should().BeEqualTo("a,b");
        await ProxyChainHandler.IsComplete(node).Should().BeTrue();
        node.SetProtocolExtra(node.GetProtocolExtra() with { ChildItems = "b" });
        await ProxyChainHandler.IsComplete(node).Should().BeFalse();
    }

    [Test]
    public async Task Build_UsesTheCoreThatSupportsBothServers()
    {
        var entry = CoreConfigTestFactory.CreateSocksNode(ECoreType.sing_box, "a", "A");
        entry.ConfigType = EConfigType.Anytls;
        var exit = CoreConfigTestFactory.CreateSocksNode(ECoreType.Xray, "b", "B");

        var node = ProxyChainHandler.Build(entry, exit, ECoreType.Xray).Node!;

        await (node.CoreType == ECoreType.sing_box).Should().BeTrue();
    }

    [Test]
    public async Task Singbox_ExitDialsThroughEntry()
    {
        var context = CreateChainContext(ECoreType.sing_box);

        var result = new CoreConfigSingboxService(context).GenerateClientConfigContent();

        await result.Success.Should().BeTrue();
        var outbounds = JsonUtils.Deserialize<SingboxConfig>(result.Data!.ToString())!.outbounds;
        var exit = outbounds.First(o => o.tag == Global.ProxyTag);
        var entry = outbounds.First(o => o.tag == exit.detour);
        await exit.server!.Should().BeEqualTo("exit.example.com");
        await entry.server!.Should().BeEqualTo("entry.example.com");
        await entry.detour.IsNullOrEmpty().Should().BeTrue();
    }

    [Test]
    public async Task Xray_ExitDialsThroughEntry()
    {
        var context = CreateChainContext(ECoreType.Xray);

        var result = new CoreConfigV2rayService(context).GenerateClientConfigContent();

        await result.Success.Should().BeTrue();
        var outbounds = JsonUtils.Deserialize<V2rayConfig>(result.Data!.ToString())!.outbounds;
        var exit = outbounds.First(o => o.tag == Global.ProxyTag);
        var entry = outbounds.First(o => o.tag == exit.streamSettings!.sockopt!.dialerProxy);
        await JsonUtils.Serialize(exit.settings).Contains("exit.example.com").Should().BeTrue();
        await JsonUtils.Serialize(entry.settings).Contains("entry.example.com").Should().BeTrue();
        await (entry.streamSettings?.sockopt?.dialerProxy).IsNullOrEmpty().Should().BeTrue();
    }

    private static CoreConfigContext CreateChainContext(ECoreType core)
    {
        var config = CoreConfigTestFactory.CreateConfig(core);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var entry = CoreConfigTestFactory.CreateSocksNode(core, "a", "A");
        entry.Address = "entry.example.com";
        var exit = CoreConfigTestFactory.CreateSocksNode(core, "b", "B");
        exit.Address = "exit.example.com";
        var chain = ProxyChainHandler.Build(entry, exit, core).Node!;

        var context = CoreConfigTestFactory.CreateContext(config, chain, core);
        context.AllProxiesMap[entry.IndexId] = entry;
        context.AllProxiesMap[exit.IndexId] = exit;
        return context;
    }
}
