using GimboWall.Common.Models;

namespace GimboWall.Tests;

public class AppRuleDirectionTests
{
    private const string App = @"C:\Apps\demo.exe";

    [Fact]
    public void OutboundOnlyAllowAsksOnceInboundIsTried()
    {
        var rule = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };
        Assert.Equal(Verdict.Block, rule.EffectiveInboundVerdict);
        Assert.True(rule.AsksFor(Direction.Inbound));
        Assert.False(rule.AsksFor(Direction.Outbound));
    }

    [Fact]
    public void AnExplicitInboundBlockNeverAsks()
    {
        var rule = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound, InboundVerdict = Verdict.Block, OutboundVerdict = Verdict.Allow };
        Assert.False(rule.AsksFor(Direction.Inbound));
    }

    [Theory]
    [InlineData(Verdict.Allow)]
    [InlineData(Verdict.Block)]
    public void LegacyBothRulesNeverAsk(Verdict verdict)
    {
        var rule = new AppRule { AppPath = App, Verdict = verdict, Direction = Direction.Both };
        Assert.False(rule.AsksFor(Direction.Inbound));
        Assert.False(rule.AsksFor(Direction.Outbound));
    }

    [Fact]
    public void InboundOnlyAllowAsksOnceOutboundIsTried()
    {
        var rule = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Inbound, InboundVerdict = Verdict.Allow };
        Assert.True(rule.AsksFor(Direction.Outbound));
        Assert.False(rule.AsksFor(Direction.Inbound));
    }
}
