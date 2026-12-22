using System.IO;
using System.Text.Json;
using GimboWall.Common.Backups;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;

namespace GimboWall.Tests;

public sealed class BackupServiceTests : IDisposable
{
    private readonly string _tempDir;

    public BackupServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"GimboWall_BackupTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        // The test folder is a custom one: rotation only counts backups whose checksum Gimbo Wall recorded.
        BackupService.WrittenHashesPathOverride = Path.Combine(_tempDir, "written-hashes.txt");
        // Only administrators could create a protected folder; the tests run without those rights.
        BackupService.TrustedFolderOverride = _tempDir;
    }

    public void Dispose()
    {
        BackupService.WrittenHashesPathOverride = null;
        BackupService.TrustedFolderOverride = null;
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch { }
    }

    private static List<AppRule> SampleRules(int count = 1)
    {
        var list = new List<AppRule>();
        for (int i = 0; i < count; i++)
        {
            list.Add(new AppRule
            {
                AppPath = $@"C:\Apps\Sample{i}.exe",
                LastKnownVersion = $"1.0.{i}",
                OutboundVerdict = i % 2 == 0 ? Verdict.Allow : Verdict.Block,
                InboundVerdict = Verdict.Allow,
                CreatedAt = new DateTime(2026, 1, 1, 0, i, 0, DateTimeKind.Utc)
            });
        }
        return list;
    }

    /// <summary>Pausing prompts from the tray is not kept in a backup; it counted as a settings change all the same,
    /// and toggling it pushed older restore points out of an "on change" backup.</summary>
    [Fact]
    public void PausingPromptsTooIsNoSettingsChangeForBackups()
    {
        List<AppRule> rules = [new AppRule { AppPath = @"C:\Apps\Ours.exe" }];
        var settings = new AppSettings();
        var before = BackupService.ComputeDeduplicationHash(rules, settings);
        settings.PausePromptsToo = true;
        Assert.Equal(before, BackupService.ComputeDeduplicationHash(rules, settings));
    }

    [Fact]
    public void BackupRetentionCount_IsClampedBetweenOneAndSeven_AndDefaultsToThree()
    {
        var s = new AppSettings();
        Assert.Equal(3, s.BackupRetentionCount);
        Assert.Equal(1, AppSettings.MinBackupRetention);
        Assert.Equal(7, AppSettings.MaxBackupRetention);

        s.BackupRetentionCount = 0;
        Assert.Equal(1, s.BackupRetentionCount);

        s.BackupRetentionCount = -10;
        Assert.Equal(1, s.BackupRetentionCount);

        s.BackupRetentionCount = 30;
        Assert.Equal(7, s.BackupRetentionCount);

        s.BackupRetentionCount = 5;
        Assert.Equal(5, s.BackupRetentionCount);
    }

    [Fact]
    public void AutoBackup_DeduplicatesTransientChanges_AndCreatesBackupWhenRealStateChanges()
    {
        var settings = new AppSettings
        {
            BackupDirectory = _tempDir,
            AutoBackupEnabled = true,
            AutoBackupFrequency = BackupFrequency.OnChange,
            BackupRetentionCount = 3
        };
        var rules = SampleRules(2);
        var t0 = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

        var first = BackupService.RunAutoBackupIfDue(rules, settings, "2.4.0", nowUtc: t0);
        Assert.True(first.Success);
        Assert.False(first.SkippedUnchanged);
        Assert.NotNull(first.FilePath);

        // Changing window geometry or temporary alert pause should NOT trigger a duplicate snapshot.
        settings.MainWindowWidth = 1440;
        settings.MainWindowHeight = 900;
        settings.FloatingAlertsPausedUntilUtc = t0.AddMinutes(30);

        var transientCheck = BackupService.RunAutoBackupIfDue(rules, settings, "2.4.0", nowUtc: t0.AddMinutes(5));
        Assert.True(transientCheck.Success);
        Assert.True(transientCheck.SkippedUnchanged);

        // Adding a rule IS a meaningful change and creates a second snapshot in OnChange mode.
        rules.Add(new AppRule
        {
            AppPath = @"C:\Apps\NewApp.exe",
            LastKnownVersion = "2.0.0",
            OutboundVerdict = Verdict.Block
        });

        var changed = BackupService.RunAutoBackupIfDue(rules, settings, "2.4.0", nowUtc: t0.AddMinutes(6));
        Assert.True(changed.Success);
        Assert.False(changed.SkippedUnchanged);
        Assert.NotEqual(first.FilePath, changed.FilePath);
    }

    /// <summary>Closing the app during a backup left its temp file in the backup folder for good.</summary>
    [Fact]
    public void ABackupClearsTempFilesOfCutOffBackupsButNoOthers()
    {
        string Old(string name)
        {
            var path = Path.Combine(_tempDir, name);
            File.WriteAllText(path, "x");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-1));
            return path;
        }
        var cutOff = Old($"gimbowall-auto-2026-12-22_10-00-00.gwbackup.{Guid.NewGuid():N}.tmp");
        var foreign = Old($"notes.txt.{Guid.NewGuid():N}.tmp");

        Assert.True(BackupService.CreateBackup(SampleRules(1), new AppSettings { BackupDirectory = _tempDir }, BackupReason.Manual, "2.4.0").Success);

        Assert.False(File.Exists(cutOff));
        Assert.True(File.Exists(foreign));
    }

    [Fact]
    public void AutoBackup_RotationStrictlyKeepsLimit_AndPreservesManualAndUnrelatedFiles()
    {
        var settings = new AppSettings
        {
            BackupDirectory = _tempDir,
            AutoBackupEnabled = true,
            AutoBackupFrequency = BackupFrequency.OnChange,
            BackupRetentionCount = 3
        };

        var unrelatedTxt = Path.Combine(_tempDir, "important-notes.txt");
        File.WriteAllText(unrelatedTxt, "keep me intact");

        var t0 = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);
        var manual = BackupService.CreateBackup(SampleRules(1), settings, BackupReason.Manual, "2.4.0", nowUtc: t0);
        Assert.True(manual.Success);
        Assert.True(File.Exists(manual.FilePath));

        for (int i = 1; i <= 6; i++)
        {
            var res = BackupService.RunAutoBackupIfDue(
                SampleRules(i),
                settings,
                "2.4.0",
                nowUtc: t0.AddMinutes(i));
            Assert.True(res.Success);
            Assert.False(res.SkippedUnchanged);
        }

        var autoFiles = Directory.GetFiles(_tempDir, "gimbowall-auto-*.gwbackup");
        Assert.Equal(3, autoFiles.Length);
        Assert.True(File.Exists(manual.FilePath));
        Assert.True(File.Exists(unrelatedTxt));
    }

    [Fact]
    public void SafetyBackup_IsCappedAtThreeSnapshots()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);

        for (int i = 0; i < 5; i++)
        {
            var reason = i % 2 == 0 ? BackupReason.PreClear : BackupReason.PreRestore;
            var res = BackupService.CreateBackup(SampleRules(i + 1), settings, reason, "2.4.0", nowUtc: t0.AddSeconds(i * 10));
            Assert.True(res.Success);
        }

        var safetyFiles = Directory.GetFiles(_tempDir, "gimbowall-safety-*.gwbackup");
        Assert.Equal(BackupService.MaxSafetySnapshots, safetyFiles.Length);
    }

    [Fact]
    public void CleanupBackups_HaveOwnSlots_AndNeverPushOutThePreClearSnapshot()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir };
        var t0 = new DateTime(2026, 11, 12, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(BackupService.CreateBackup(SampleRules(9), settings, BackupReason.PreClear, "2.4.0", nowUtc: t0).Success);

        for (int i = 1; i <= 5; i++)
            Assert.True(BackupService.CreateBackup(SampleRules(i), settings, BackupReason.PreCleanup, "2.4.0", nowUtc: t0.AddDays(i)).Success);

        Assert.Single(Directory.GetFiles(_tempDir, "gimbowall-safety-*.gwbackup"));
        Assert.Equal(BackupService.MaxCleanupSnapshots, Directory.GetFiles(_tempDir, "gimbowall-cleanup-*.gwbackup").Length);
        var listed = BackupService.ListBackups(settings);
        Assert.Equal(BackupService.MaxCleanupSnapshots, listed.Count(b => b.Reason == BackupReason.PreCleanup && b.IsValid));
        Assert.Contains(listed, b => b.Reason == BackupReason.PreClear);
    }

    [Fact]
    public void LoadAndVerify_DetectsTamperedPayload_WithChecksumMismatch()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir };
        var res = BackupService.CreateBackup(SampleRules(2), settings, BackupReason.Manual, "2.4.0");
        Assert.True(res.Success);
        Assert.NotNull(res.FilePath);

        var ok = BackupService.LoadAndVerify(res.FilePath!);
        Assert.True(ok.Success);
        Assert.NotNull(ok.Document);
        Assert.Equal(2, ok.Document!.Payload.Rules!.Count);

        // Tamper with payload without recomputing ContentSha256
        var raw = File.ReadAllText(res.FilePath!);
        var tampered = raw.Replace("Sample0.exe", "Tampered.exe", StringComparison.Ordinal);
        Assert.NotEqual(raw, tampered);
        File.WriteAllText(res.FilePath!, tampered);

        var failed = BackupService.LoadAndVerify(res.FilePath!);
        Assert.False(failed.Success);
        Assert.Equal("BackupErrChecksumMismatch", failed.ErrorKey);
    }

    /// <summary>A hash written again kept its first place and fell out first: the user's own backup was then listed as foreign.</summary>
    [Fact]
    public void AHashWrittenAgainIsKeptAsTheNewest()
    {
        BackupService.RememberWrittenHash("own");
        for (int i = 0; i < 499; i++) BackupService.RememberWrittenHash($"auto{i}");
        BackupService.RememberWrittenHash("own");
        BackupService.RememberWrittenHash("next");

        var kept = BackupService.ReadWrittenHashes();
        Assert.Contains("own", kept);
        Assert.Contains("next", kept);
        Assert.DoesNotContain("auto0", kept);
    }

    [Fact]
    public void ValidateWritableDirectory_RefusesAFolderUsersCanChange_AndRejectsEmpty()
    {
        // Under %TEMP%, which the user and every program of theirs can change.
        var nested = Path.Combine(_tempDir, "nested", "backups");
        Assert.False(BackupService.ValidateWritableDirectory(nested, out var err1));
        Assert.Equal(Strings.T("BackupErrFolderNotProtected"), err1);
        Assert.False(Directory.Exists(nested));

        Assert.False(BackupService.ValidateWritableDirectory("   ", out var err2));
        Assert.False(string.IsNullOrWhiteSpace(err2));

        // A bare name was taken from the working folder (System32 under the logon task); a share is refused like on a restore.
        Assert.False(BackupService.ValidateWritableDirectory("Backups", out var err3));
        Assert.Equal(Strings.T("BackupErrFolderNotAbsolute"), err3);
        Assert.False(BackupService.ValidateWritableDirectory(@"\\nas\share", out var err4));
        Assert.Equal(Strings.T("BackupErrFolderNotAbsolute"), err4);
    }

    [Fact]
    public void ApplyRestoredPreferences_RestoresUserChoices_WithoutClobberingWindowGeometry()
    {
        var live = new AppSettings
        {
            Language = Lang.En,
            Theme = AppTheme.GimboWall,
            MainWindowWidth = 1333,
            MainWindowHeight = 888
        };

        var snapshot = new AppSettings
        {
            Language = Lang.De,
            Theme = AppTheme.Light,
            FirewallEnabled = true,
            RunAtStartup = true,
            FirewallMode = FirewallMode.BlockAll,
            BackupDirectory = _tempDir,
            AutoBackupFrequency = BackupFrequency.Weekly,
            MainWindowWidth = 800,
            MainWindowHeight = 600
        };
        // Simulate JSON deserializing out-of-bounds value via serializer
        var json = JsonSerializer.Serialize(snapshot).Replace("\"BackupRetentionCount\":3", "\"BackupRetentionCount\":99");
        Assert.Contains("\"BackupRetentionCount\":99", json);
        var deserialized = JsonSerializer.Deserialize<AppSettings>(json)!;

        live.ApplyRestoredPreferences(deserialized);

        Assert.Equal(Lang.De, live.Language);
        Assert.Equal(AppTheme.Light, live.Theme);
        Assert.Equal(FirewallMode.BlockAll, live.FirewallMode);
        Assert.True(live.RunAtStartup);
        Assert.Equal(BackupFrequency.Weekly, live.AutoBackupFrequency);
        Assert.Equal(_tempDir, live.BackupDirectory);
        Assert.Equal(7, live.BackupRetentionCount);
        Assert.Equal(1333, live.MainWindowWidth);
        Assert.Equal(888, live.MainWindowHeight);
    }

    [Fact]
    public void LoadAndVerify_RebuildsSummaryFromPayload_IgnoringEditedSummary()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir, FirewallMode = FirewallMode.Killswitch };
        var res = BackupService.CreateBackup(SampleRules(3), settings, BackupReason.Manual, "2.4.0");
        Assert.True(res.Success);

        // The summary is not covered by the checksum, so an edit there still verifies.
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(res.FilePath!))!;
        node["Summary"]!["TotalRules"] = 0;
        node["Summary"]!["FirewallMode"] = "Ask";
        File.WriteAllText(res.FilePath!, node.ToJsonString());

        var loaded = BackupService.LoadAndVerify(res.FilePath!);
        Assert.True(loaded.Success);
        Assert.Equal(3, loaded.Document!.Summary.TotalRules);
        Assert.Equal(FirewallMode.Killswitch, loaded.Document.Summary.FirewallMode);
    }

    [Fact]
    public void LoadAndVerify_RejectsOversizedFiles()
    {
        var path = Path.Combine(_tempDir, "huge" + BackupService.FileExtension);
        using (var fs = File.Create(path)) fs.SetLength(16L * 1024 * 1024 + 1);

        var loaded = BackupService.LoadAndVerify(path);
        Assert.False(loaded.Success);
        Assert.Equal("BackupErrInvalidFormat", loaded.ErrorKey);
    }

    [Fact]
    public void Rotation_NeverDeletesTheBackupJustWritten_EvenWhenOlderFilesSortAfterIt()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir, BackupRetentionCount = 1 };

        // A name from "the future" (e.g. before a clock or DST change) sorts after the new one.
        var future = Path.Combine(_tempDir, "gimbowall-auto-29991231-235959.gwbackup");
        File.WriteAllText(future, "{}");
        File.SetLastWriteTimeUtc(future, DateTime.UtcNow.AddDays(-1));

        var res = BackupService.CreateBackup(SampleRules(1), settings, BackupReason.Auto, "2.4.0");
        Assert.True(res.Success);
        Assert.True(File.Exists(res.FilePath));
        // Not written by Gimbo Wall: in a custom folder it is left alone instead of pushing ours out.
        Assert.True(File.Exists(future));
    }

    [Fact]
    public void ApplyRestoredPreferences_KeepsProtectionOn_AndIgnoresNetworkPaths()
    {
        var live = new AppSettings { FirewallEnabled = true, RunAtStartup = true, CustomSoundPath = @"C:\Sounds\ding.wav", BackupDirectory = _tempDir };
        var snapshot = new AppSettings
        {
            FirewallEnabled = false,
            RunAtStartup = false,
            CustomSoundPath = @"\\attacker\share\ding.wav",
            BackupDirectory = @"\\attacker\share\backups"
        };

        live.ApplyRestoredPreferences(snapshot);

        Assert.True(live.FirewallEnabled);
        Assert.True(live.RunAtStartup);
        Assert.Equal(@"C:\Sounds\ding.wav", live.CustomSoundPath);
        Assert.Equal(_tempDir, live.BackupDirectory);
    }

    [Theory]
    [InlineData(@"\\host\share\x.wav", true)]
    [InlineData(@"\\?\UNC\host\share\x.wav", true)]
    [InlineData(@"\??\UNC\host\share\x.wav", true)]
    [InlineData(@"//host/share/x.wav", true)]
    [InlineData(@"sounds\x.wav", true)]
    [InlineData(@"C:\Sounds\x.wav", false)]
    [InlineData("", false)]
    public void OnlyDriveRootedPathsAreTrustedFromABackup(string path, bool untrusted)
        => Assert.Equal(untrusted, AppSettings.IsUntrustedPath(path));

    [Fact]
    public void ApplyRestoredPreferences_NeverTakesOverDisabledOrUnknownValues()
    {
        var live = new AppSettings { FirewallMode = FirewallMode.Killswitch, BackupDirectory = _tempDir };
        live.ApplyRestoredPreferences(new AppSettings { FirewallMode = FirewallMode.Disabled, Theme = (AppTheme)9, NotificationPosition = (PopupPosition)42 });

        Assert.Equal(FirewallMode.Killswitch, live.FirewallMode);
        Assert.Equal(AppTheme.GimboWall, live.Theme);
        Assert.Equal(PopupPosition.BottomRight, live.NotificationPosition);
    }

    [Fact]
    public void LoadAndVerify_ABackupWithoutRulesHasNoRules()
    {
        const string payload = "{\"settings\":{\"Theme\":1}}";
        var hash = BackupService.ComputeCanonicalElementSha256(System.Text.Json.JsonDocument.Parse(payload).RootElement);
        var file = Path.Combine(_tempDir, "GimboWall-Backup-settings-only.json");
        File.WriteAllText(file, "{\"schemaVersion\":1,\"contentSha256\":\"" + hash + "\",\"payload\":" + payload + "}");

        var load = BackupService.LoadAndVerify(file);

        Assert.True(load.Success, load.ErrorKey);
        Assert.Null(load.Document!.Payload.Rules);
    }

    [Fact]
    public void BackupRestoreDialog_InitializesWithoutNullReference_WithPopulatedBackups()
    {
        var settings = new AppSettings { BackupDirectory = _tempDir };
        var res = BackupService.CreateBackup(SampleRules(2), settings, BackupReason.Manual, "2.4.0");
        Assert.True(res.Success);

        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                var dlg = new GimboWall.UI.Dialogs.BackupRestoreDialog(settings);
                dlg.Close();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(captured);
    }

    /// <summary>Every other test trusts its folder by override: a broken walk up to the nearest existing folder would refuse
    /// every new protected backup folder without a failing test.</summary>
    [Fact]
    public void ANotYetCreatedFolderUnderProgramFilesIsProtected()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "gw-test-" + Guid.NewGuid().ToString("N"), "sub");
        Assert.True(BackupService.IsProtectedFolder(path));
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }
}

