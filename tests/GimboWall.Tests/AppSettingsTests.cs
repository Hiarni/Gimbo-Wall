using System.Text.Json;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;

namespace GimboWall.Tests;

public class AppSettingsTests
{
    [Fact]
    public void TheFirewallModeIsStoredByName()
    {
        var settings = new AppSettings { FirewallMode = FirewallMode.Killswitch };
        var json = JsonSerializer.Serialize(settings);
        Assert.Contains("\"Killswitch\"", json);
    }

    [Fact]
    public void TheFirewallModeIsReadFromItsName()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"FirewallMode":"BlockAll"}""");
        Assert.NotNull(settings);
        Assert.Equal(FirewallMode.BlockAll, settings!.FirewallMode);
    }

    [Fact]
    public void TheFirewallModeIsReadFromItsNameIgnoringTheCase()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"FirewallMode":"killswitch"}""");
        Assert.NotNull(settings);
        Assert.Equal(FirewallMode.Killswitch, settings!.FirewallMode);
    }

    [Theory]
    [InlineData(0, FirewallMode.Disabled)]
    [InlineData(1, FirewallMode.BlockAll)]
    [InlineData(2, FirewallMode.Ask)]
    [InlineData(3, FirewallMode.Killswitch)]
    public void LegacyFilesWithTheNumericModeAreStillRead(int legacy, FirewallMode expected)
    {
        var json = "{\"FirewallMode\":" + legacy + "}";
        var settings = JsonSerializer.Deserialize<AppSettings>(json);
        Assert.NotNull(settings);
        Assert.Equal(expected, settings!.FirewallMode);
    }

    [Fact]
    public void AnUnknownModeFallsBackToAsk()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"FirewallMode":"NotAMode"}""");
        Assert.NotNull(settings);
        Assert.Equal(FirewallMode.Ask, settings!.FirewallMode);
    }

    [Fact]
    public void TheDefaultModeIsAsk()
    {
        Assert.Equal(FirewallMode.Ask, new AppSettings().FirewallMode);
    }

    [Fact]
    public void UnansweredPromptsAreNotBlockedByDefault()
    {
        Assert.False(new AppSettings().PopupAutoBlockEnabled);
    }

    [Fact]
    public void LegacySettingsDisableAutoBlockOnce()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"PopupAutoBlockEnabled":true}""");
        Assert.NotNull(settings);
        Assert.True(settings!.PopupAutoBlockEnabled);

        Assert.True(AppSettings.ApplyManualBlockDefault(settings));
        Assert.False(settings.PopupAutoBlockEnabled);
        Assert.True(settings.ManualBlockDefaultApplied);

        Assert.False(AppSettings.ApplyManualBlockDefault(settings));
        Assert.False(settings.PopupAutoBlockEnabled);
    }

    [Theory]
    [InlineData(true, Lang.De)]
    [InlineData(false, Lang.En)]
    public void OldEnglishFallbackSwitchesToGermanOnceOnGermanWindows(bool systemIsGerman, Lang expected)
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Language":1}""")!;
        Assert.Equal(Lang.En, settings.Language);

        Assert.True(AppSettings.ApplyGermanDefault(settings, systemIsGerman));
        Assert.Equal(expected, settings.Language);

        settings.Language = Lang.En;
        Assert.False(AppSettings.ApplyGermanDefault(settings, systemIsGerman));
        Assert.Equal(Lang.En, settings.Language);
    }

    [Fact]
    public void ASavedAutoBlockChoiceIsRespected()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"PopupAutoBlockEnabled":true,"ManualBlockDefaultApplied":true}""");
        Assert.NotNull(settings);
        Assert.False(AppSettings.ApplyManualBlockDefault(settings!));
        Assert.True(settings!.PopupAutoBlockEnabled);
    }

    [Theory]
    [InlineData(0, 0)]       // no limit stays no limit
    [InlineData(-5, 0)]
    [InlineData(5, 15)]
    [InlineData(300, 300)]
    [InlineData(99999, 3600)]
    public void APromptTimeoutKeepsNoLimitAndOtherwiseStaysInRange(int stored, int expected)
    {
        Assert.Equal(expected, AppSettings.NormalizePromptTimeout(stored));
    }

    [Fact]
    public void ARestoreKeepsToneTimeoutAndReminder()
    {
        var live = new AppSettings();
        var snapshot = JsonSerializer.Deserialize<AppSettings>("""{"PromptSound":"kalimba","PopupAutoBlockSeconds":0,"PromptReminderMinutes":15}""")!;
        live.ApplyRestoredPreferences(snapshot);
        Assert.Equal("kalimba", live.PromptSound);
        Assert.Equal(0, live.PopupAutoBlockSeconds);
        Assert.Equal(15, live.PromptReminderMinutes);
    }

    [Fact]
    public void ARestoreMayCloseTheWindowsServiceOpeningsButNeverOpenThem()
    {
        var off = new AppSettings { AllowWindowsUpdate = false, AllowMicrosoftAccount = false };
        off.ApplyRestoredPreferences(JsonSerializer.Deserialize<AppSettings>("{}")!); // a backup from before 2.1.3
        Assert.False(off.AllowWindowsUpdate);
        Assert.False(off.AllowMicrosoftAccount);

        var on = new AppSettings();
        on.ApplyRestoredPreferences(new AppSettings { AllowWindowsUpdate = false, AllowMicrosoftAccount = false });
        Assert.False(on.AllowWindowsUpdate);
        Assert.False(on.AllowMicrosoftAccount);
    }

    /// <summary>Restoring a backup made with 3 copies while 7 were set let the next automatic backup delete 4 older ones.</summary>
    [Fact]
    public void ARestoreMayRaiseTheNumberOfBackupsButNeverLowerIt()
    {
        var live = new AppSettings { BackupRetentionCount = 7 };
        live.ApplyRestoredPreferences(new AppSettings { BackupRetentionCount = 3 });
        Assert.Equal(7, live.BackupRetentionCount);

        live.BackupRetentionCount = 2;
        live.ApplyRestoredPreferences(new AppSettings { BackupRetentionCount = 5 });
        Assert.Equal(5, live.BackupRetentionCount);
    }

    /// <summary>The app reads another folder's permissions off the UI thread and passes the result: a restore read them on
    /// it, and a mapped or sleeping drive froze the window until its timeout.</summary>
    [Fact]
    public void ARestoreTakesTheFolderCheckItIsGiven()
    {
        var asked = new List<string>();
        var live = new AppSettings();
        live.ApplyRestoredPreferences(new AppSettings { BackupDirectory = @" Z:\Backups " }, p => { asked.Add(p); return true; });
        Assert.Equal(@"Z:\Backups", live.BackupDirectory);
        Assert.Equal([@"Z:\Backups"], asked);

        live.ApplyRestoredPreferences(new AppSettings { BackupDirectory = @"Y:\Other" }, _ => false);
        Assert.Equal(@"Z:\Backups", live.BackupDirectory);
        // The same folder and an untrusted one are never checked.
        live.ApplyRestoredPreferences(new AppSettings { BackupDirectory = @"z:\backups" }, _ => throw new InvalidOperationException());
        live.ApplyRestoredPreferences(new AppSettings { BackupDirectory = @"\\server\share" }, _ => throw new InvalidOperationException());
        Assert.Equal(@"Z:\Backups", live.BackupDirectory);
    }

    /// <summary>An unreadable settings file is kept as a copy before the defaults (and the next save) replace it.</summary>
    [Fact]
    public void LoadKeepsAnUnreadableFileAndCleansOutOfRangeValues()
    {
        var dir = Directory.CreateTempSubdirectory("gw-settings-").FullName;
        var path = Path.Combine(dir, "settings.json");
        try
        {
            AppSettings.PathOverride = path;

            File.WriteAllText(path, "{not json");
            var fallback = AppSettings.Load();
            Assert.Equal(AppTheme.GimboWall, fallback.Theme);
            Assert.Single(Directory.GetFiles(dir, "settings.json.corrupt-*"));

            File.WriteAllText(path, "{\"Theme\":9,\"UiScale\":7}");
            var loaded = AppSettings.Load();
            Assert.Equal(AppTheme.GimboWall, loaded.Theme);
            Assert.Equal(1.0, loaded.UiScale);
        }
        finally
        {
            AppSettings.PathOverride = null;
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>A scanner held the file at logon: the defaults were saved over it at once, every setting was gone.</summary>
    [Fact]
    public void AFileThatCannotBeReadIsNotOverwrittenWithDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        const string Saved = "{\"FirewallMode\":\"Killswitch\",\"PromptReminderMinutes\":99999}";
        try
        {
            AppSettings.PathOverride = path;
            File.WriteAllText(path, Saved);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var held = AppSettings.Load();
                Assert.True(held.LoadFailed);
                Assert.False(held.TrySave());
            }
            Assert.Equal(Saved, File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(dir, "settings.json.corrupt-*"));

            var loaded = AppSettings.Load();
            Assert.False(loaded.LoadFailed);
            Assert.Equal(FirewallMode.Killswitch, loaded.FirewallMode);
            // Over about 35,000 minutes the reminder timer overflowed and "Not now" crashed the app.
            Assert.Equal(1440, loaded.PromptReminderMinutes);
        }
        finally
        {
            AppSettings.PathOverride = null;
            Directory.Delete(dir, recursive: true);
        }
    }
}
