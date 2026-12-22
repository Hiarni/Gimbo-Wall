using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// Turning the protection off removes GimboWall's rules but keeps the core service rules that keep local traffic
/// (DNS, DHCP, NTP and 127.0.0.1) working; the recovery script keeps them for the same reason.
/// </summary>
public class FirewallRuleCleanupTests
{
    [Theory]
    [InlineData("GimboWall-Allow-Core-Loopback4-In")]
    [InlineData("GimboWall-Allow-Core-Loopback4-Out")]
    [InlineData("GimboWall-Allow-Core-Loopback6-In")]
    [InlineData("GimboWall-Allow-Core-DNS-UDP")]
    [InlineData("GimboWall-Allow-Core-NTP-Out")]
    public void TheCoreServiceRulesArePreserved(string name)
    {
        Assert.False(RealFirewall.IsRemovableOwnedRule(name));
    }

    [Theory]
    [InlineData("GimboWall-Allow-chrome~a1b2c3d4")]
    [InlineData("GimboWall-Block-git~00112233")]
    [InlineData("GimboWall-Block-Pkg-Microsoft.WindowsStore_8wekyb3d8bbwe")]
    [InlineData("GimboWall-Killswitch-BlockAll-Out")]
    public void TheApplicationRulesAreRemoved(string name)
    {
        Assert.True(RealFirewall.IsRemovableOwnedRule(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Windows-Some-Other-Rule")]
    [InlineData("GimboWallish-Rule")]
    public void RulesThatDoNotBelongToGimboWallAreLeftAlone(string? name)
    {
        Assert.False(RealFirewall.IsRemovableOwnedRule(name));
    }

    [Theory]
    [InlineData("GimboWall-Allow-msedgewebview2~a1b2c3d4", true)]
    [InlineData("GimboWall-Allow-msedgewebview2~a1b2c3d4-in", true)]
    [InlineData("GimboWall-Block-msedgewebview2~a1b2c3d4", false)]
    [InlineData("GimboWall-Allow-WhatsApp.Root~a1b2c3d4", false)]
    [InlineData("GimboWall-Allow-Core-DNS-UDP", false)]
    [InlineData(null, false)]
    public void OnlyTheWebView2AllowRulesAreDroppedOnStart(string? name, bool expected)
    {
        Assert.Equal(expected, RealFirewall.IsWebView2AllowRule(name));
    }

    [Fact]
    public void WindowsServiceWebRulesAreCoreRulesAndBitsOnlyComesWithTheUpdateSwitch()
    {
        var all = RealFirewall.AlwaysWebServices.Concat(RealFirewall.AccountServices).ToList();
        Assert.Equal(all.Count, all.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Kept when protection goes off, like DNS: they are allows bound to one service each.
        Assert.All(all, s => Assert.False(RealFirewall.IsRemovableOwnedRule(RealFirewall.WebServiceRuleName(s))));
        Assert.False(RealFirewall.IsRemovableOwnedRule(RealFirewall.WindowsUpdateRuleName));
        // BITS carries any program's downloads, so it must never be in the always-on list.
        Assert.DoesNotContain("BITS", RealFirewall.AlwaysWebServices, StringComparer.OrdinalIgnoreCase);

        var bound = RealFirewall.ServicePortRuleNetshArgs(RealFirewall.WebServiceRuleName("CryptSvc"), "80,443", isUdp: false, "CryptSvc");
        Assert.Contains(" service=CryptSvc ", bound);
        Assert.Contains(" protocol=TCP remoteport=80,443 ", bound);
        // The Windows Update rule is for svchost as a whole: Windows Update connects with the user's token.
        var update = RealFirewall.ServicePortRuleNetshArgs(RealFirewall.WindowsUpdateRuleName, "80,443", isUdp: false, null);
        Assert.DoesNotContain("service=", update);
        Assert.Contains(" protocol=TCP remoteport=80,443 ", update);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void TheSwitchesDecideWhichWindowsServiceRulesExist(bool windowsUpdate, bool account)
    {
        var plan = RealFirewall.WindowsServiceRulePlan(windowsUpdate, account).ToList();
        var on = plan.ToDictionary(p => p.Name, p => p.On);
        Assert.Equal(windowsUpdate, on[RealFirewall.WindowsUpdateRuleName]);
        Assert.Equal(account, on[RealFirewall.WebServiceRuleName("wlidsvc")]);
        Assert.True(on[RealFirewall.WebServiceRuleName("CryptSvc")]);
        // The service-bound update rules of 2.1.3 never matched (Windows Update connects as the user) and always go.
        Assert.False(on[RealFirewall.WebServiceRuleName("BITS")]);
        Assert.False(on[RealFirewall.WebServiceRuleName("wuauserv")]);
        Assert.Null(plan.Single(p => p.Name == RealFirewall.WindowsUpdateRuleName).Service);
    }

    /// <summary>The self-check and every enable read the switches from the file: after a failed save they laid the old ones again.</summary>
    [Fact]
    public void EveryCallerTakesTheLiveSwitchesTheAppSet()
    {
        var before = RealFirewall.WindowsServiceSwitches;
        try
        {
            RealFirewall.WindowsServiceSwitches = () => (false, true);
            Assert.Equal<(bool, bool)?>((false, true), RealFirewall.CurrentWindowsServiceSwitches());
            RealFirewall.WindowsServiceSwitches = () => (true, false);
            Assert.Equal<(bool, bool)?>((true, false), RealFirewall.CurrentWindowsServiceSwitches());
            // Unreadable settings: unknown, not the defaults (which open Windows Update the user closed).
            RealFirewall.WindowsServiceSwitches = () => null;
            Assert.Null(RealFirewall.CurrentWindowsServiceSwitches());
        }
        finally { RealFirewall.WindowsServiceSwitches = before; }
    }

    [Fact]
    public void TheNetshFallbackBindsTheCoreRuleToTheWindowsService()
    {
        var args = RealFirewall.ServicePortRuleNetshArgs("GimboWall-Allow-Core-DNS-UDP", "53", isUdp: true, "Dnscache");

        Assert.Contains($"program=\"{Path.Combine(Environment.SystemDirectory, "svchost.exe")}\"", args);
        Assert.Contains(" service=Dnscache ", args);
        Assert.Contains(" dir=out ", args);
        Assert.Contains(" protocol=UDP remoteport=53 ", args);
    }

    [Fact]
    public void TheCoreRuleMarkerIsMatchedRegardlessOfTheCase()
    {
        Assert.False(RealFirewall.IsRemovableOwnedRule("GimboWall-Allow-CORE-DNS-TCP"));
    }
}
