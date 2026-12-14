using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class MainWindowFixes201Tests
{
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
