using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class MainWindowFixes201Tests
{
    [Fact]
    public void TheRuleListRefusesAChangeTheFirewallNeverApplies()
    {
        var svchost = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "svchost.exe");
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var defender = Path.Combine(programFiles, "Windows Defender", "MsMpEng.exe");
        Assert.False(MainWindow.CanApply(svchost, Verdict.Allow));
        Assert.False(MainWindow.CanApply(svchost, Verdict.Block));
        Assert.False(MainWindow.CanApply(defender, Verdict.Block));
        Assert.True(MainWindow.CanApply(defender, Verdict.Allow));
        Assert.True(MainWindow.CanApply(Path.Combine(programFiles, "Mozilla Firefox", "firefox.exe"), Verdict.Block));
    }

    private const string Exe = @"C:\Program Files\Gimbo Wall\GimboWall.exe";
    private const string Portable = @"D:\Tools\GimboWall\GimboWall.exe";

    [Fact]
    public void AHeldMutexCountsOnlyTogetherWithAnotherGimboWallProcess()
    {
        Assert.True(StartupHelper.IsAnotherInstance(Exe, 10, mutexHeldByOther: false, [(10, Exe), (11, Exe)]));   // same path running
        Assert.True(StartupHelper.IsAnotherInstance(Exe, 10, mutexHeldByOther: true, [(10, Exe), (11, Portable)])); // other copy holds it
        Assert.True(StartupHelper.IsAnotherInstance(Exe, 10, mutexHeldByOther: true, [(11, null)]));              // path unreadable
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, mutexHeldByOther: true, [(10, Exe)]));              // squatter, nobody else
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, mutexHeldByOther: false, [(10, Exe), (11, Portable)])); // free: a dying copy
    }

    [Fact]
    public void ATimedOutPromptOnlyBlocksWhileTheAppIsStillUndecided()
    {
        var allowed = new AppRule { AppPath = Exe, Verdict = Verdict.Allow, Direction = Direction.Both };
        var asking = new AppRule { AppPath = Exe, Verdict = Verdict.Allow, Direction = Direction.Inbound, InboundVerdict = Verdict.Allow };

        Assert.False(PromptManager.IsDecided(true, FirewallMode.Ask, null, Direction.Outbound, hasSession: false));
        Assert.False(PromptManager.IsDecided(true, FirewallMode.Ask, asking, Direction.Outbound, hasSession: false));
        Assert.True(PromptManager.IsDecided(true, FirewallMode.Ask, allowed, Direction.Outbound, hasSession: false));
        Assert.True(PromptManager.IsDecided(true, FirewallMode.Ask, null, Direction.Outbound, hasSession: true));
        Assert.True(PromptManager.IsDecided(false, FirewallMode.Ask, null, Direction.Outbound, hasSession: false));
        Assert.True(PromptManager.IsDecided(true, FirewallMode.BlockAll, null, Direction.Outbound, hasSession: false));
    }

    /// <summary>The program was blocked in the rule list while its card stayed open: "Allow once" then opened it anyway.</summary>
    [Fact]
    public void AStaleAllowOnceYieldsToADecisionMadeElsewhere()
    {
        var blocked = new AppRule { AppPath = Exe, Verdict = Verdict.Block, Direction = Direction.Both };
        Assert.True(PromptManager.Overruled(timedOut: false, PopupDecision.AllowOnce)
            && PromptManager.IsDecided(true, FirewallMode.Ask, blocked, Direction.Outbound, hasSession: false));
        // "Later" on a decided program noted an open decision in the bell.
        Assert.True(PromptManager.Overruled(timedOut: false, PopupDecision.Dismiss));
        // A deliberate "Always" still wins: the user chose it over what the list says.
        Assert.False(PromptManager.Overruled(timedOut: false, PopupDecision.AllowAlways));
        Assert.False(PromptManager.Overruled(timedOut: false, PopupDecision.BlockAlways));
    }

    [Fact]
    public void AnEditedRuleKeepsItsExpiryOnlyWhileSomethingStaysAllowed()
    {
        var until = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var temporary = new AppRule { AppPath = Exe, Verdict = Verdict.Allow, Direction = Direction.Outbound, ExpiresUtc = until };

        Assert.Equal(until, MainWindow.ExpiryAfterEdit(temporary, Verdict.Block, Verdict.Allow));
        Assert.Equal(until, MainWindow.ExpiryAfterEdit(temporary, Verdict.Allow, Verdict.Block));
        Assert.Null(MainWindow.ExpiryAfterEdit(temporary, Verdict.Block, Verdict.Block));
    }
}
