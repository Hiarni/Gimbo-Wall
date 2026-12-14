using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using GimboWall.Common.Backups;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;

namespace GimboWall.Tests;

public sealed class CommonFixes202Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public CommonFixes202Tests()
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

    private static void CreateJunction(string link, string target)
    {
        // Junctions need no administrator rights, unlike symbolic links.
        var start = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };
        using var process = Process.Start(start)!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public void AJunctionPlantedAfterTheFolderWasLookedAtIsStillRecognised()
    {
        var target = Path.Combine(_dir, "target");
        Directory.CreateDirectory(target);
        var link = Path.Combine(_dir, "GimboWall");

        // The check after Create reuses this object: it must not answer from what it saw before.
        var info = new DirectoryInfo(link);
        Assert.False(DataFolderSecurity.IsReparsePoint(info));
        CreateJunction(link, target);
        Assert.True(DataFolderSecurity.IsReparsePoint(info));
        Assert.False(DataFolderSecurity.IsReparsePoint(new DirectoryInfo(target)));

        Directory.Delete(target);
        Assert.True(DataFolderSecurity.IsReparsePoint(info));
    }

    [Fact]
    public void HardenNeverFollowsAJunctionAtTheRoot()
    {
        var target = Path.Combine(_dir, "target");
        Directory.CreateDirectory(target);
        var victim = Path.Combine(target, "keep.txt");
        File.WriteAllText(victim, "x");
        var link = Path.Combine(_dir, "GimboWall");
        CreateJunction(link, target);
        var ownerBefore = new FileInfo(victim).GetAccessControl().GetOwner(typeof(SecurityIdentifier));

        DataFolderSecurity.Harden(link);

        Assert.True(File.Exists(victim));
        Assert.Equal(ownerBefore, new FileInfo(victim).GetAccessControl().GetOwner(typeof(SecurityIdentifier)));
        // Without elevation Harden does nothing; with it the link is replaced by a real folder.
        using var identity = WindowsIdentity.GetCurrent();
        if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            Assert.False(DataFolderSecurity.IsReparsePoint(new DirectoryInfo(link)));
    }

    [Fact]
    public void AForeignAutoBackupInACustomFolderDoesNotStandInForOurs()
    {
        var settings = new AppSettings { BackupDirectory = _dir, AutoBackupEnabled = true, AutoBackupFrequency = BackupFrequency.Daily };
        List<AppRule> rules = [new AppRule { AppPath = @"C:\Apps\Ours.exe" }];
        var hash = BackupService.ComputeDeduplicationHash(rules, settings);
        settings.LastAutoBackupUtc = DateTime.UtcNow.AddHours(-1);
        settings.LastAutoBackupHash = hash;

        // Valid checksum and auto-backup name, but not written on this PC: another PC's backup or a planted one.
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-elsewhere.txt");
        Assert.True(BackupService.CreateBackup([new AppRule { AppPath = @"C:\Evil\Evil.exe" }], settings, BackupReason.Auto, "1.0.0").Success);
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes.txt");

        Assert.True(BackupService.IsAutoBackupDue(settings, hash));

        Assert.True(BackupService.CreateBackup(rules, settings, BackupReason.Auto, "1.0.0").Success);
        Assert.False(BackupService.IsAutoBackupDue(settings, hash));
    }

    [Fact]
    public void ARefreshOfAnUnreadNotificationIsSavedOnFlush()
    {
        var path = Path.Combine(_dir, "notifications.json");
        var store = new NotificationStore(path);
        store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo", "1.1.1.1:443");
        var refreshed = store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo", "2.2.2.2:443");
        Assert.DoesNotContain("2.2.2.2:443", File.ReadAllText(path));

        store.Flush();

        var saved = Assert.Single(new NotificationStore(path).All);
        Assert.Equal("2.2.2.2:443", saved.Detail);
        Assert.Equal(refreshed.Timestamp, saved.Timestamp);
    }

    [Fact]
    public void FlushWithoutChangesDoesNotWrite()
    {
        var path = Path.Combine(_dir, "notifications.json");
        var store = new NotificationStore(path);
        store.Flush();
        Assert.False(File.Exists(path));

        store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo");
        File.Delete(path);
        store.Flush();
        Assert.False(File.Exists(path));
    }
}

[Collection("ConnectionLog")]
public sealed class ConnectionLogReaderEncodingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public ConnectionLogReaderEncodingTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "blocked.log");
        ConnectionLogReader.PathOverride = _path;
        ConnectionLogReader.Reset();
    }

    public void Dispose()
    {
        ConnectionLogReader.PathOverride = null;
        ConnectionLogReader.Reset();
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static string Line(int i, string app) => $"2026-10-20 10:00:{i:00} | Block | Outbound | {app} | 1.1.1.{i}:443 | PID {i}";

    [Fact]
    public void NonAsciiPathsWithLfEndingsAreReadIncrementallyWithoutDrift()
    {
        // Two and three byte UTF-8 characters: the offset counts bytes, not characters.
        const string jurgen = @"C:\Users\Jürgen\AppData\Local\Größe.exe";
        const string cjk = @"C:\Users\Jürgen\写真\編集.exe";
        File.WriteAllText(_path, Line(1, jurgen) + "\n" + Line(2, cjk) + "\n", Utf8NoBom);

        var first = ConnectionLogReader.Refresh();
        Assert.Equal(new[] { jurgen, cjk }, first.Select(e => e.AppPath));
        Assert.Equal("Größe.exe", first[0].DisplayName);

        for (var i = 3; i <= 6; i++)
        {
            File.AppendAllText(_path, Line(i, i % 2 == 0 ? cjk : jurgen) + "\n", Utf8NoBom);
            var entries = ConnectionLogReader.Refresh();

            Assert.Equal(i, entries.Count);
            // The same object: the append landed on a line boundary and nothing was read again.
            Assert.Same(first[0], entries[0]);
            Assert.Equal(i % 2 == 0 ? cjk : jurgen, entries[^1].AppPath);
            Assert.Equal($"1.1.1.{i}", entries[^1].RemoteAddress);
            Assert.Equal(443, entries[^1].RemotePort);
            Assert.Equal($"PID {i}", entries[^1].ProcessId);
        }
    }
}
