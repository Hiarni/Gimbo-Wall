using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>Only a program proven gone from a local disk may lose its rule; everything else stays.</summary>
public sealed class RuleCleanupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"gimbowall-cleanup-{Guid.NewGuid():N}");
    private readonly string _present;
    private readonly string _deleted;

    public RuleCleanupTests()
    {
        Directory.CreateDirectory(_dir);
        _present = Path.Combine(_dir, "present.exe");
        _deleted = Path.Combine(_dir, "deleted.exe");
        File.WriteAllText(_present, "");
        File.WriteAllText(_deleted, "");
        File.Delete(_deleted);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static string AbsentDrivePath()
    {
        var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToHashSet();
        var letter = "QRSTUVWXYZ".First(c => !used.Contains(c));
        return $@"{letter}:\Games\game.exe";
    }

    [Fact]
    public void ClassifiesPresentMissingAndUnverifiable()
    {
        Assert.Equal(ProgramState.Present, RuleCleanup.Classify(_present));
        Assert.Equal(ProgramState.Missing, RuleCleanup.Classify(_deleted));
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(@"\\server\share\tool.exe"));
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(AbsentDrivePath()));
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify("System"));
        // A Store package is never proven uninstalled, even when its versioned file is gone.
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(_deleted, "Microsoft.Demo_8wekyb3d8bbwe"));
        Assert.Equal(ProgramState.Present, RuleCleanup.Classify(_present, "Microsoft.Demo_8wekyb3d8bbwe"));
    }

    [Fact]
    public void ScanListsMissingAndCountsOnlyAbsentDrives()
    {
        var scan = RuleCleanup.Scan(
        [
            new AppRule { AppPath = _present },
            new AppRule { AppPath = _deleted },
            new AppRule { AppPath = AbsentDrivePath() },
            new AppRule { AppPath = @"\\server\share\tool.exe" },
            new AppRule { AppPath = "System" },
        ]);
        Assert.Equal(_deleted, Assert.Single(scan.Missing).AppPath);
        Assert.Equal(1, scan.Unavailable);
    }

    [Fact]
    public void VersionedWebViewAndDefenderAnchorsStay()
    {
        // RuleStore lets a rule on an old version folder cover the updated program, for the shared runtime only.
        var shared = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(Path.Combine(shared, @"Microsoft\EdgeWebView\Application\1.0.0.0-gimbowall-gone\msedgewebview2.exe")));
        // A per-user runtime asks again after its update, so its old version folder being gone does mean gone.
        Assert.Equal(ProgramState.Missing, RuleCleanup.Classify(Path.Combine(_dir, @"EdgeWebView\Application\131.0.0.0\msedgewebview2.exe")));
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(Path.Combine(RuleStore.DefenderPlatformRoot, @"4.18.0-gimbowall-gone\MsMpEng.exe")));
    }

    [Fact]
    public void MissingFirstLevelFolderMeansMaybeAnotherDisk()
    {
        var root = Path.GetPathRoot(_dir)!;
        Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(Path.Combine(root, $"gimbowall-gone-{Guid.NewGuid():N}", "game.exe")));
        Assert.Equal(ProgramState.Missing, RuleCleanup.Classify(Path.Combine(_dir, "gone", "game.exe")));
    }

    [Fact]
    public void JunctionToAnUnpluggedDiskStays()
    {
        var link = Path.Combine(_dir, "library");
        // mklink /J needs no admin rights and accepts a target that does not exist.
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{Path.Combine(_dir, "unplugged")}\"") { CreateNoWindow = true, UseShellExecute = false })!)
            p.WaitForExit();
        try
        {
            Assert.True(File.GetAttributes(link).HasFlag(FileAttributes.ReparsePoint));
            Assert.Equal(ProgramState.Unverifiable, RuleCleanup.Classify(Path.Combine(link, @"common\game.exe")));
        }
        // The recursive delete in Dispose fails on a junction to a missing target and left the folder in %TEMP% each run.
        finally { Directory.Delete(link); }
    }

    /// <summary>An ownership retry reaching Enable after the app released the engine on exit would leave a default-deny nobody owns.</summary>
    [Fact]
    public void NoEnableGetsThroughAfterDispose()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        svc.Dispose();

        Assert.False(svc.Enable(FirewallMode.Ask));
        Assert.False(svc.IsEnabled);
    }

    [Fact]
    public void RemoveRulesRemovesExactlyTheGivenPathsWithOneSave()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        svc.Store.ReplaceAll(
        [
            new AppRule { AppPath = @"C:\Apps\a.exe" },
            new AppRule { AppPath = @"C:\Apps\b.exe" },
            new AppRule { AppPath = @"C:\Apps\c.exe" },
        ]);
        var saves = 0;
        svc.Store.Changed += () => saves++;

        svc.RemoveRules([@"C:\APPS\A.EXE", @"C:\Apps\c.exe", @"C:\Apps\not-a-rule.exe"]);

        Assert.Equal(1, saves);
        Assert.Equal(@"C:\Apps\b.exe", Assert.Single(svc.Store.All).AppPath);
        Assert.Equal(@"C:\Apps\b.exe", Assert.Single(new RuleStore(Path.Combine(_dir, "rules.json")).All).AppPath);
    }

    [Fact]
    public void NotificationCleanupRemovesOnlyThoseOfMissingPrograms()
    {
        var store = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        store.Add(AppNotificationKind.AutoBlocked, _present, "Present");
        store.Add(AppNotificationKind.AutoBlocked, _deleted, "Deleted");
        store.Add(AppNotificationKind.PendingDecision, _deleted, "Deleted");
        store.Add(AppNotificationKind.AutoBlocked, AbsentDrivePath(), "Away");
        store.Add(AppNotificationKind.ProtectionOff);

        Assert.Equal(2, RuleCleanup.CountNotificationsOfMissingPrograms(store.All));
        Assert.Equal(2, RuleCleanup.RemoveNotificationsOfMissingPrograms(store));

        Assert.Equal(3, store.All.Count);
        Assert.DoesNotContain(store.All, n => n.AppPath == _deleted);
        Assert.Equal(3, new NotificationStore(Path.Combine(_dir, "notifications.json")).All.Count);
    }
}
