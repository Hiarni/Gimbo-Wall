using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>A machine left in default-deny by an unclean shutdown must not be restored to it.</summary>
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
        // 0 = Block (NET_FW_ACTION_BLOCK), the state GimboWall applies itself: restoring it would leave the host offline.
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
