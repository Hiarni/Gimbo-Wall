using GimboWall.Common.Backups;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;

namespace GimboWall.Tests;

/// <summary>settings.json held by a scanner at startup: the session runs on defaults, which must not end up in backups.</summary>
public sealed class SettingsUnreadableTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("gw-unreadable-").FullName;

    public void Dispose()
    {
        AppSettings.PathOverride = null;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private AppSettings LoadHeld()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{\"BackupRetentionCount\":7}");
        AppSettings.PathOverride = path;
        using var _ = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        var held = AppSettings.Load();
        Assert.True(held.LoadFailed);
        return held;
    }

    [Fact]
    public void TheAutoBackupWaitsAndAManualOneLeavesTheSettingsOut()
    {
        var held = LoadHeld();
        var backups = Path.Combine(_dir, "backups");
        Directory.CreateDirectory(backups);
        var rules = new[] { new AppRule { AppPath = @"C:\Apps\A.exe" } };

        var auto = BackupService.RunAutoBackupIfDue(rules, held, overrideDirectory: backups);
        Assert.True(auto.SkippedUnchanged);
        Assert.Empty(Directory.GetFiles(backups));

        var manual = BackupService.CreateBackup(rules, held, BackupReason.Manual, overrideDirectory: backups);
        Assert.True(manual.Success);
        var loaded = BackupService.LoadAndVerify(manual.FilePath!);
        Assert.True(loaded.Success);
        Assert.Null(loaded.Document!.Payload.Settings);
        Assert.Single(loaded.Document.Payload.Rules!);
    }
}
