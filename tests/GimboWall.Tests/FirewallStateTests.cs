using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// A default-deny on a profile that is switched off filters nothing. The self-check must
/// see a switched-off profile as tampering, and Group Policy that keeps the firewall off
/// must not be reported as protection.
/// </summary>
public class FirewallStateTests
{
    // Stands in for HNetCfg.FwPolicy2: same member names, read through dynamic like the COM object.
    public sealed class FakePolicy
    {
        public Dictionary<int, int> DefaultOutboundAction { get; } = new() { [1] = 0, [2] = 0, [4] = 0 };
        public Dictionary<int, int> DefaultInboundAction { get; } = new() { [1] = 0, [2] = 0, [4] = 0 };
        public Dictionary<int, bool> FirewallEnabled { get; } = new() { [1] = true, [2] = true, [4] = true };
        public Dictionary<int, bool> NotificationsDisabled { get; } = new() { [1] = false, [2] = false, [4] = false };
        public int LocalPolicyModifyState { get; set; }
        public FakeRules Rules { get; } = new();
    }

    public sealed class FakeRules
    {
        public HashSet<string> Present { get; } = [];
        public FakeRule Item(string name) => Present.Contains(name) ? new FakeRule() : throw new FileNotFoundException(name);
    }

    public sealed class FakeRule
    {
        public bool Enabled { get; set; } = true;
    }

    [Fact]
    public void AnUntouchedDefaultDenyIsNotTampered()
    {
        Assert.False(RealFirewall.IsTampered(new FakePolicy(), killswitch: false));
    }

    [Fact]
    public void ASwitchedOffProfileIsTampered()
    {
        var policy = new FakePolicy();
        policy.FirewallEnabled[2] = false;

        Assert.True(RealFirewall.IsTampered(policy, killswitch: false));
    }

    [Fact]
    public void AnOutboundAllowIsTampered()
    {
        var policy = new FakePolicy();
        policy.DefaultOutboundAction[4] = 1;

        Assert.True(RealFirewall.IsTampered(policy, killswitch: false));
    }

    /// <summary>Switched to "allow inbound", every listening program was reachable while the status said protected.</summary>
    [Fact]
    public void AnInboundAllowIsTampered()
    {
        var policy = new FakePolicy();
        policy.DefaultInboundAction[4] = 1;

        Assert.True(RealFirewall.IsTampered(policy, killswitch: false));
    }

    [Fact]
    public void AMissingKillswitchRuleIsTampered()
    {
        var policy = new FakePolicy();
        policy.Rules.Present.Add("GimboWall-Killswitch-BlockAll-Out");

        Assert.True(RealFirewall.IsTampered(policy, killswitch: true));

        policy.Rules.Present.Add("GimboWall-Killswitch-BlockAll-In");
        Assert.False(RealFirewall.IsTampered(policy, killswitch: true));
    }

    [Fact]
    public void TheDefaultDenySwitchesEveryProfileOn()
    {
        var policy = new FakePolicy();
        foreach (var p in new[] { 1, 2, 4 }) { policy.FirewallEnabled[p] = false; policy.DefaultOutboundAction[p] = 1; }

        RealFirewall.ApplyProfileActions(policy, 0, 0);

        Assert.All(policy.FirewallEnabled.Values, Assert.True);
        Assert.All(policy.DefaultOutboundAction.Values, v => Assert.Equal(0, v));
        Assert.True(RealFirewall.IsFilterEffective(policy));
    }

    [Fact]
    public void AProfileThatStaysOffIsNoRealBlock()
    {
        var policy = new FakePolicy();
        policy.FirewallEnabled[1] = false;

        Assert.False(RealFirewall.IsFilterEffective(policy));
    }

    [Fact]
    public void AGroupPolicyOverrideIsNoRealBlock()
    {
        var policy = new FakePolicy { LocalPolicyModifyState = 1 };

        Assert.False(RealFirewall.IsFilterEffective(policy));
    }

    [Theory]
    [InlineData(true, @"svchost.exe")]
    [InlineData(true, @"SVCHOST.EXE")]
    [InlineData(false, @"notepad.exe")]
    public void TheSystemServiceHostIsShared(bool expected, string file)
    {
        Assert.Equal(expected, RealFirewall.IsSharedServiceHost(Path.Combine(Environment.SystemDirectory, file)));
    }

    [Fact]
    public void TheWow64ServiceHostAndTheSystemProcessAreShared()
    {
        Assert.True(RealFirewall.IsSharedServiceHost(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "svchost.exe")));
        Assert.True(RealFirewall.IsSharedServiceHost("System"));
    }

    [Fact]
    public void ACopyOfSvchostElsewhereIsNotShared()
    {
        // It gets held and blocked like any other program.
        Assert.False(RealFirewall.IsSharedServiceHost(@"C:\Users\Public\svchost.exe"));
        Assert.False(RealFirewall.IsSharedServiceHost(null));
    }
}
