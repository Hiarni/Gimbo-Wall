using System.Text.Json.Nodes;
using GimboWall.Common.Backups;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;

namespace GimboWall.Tests;

public sealed class Fixes211bBackupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public Fixes211bBackupTests()
    {
        Directory.CreateDirectory(_dir);
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes.txt");
    }

    public void Dispose()
    {
        BackupService.WrittenHashesPathOverride = null;
        BackupService.TrustedFolderOverride = null;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    /// <summary>A backup to a sleeping NAS holds the backup lock for the network timeout; the exit must not wait for it.</summary>
    [Fact]
    public async Task ClosingDoesNotWaitForARunningBackup()
    {
        var fw = new GimboWall.Service.Engine.FirewallService(new GimboWall.Service.Rules.RuleStore(Path.Combine(_dir, "rules.json")));
        var coordinator = new GimboWall.UI.Services.BackupCoordinator(fw, new AppSettings { AutoBackupEnabled = false }, () => "test");
        var gate = typeof(GimboWall.UI.Services.BackupCoordinator).GetField("_gate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(coordinator)!;
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var backup = Task.Run(() => { lock (gate) { held.Set(); release.Wait(); } });
        held.Wait();
        try
        {
            var dispose = Task.Run(coordinator.Dispose);
            Assert.Same(dispose, await Task.WhenAny(dispose, Task.Delay(TimeSpan.FromSeconds(2))));
        }
        finally
        {
            release.Set();
            await backup;
        }
    }

    /// <summary>rules.json held at start: the safety backup before a restore saved the empty list, and the real rules were gone.</summary>
    [Fact]
    public void NoBackupIsMadeOfAListNeverRead()
    {
        BackupService.TrustedFolderOverride = _dir;
        var path = Path.Combine(_dir, "rules.json");
        new GimboWall.Service.Rules.RuleStore(path).Upsert(new AppRule { AppPath = @"C:\Apps\Kept.exe", Verdict = Verdict.Allow });
        var settings = new AppSettings { AutoBackupEnabled = false, BackupDirectory = _dir };
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var fw = new GimboWall.Service.Engine.FirewallService(new GimboWall.Service.Rules.RuleStore(path));
            using var coordinator = new GimboWall.UI.Services.BackupCoordinator(fw, settings, () => "test");
            Assert.False(coordinator.CreateSafetyBackup(BackupReason.PreRestore).Success);
            Assert.False(coordinator.CreateManualBackup().Success);
        }
        Assert.Empty(Directory.GetFiles(_dir, "*" + BackupService.FileExtension));
    }

    [Fact]
    public void AFolderUsersCanChangeIsNeverUsedForBackups()
    {
        // %TEMP% belongs to the user: a junction planted there would redirect the elevated writes and deletes.
        var settings = new AppSettings { BackupDirectory = _dir };
        Assert.Equal(BackupService.DefaultBackupDirectory, BackupService.GetEffectiveDirectory(settings));

        var live = new AppSettings();
        live.ApplyRestoredPreferences(new AppSettings { BackupDirectory = _dir });
        Assert.Equal("", live.BackupDirectory);
    }

    [Fact]
    public void ABackupWithTwoSpellingsOfThePayloadIsRefused()
    {
        BackupService.TrustedFolderOverride = _dir;
        var ours = BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Ours.exe" }], new AppSettings { BackupDirectory = _dir }, BackupReason.Manual, "1.0.0");
        var node = JsonNode.Parse(File.ReadAllText(ours.FilePath!))!.AsObject();

        // The known checksum and payload under the lower-case names, another payload under the names the serializer binds.
        node["contentSha256"] = node["ContentSha256"]!.GetValue<string>();
        node["payload"] = node["Payload"]!.DeepClone();
        node["Payload"]!["Rules"]![0]!["AppPath"] = @"C:\Evil\Evil.exe";
        File.WriteAllText(ours.FilePath!, node.ToJsonString());

        Assert.Equal("BackupErrInvalidFormat", BackupService.LoadAndVerify(ours.FilePath!).ErrorKey);
    }

    [Fact]
    public void ALowerCaseBackupRestoresExactlyTheVerifiedPayload()
    {
        const string payload = "{\"Rules\":[{\"AppPath\":\"C:\\\\Apps\\\\Verified.exe\"}]}";
        var hash = BackupService.ComputeCanonicalElementSha256(System.Text.Json.JsonDocument.Parse(payload).RootElement);
        var file = Path.Combine(_dir, "lower" + BackupService.FileExtension);
        File.WriteAllText(file, "{\"schemaVersion\":1,\"contentSha256\":\"" + hash.ToUpperInvariant() + "\",\"payload\":" + payload + "}");

        var load = BackupService.LoadAndVerify(file);

        Assert.True(load.Success, load.ErrorKey);
        Assert.Equal(@"C:\Apps\Verified.exe", Assert.Single(load.Document!.Payload.Rules!).AppPath);
        Assert.Equal(hash, load.Document.ContentSha256);
    }

    /// <summary>Lower-case names inside the payload were read as nothing: 0 rules, and the restore replaced all rules with none.</summary>
    [Theory]
    [InlineData("{\"rules\":[{\"appPath\":\"C:\\\\Apps\\\\Lower.exe\",\"verdict\":0}]}", true)]
    [InlineData("{\"Rules\":[{\"Path\":\"C:\\\\Apps\\\\Other.exe\"}]}", false)]
    public void PayloadNamesAreReadInAnyCaseAndRulesWithoutAPathAreRefused(string payload, bool readable)
    {
        var hash = BackupService.ComputeCanonicalElementSha256(System.Text.Json.JsonDocument.Parse(payload).RootElement);
        var file = Path.Combine(_dir, "case" + BackupService.FileExtension);
        File.WriteAllText(file, "{\"schemaVersion\":1,\"contentSha256\":\"" + hash + "\",\"payload\":" + payload + "}");

        var load = BackupService.LoadAndVerify(file);

        Assert.Equal(readable, load.Success);
        if (readable)
        {
            var rule = Assert.Single(load.Document!.Payload.Rules!);
            Assert.Equal(@"C:\Apps\Lower.exe", rule.AppPath);
            Assert.Equal(Verdict.Allow, rule.Verdict);
        }
    }

    /// <summary>A backup written while the clock ran a year ahead stayed as "newest" and pushed the real newer ones out.</summary>
    [Fact]
    public void ABackupFromTheFutureIsPrunedFirst()
    {
        BackupService.TrustedFolderOverride = _dir;
        var settings = new AppSettings { BackupDirectory = _dir, BackupRetentionCount = 2 };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);
        string Write(int i) => BackupService.CreateBackup([new AppRule { AppPath = $@"C:\Apps\A{i}.exe" }], settings, BackupReason.Auto, "1.0.0", nowUtc: t0.AddMinutes(i)).FilePath!;

        var future = Write(1);
        File.SetLastWriteTimeUtc(future, DateTime.UtcNow.AddYears(1));
        var real = Write(2);
        var newest = Write(3);

        Assert.False(File.Exists(future));
        Assert.True(File.Exists(real));
        Assert.True(File.Exists(newest));
    }

    /// <summary>The clock ran a few minutes ahead, then a time sync set it back: the backups written meanwhile went first.</summary>
    [Fact]
    public void BackupsFromMinutesAheadStayTheNewest()
    {
        BackupService.TrustedFolderOverride = _dir;
        var settings = new AppSettings { BackupDirectory = _dir, BackupRetentionCount = 2 };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);
        string Write(int i) => BackupService.CreateBackup([new AppRule { AppPath = $@"C:\Apps\A{i}.exe" }], settings, BackupReason.Auto, "1.0.0", nowUtc: t0.AddMinutes(i)).FilePath!;

        var oldest = Write(1);
        File.SetLastWriteTimeUtc(oldest, DateTime.UtcNow.AddHours(-1));
        var ahead = Write(2);
        File.SetLastWriteTimeUtc(ahead, DateTime.UtcNow.AddMinutes(10));
        var newest = Write(3);

        Assert.False(File.Exists(oldest));
        Assert.True(File.Exists(ahead));
        Assert.True(File.Exists(newest));
    }

    /// <summary>Hours ahead (a clock in UTC after a dual boot) is no time sync: such a backup must not keep the real ones out.</summary>
    [Fact]
    public void BackupsFromHoursAheadArePrunedFirst()
    {
        BackupService.TrustedFolderOverride = _dir;
        var settings = new AppSettings { BackupDirectory = _dir, BackupRetentionCount = 2 };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);
        string Write(int i) => BackupService.CreateBackup([new AppRule { AppPath = $@"C:\Apps\A{i}.exe" }], settings, BackupReason.Auto, "1.0.0", nowUtc: t0.AddMinutes(i)).FilePath!;

        var ahead = Write(1);
        File.SetLastWriteTimeUtc(ahead, DateTime.UtcNow.AddHours(3));
        var older = Write(2);
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-1));
        var newest = Write(3);

        Assert.False(File.Exists(ahead));
        Assert.True(File.Exists(older));
        Assert.True(File.Exists(newest));
    }

    [Fact]
    public void RestoreSnapshotsHaveOwnSlots_AndNeverPushOutThePreClearSnapshot()
    {
        BackupService.TrustedFolderOverride = _dir;
        var settings = new AppSettings { BackupDirectory = _dir };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Before.exe" }], settings, BackupReason.PreClear, "1.0.0", nowUtc: t0).Success);
        // Written by an older version, where restores shared the "safety" slots.
        var old = Path.Combine(_dir, "gimbowall-safety-20261101-120000.gwbackup");
        Assert.True(BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Old.exe" }], settings, BackupReason.PreRestore, "1.0.0", explicitFilePath: old).Success);

        for (int i = 1; i <= 5; i++)
            Assert.True(BackupService.CreateBackup([new AppRule { AppPath = $@"C:\Apps\R{i}.exe" }], settings, BackupReason.PreRestore, "1.0.0", nowUtc: t0.AddMinutes(i)).Success);

        Assert.Equal(2, Directory.GetFiles(_dir, "gimbowall-safety-*.gwbackup").Length);
        Assert.Equal(BackupService.MaxRestoreSnapshots, Directory.GetFiles(_dir, "gimbowall-restore-*.gwbackup").Length);
        var listed = BackupService.ListBackups(settings);
        Assert.Contains(listed, b => b.Reason == BackupReason.PreClear);
        Assert.Contains(listed, b => b.FilePath == old && b.Reason == BackupReason.PreRestore);
    }
}
