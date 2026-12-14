using GimboWall.Common.Backups;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>The engine is never enabled here, so no firewall rule is touched.</summary>
public sealed class ServiceFixes201Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public ServiceFixes201Tests()
    {
        Directory.CreateDirectory(_dir);
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes.txt");
        BackupService.TrustedFolderOverride = _dir;
    }

    public void Dispose()
    {
        BackupService.WrittenHashesPathOverride = null;
        BackupService.TrustedFolderOverride = null;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void ABackupSwappedAfterListingIsNotRestored()
    {
        var settings = new AppSettings { BackupDirectory = _dir };
        var listed = BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Ours.exe" }], settings, BackupReason.Manual, "1.0.0");
        var hash = Assert.Single(BackupService.ListBackups(settings)).ContentSha256;

        Assert.True(BackupService.LoadIfUnchanged(listed.FilePath!, hash).Success);

        // Same file, new valid content with a recomputed checksum.
        BackupService.CreateBackup([new AppRule { AppPath = @"C:\Evil\Evil.exe", Verdict = Verdict.Allow }], settings,
            BackupReason.Manual, "1.0.0", explicitFilePath: listed.FilePath);

        var load = BackupService.LoadIfUnchanged(listed.FilePath!, hash);
        Assert.False(load.Success);
        Assert.Equal("BackupErrChecksumMismatch", load.ErrorKey);
    }

    [Fact]
    public void ClearAllRulesSavesOnce()
    {
        var path = Path.Combine(_dir, "rules.json");
        var store = new RuleStore(path);
        foreach (var name in new[] { "A", "B", "C" })
            store.Upsert(new AppRule { AppPath = $@"C:\Apps\{name}.exe" });
        var svc = new FirewallService(store);
        var saves = 0;
        store.Changed += () => saves++;

        svc.ClearAllRules();

        Assert.Equal(1, saves);
        Assert.Empty(store.All);
        Assert.Empty(new RuleStore(path).All);
    }

    [Fact]
    public void RefreshingAnUnreadNotificationDoesNotRewriteTheFile()
    {
        var path = Path.Combine(_dir, "notifications.json");
        var store = new NotificationStore(path);
        store.Add(AppNotificationKind.SilentBlock, @"C:\Apps\Demo.exe", "Demo", "1.2.3.4:443");
        var saved = File.ReadAllText(path);
        var changed = 0;
        store.Changed += () => changed++;

        store.Add(AppNotificationKind.SilentBlock, @"C:\Apps\Demo.exe", "Demo", "1.2.3.4:443");

        Assert.Equal(saved, File.ReadAllText(path));
        Assert.Equal(1, changed);
        Assert.Single(store.All);

        // Coming back after it was read is saved again.
        store.MarkAllRead();
        saved = File.ReadAllText(path);
        store.Add(AppNotificationKind.SilentBlock, @"C:\Apps\Demo.exe", "Demo", "5.6.7.8:443");
        Assert.NotEqual(saved, File.ReadAllText(path));
    }
}
