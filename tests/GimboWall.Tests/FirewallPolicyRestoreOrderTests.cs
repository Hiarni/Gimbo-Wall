using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// The restore order keeps the host connected: the all-profile reset runs before the per-profile writes,
/// and the effective policy is read back before the rules are removed.
/// </summary>
public class FirewallPolicyRestoreOrderTests
{
    [Fact]
    public void TheResetThatCoversEveryProfileRunsBeforeTheApiWrites()
    {
        var steps = new List<string>();

        RealFirewall.RestoreProfilePolicy(
            () => { steps.Add("reset"); return true; },
            () => steps.Add("api"),
            () => true);

        Assert.Equal(new[] { "reset", "api" }, steps);
    }

    [Fact]
    public void AConfirmedPolicyNeedsASingleReset()
    {
        var resets = 0;

        var restored = RealFirewall.RestoreProfilePolicy(
            () => { resets++; return true; },
            () => { },
            () => true);

        Assert.True(restored);
        Assert.Equal(1, resets);
    }

    [Fact]
    public void AProfileThatStillBlocksOutboundIsResetAgain()
    {
        var steps = new List<string>();
        var readBacks = 0;

        var restored = RealFirewall.RestoreProfilePolicy(
            () => { steps.Add("reset"); return true; },
            () => steps.Add("api"),
            () => ++readBacks > 1);

        Assert.True(restored);
        Assert.Equal(new[] { "reset", "api", "reset", "api" }, steps);
        Assert.Equal(2, readBacks);
    }

    [Fact]
    public void AnOutboundPolicyThatCannotBeRestoredIsReported()
    {
        var restored = RealFirewall.RestoreProfilePolicy(
            () => true,
            () => { },
            () => false);

        // On a failed restore the caller keeps the application rules, so the host keeps outbound connectivity.
        Assert.False(restored);
    }

    [Fact]
    public void TheApiWritesAreAppliedEvenWhenTheResetFails()
    {
        // The firewall API is the fallback for the outbound action without netsh, so it runs regardless of the reset.
        var apiApplied = false;

        RealFirewall.RestoreProfilePolicy(
            () => false,
            () => apiApplied = true,
            () => true);

        Assert.True(apiApplied);
    }
}
