using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// The firewall policy has to come back to a usable state when GimboWall stops.
/// These tests pin the decision that is easy to get wrong: a machine that was left
/// in the default-deny state by an unclean shutdown must not be restored to it.
/// </summary>
public class FirewallPolicyRestoreTests
{
    [Fact]
    public void TheOutboundActionIsAlwaysRestoredToAllow()
    {
        var (outbound, _) = RealFirewall.ResolveRestoredActions(capturedOutbound: 0, capturedInbound: 0);
        Assert.Equal(1, outbound);
    }

    [Fact]
    public void ABlockedOutboundStateIsNeverRestored()
    {
        // 0 = Block (NET_FW_ACTION_BLOCK). This is the state GimboWall applies itself, so restoring it would
        // leave the host without connectivity.
        var (outbound, _) = RealFirewall.ResolveRestoredActions(capturedOutbound: 0, capturedInbound: 0);
        Assert.NotEqual(0, outbound);
    }

    [Fact]
    public void TheCapturedInboundActionIsRestored()
    {
        var (_, inbound) = RealFirewall.ResolveRestoredActions(capturedOutbound: 1, capturedInbound: 1);
        Assert.Equal(1, inbound);
    }

    [Fact]
    public void WithoutACapturedInboundActionTheWindowsDefaultIsUsed()
    {
        var (_, inbound) = RealFirewall.ResolveRestoredActions(capturedOutbound: null, capturedInbound: null);
        Assert.Equal(0, inbound); // Block, the Windows default
    }
}
