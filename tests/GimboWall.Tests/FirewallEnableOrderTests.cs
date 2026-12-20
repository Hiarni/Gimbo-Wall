using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// The default-deny policy starts only after every allow rule is in place; otherwise every start of the
/// protection briefly cuts the internet for programs whose allow rule is not back yet.
/// </summary>
public class FirewallEnableOrderTests
{
    [Fact]
    public void ThePreparationAndTheRulesRunBeforeThePolicySwitch()
    {
        var steps = new List<string>();

        RealFirewall.EnableDefaultDeny(
            () => { steps.Add("prepare"); return true; },
            () => steps.Add("rules"),
            () => { steps.Add("policy"); return true; });

        Assert.Equal(new[] { "prepare", "rules", "policy" }, steps);
    }

    [Fact]
    public void AFailedPreparationNeverSwitchesThePolicy()
    {
        var steps = new List<string>();

        var enabled = RealFirewall.EnableDefaultDeny(
            () => false,
            () => steps.Add("rules"),
            () => { steps.Add("policy"); return true; });

        // The policy stays as it was, so the host cannot end up in default-deny without its allow rules.
        Assert.False(enabled);
        Assert.Empty(steps);
    }

    [Fact]
    public void AFailedPolicySwitchIsReported()
    {
        var enabled = RealFirewall.EnableDefaultDeny(
            () => true,
            () => { },
            () => false);

        Assert.False(enabled);
    }

    [Fact]
    public void ASuccessfulSwitchIsReported()
    {
        var enabled = RealFirewall.EnableDefaultDeny(
            () => true,
            () => { },
            () => true);

        Assert.True(enabled);
    }
}
