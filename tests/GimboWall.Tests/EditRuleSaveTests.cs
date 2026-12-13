using GimboWall.Common.Models;
using GimboWall.UI;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class EditRuleSaveTests
{
    private const string App = @"C:\Apps\demo.exe";

    [Fact]
    public void AnUnchangedUndecidedDirectionStaysUndecided()
    {
        // Allowed outbound, inbound never decided: it asks on its first attempt.
        var rule = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };

        var (inbound, outbound) = MainWindow.UndecidedAfterEdit(rule, Verdict.Block, Verdict.Allow);

        Assert.True(inbound);
        Assert.False(outbound);
    }

    [Fact]
    public void AChangedUndecidedDirectionBecomesExplicit()
    {
        var rule = new AppRule { AppPath = App, Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };

        var (inbound, _) = MainWindow.UndecidedAfterEdit(rule, Verdict.Allow, Verdict.Allow);

        Assert.False(inbound);
    }

    [Theory]
    [InlineData(Verdict.Allow)]
    [InlineData(Verdict.Block)]
    public void LegacyBothRulesNeverBecomeUndecided(Verdict verdict)
    {
        var rule = new AppRule { AppPath = App, Verdict = verdict, Direction = Direction.Both };

        Assert.Equal((false, false), MainWindow.UndecidedAfterEdit(rule, verdict, verdict));
    }

    [Theory]
    [InlineData("PID 1234", 1234)]
    [InlineData("987", 987)]
    [InlineData("", 0)]
    [InlineData("PID x", 0)]
    public void LogPidSortsAsANumber(string text, int expected)
    {
        Assert.Equal(expected, new LogItem { ProcessId = text }.Pid);
    }
}
