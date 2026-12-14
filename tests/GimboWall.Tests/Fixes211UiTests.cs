using GimboWall.Common.Models;
using GimboWall.UI;

namespace GimboWall.Tests;

public class Fixes211UiTests
{
    private const string App = @"C:\Apps\demo.exe";

    private static readonly AppRule TempAllow = new()
    {
        AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound,
        InboundVerdict = Verdict.Block, OutboundVerdict = Verdict.Allow,
        ExpiresUtc = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc),
        PreviousInboundVerdict = Verdict.Block, PreviousOutboundVerdict = Verdict.Block
    };

    [Fact]
    public void AnUntouchedRuleCanBeSaved()
    {
        Assert.False(MainWindow.ChangedSinceOpened(TempAllow, TempAllow with { LastKnownVersion = "2.0" }));
    }

    [Fact]
    public void AnExpiredTemporaryAllowIsNotSavedAsPermanent()
    {
        // RemoveExpiredRules reverts to the verdicts from before and drops the expiry.
        var reverted = TempAllow with { OutboundVerdict = Verdict.Block, ExpiresUtc = null, PreviousInboundVerdict = null, PreviousOutboundVerdict = null };
        Assert.True(MainWindow.ChangedSinceOpened(TempAllow, reverted));
    }

    [Fact]
    public void AVerdictAPromptChangedMeanwhileIsNotOverwritten()
    {
        Assert.True(MainWindow.ChangedSinceOpened(TempAllow, TempAllow with { InboundVerdict = Verdict.Allow }));
        var undecided = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };
        Assert.True(MainWindow.ChangedSinceOpened(undecided, undecided with { InboundVerdict = Verdict.Block }));
    }
}
