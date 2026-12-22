using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>Rule names carry a path hash, else two programs with the same file name (chrome.exe, setup.exe...) replace each other's rule.</summary>
public class FirewallRuleNameTests
{
    [Fact]
    public void TwoProgramsWithTheSameFileNameGetDifferentTags()
    {
        var first = RealFirewall.RuleTag(@"C:\Program Files\Browser\chrome.exe");
        var second = RealFirewall.RuleTag(@"C:\Users\test\AppData\Local\Browser\chrome.exe");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void TheSameProgramAlwaysGetsTheSameTag()
    {
        var first = RealFirewall.RuleTag(@"C:\Program Files\Browser\chrome.exe");
        var second = RealFirewall.RuleTag(@"c:\program files\browser\CHROME.EXE");

        Assert.Equal(first, second);
    }

    [Fact]
    public void TheTagIsStableAcrossCalls()
    {
        var path = @"C:\Program Files\Browser\chrome.exe";
        Assert.Equal(RealFirewall.RuleTag(path), RealFirewall.RuleTag(path));
    }

    [Fact]
    public void TheTagIsSixteenHexCharacters()
    {
        var tag = RealFirewall.RuleTag(@"C:\Program Files\Browser\chrome.exe");
        Assert.Equal(16, tag.Length);
        Assert.All(tag, c => Assert.True(char.IsAsciiDigit(c) || (c >= 'a' && c <= 'f')));
    }

    [Fact]
    public void DifferentProgramsProduceDifferentRuleNames()
    {
        var a = RealFirewall.RuleTag(@"C:\Apps\One\update.exe");
        var b = RealFirewall.RuleTag(@"C:\Apps\Two\update.exe");

        Assert.NotEqual($"GimboWall-Block-update~{a}", $"GimboWall-Block-update~{b}");
    }

    [Fact]
    public void TheSelfCheckNoticesADeletedDnsOrLoopbackRule()
    {
        var present = new HashSet<string>(RealFirewall.CoreRuleNames);
        Assert.False(RealFirewall.AnyCoreRuleMissing(present.Contains));

        foreach (var name in new[] { "GimboWall-Allow-Core-DNS-UDP", "GimboWall-Allow-Core-DNS-DoH", "GimboWall-Allow-Core-DHCP-Out", "GimboWall-Allow-Core-Loopback4-Out" })
        {
            present.Remove(name);
            Assert.True(RealFirewall.AnyCoreRuleMissing(present.Contains), name);
            present.Add(name);
        }
    }

    [Fact]
    public void TheSelfCheckWatchesTheAllowRuleOfItsOwnProgram()
    {
        // Same name as the rule the enable lays for it, so a deleted one is noticed.
        var exe = @"C:\Program Files\Gimbo Wall\GimboWall.exe";
        Assert.Equal($"GimboWall-Allow-GimboWall~{RealFirewall.RuleTag(exe)}", RealFirewall.SelfRuleName(exe));
        Assert.Null(RealFirewall.SelfRuleName(null));
    }
}
