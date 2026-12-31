namespace ServiceLib.Tests.Manager;

public class TunConflictTests
{
    [Test]
    [Arguments("NetCombiner", "sing-tun Tunnel", true, true)]
    [Arguments("singbox_tun", "sing-tun Tunnel", true, false)]
    [Arguments("xray_tun", "Xray Tunnel", true, false)]
    [Arguments("Tailscale", "Tailscale Tunnel", false, false)]
    [Arguments("Ethernet", "Realtek PCIe GbE Family Controller", true, false)]
    [Arguments("Other", "sing-tun Tunnel", false, false)]
    public async Task OnlyAnotherSingBoxTunIsAConflict(string name, string description, bool hasGateway, bool expected)
    {
        await CoreManager.IsConflictingTun(name, description, hasGateway).Should().BeEqualTo(expected);
    }
}
