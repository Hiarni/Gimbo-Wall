using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GimboWall.Common.I18n;
using GimboWall.Common.IO;

namespace GimboWall.Common.Settings;

public enum AppTheme { GimboWall, Gray, Light, Warm }

public enum PopupPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    Left,
    Right,
    BottomLeft,
    BottomCenter,
    BottomRight
}

public enum BackupFrequency { OnChange, Daily, Weekly }

public enum NotificationSortBy { Date, Type, Apps }

public sealed class AppSettings
{
    public Lang Language { get; set; } = Lang.En;
    public AppTheme Theme { get; set; } = AppTheme.GimboWall;

    /// <summary>Text size of all windows, as a factor from 1.0 to 1.5 in steps of 0.05.</summary>
    public double UiScale { get; set; } = 1.0;
    public bool FirewallEnabled { get; set; } = true;

    /// <summary>The file exists but could not be read (held open by a scanner or backup, no access): these are defaults that
    /// must not be saved over it, or every setting is gone for good.</summary>
    [JsonIgnore]
    public bool LoadFailed { get; private set; }

    [JsonConverter(typeof(FirewallModeConverter))]
    public Models.FirewallMode FirewallMode { get; set; } = Models.FirewallMode.Ask;
    public PopupPosition NotificationPosition { get; set; } = PopupPosition.BottomRight;
    public int NotificationMonitor { get; set; } = -1; // -1 = Active monitor under cursor
    public bool AutoCheckForUpdates { get; set; } = true;
    /// <summary>Windows Update, Store and BITS may reach the web while protection is on.</summary>
    public bool AllowWindowsUpdate { get; set; } = true;
    /// <summary>Microsoft account sign-in and app notifications may reach the web while protection is on.</summary>
    public bool AllowMicrosoftAccount { get; set; } = true;
    public string? SkippedUpdateVersion { get; set; }
    /// <summary>Version for which Windows was last asked to reload program icons.</summary>
    public string? IconsRefreshedFor { get; set; }
    public bool RunAtStartup { get; set; } = true;
    public bool StartMinimized { get; set; } = true;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool PlaySoundOnPrompt { get; set; } = true;

    /// <summary>System-wide hotkey for the main window; empty disables it.</summary>
    public string GlobalHotkey { get; set; } = "Alt+Shift+W";

    /// <summary>System-wide hotkey for the traffic widget; empty disables it.</summary>
    public string WidgetHotkey { get; set; } = "Alt+Shift+F2";
    public string? CustomSoundPath { get; set; } = null;
    /// <summary>Built-in prompt tone; a set CustomSoundPath plays instead.</summary>
    public string PromptSound { get; set; } = "marimba";
    public bool PopupAutoBlockEnabled { get; set; } = false;
    /// <summary>How long a prompt waits for an answer; 0 = it waits until the user decides.</summary>
    public int PopupAutoBlockSeconds { get; set; } = 300;
    /// <summary>Minutes after which a prompt closed without a decision is shown again; 0 = only on the next connection attempt.</summary>
    public int PromptReminderMinutes { get; set; } = 0;

    /// <summary>Restores keep 0 (no limit) and otherwise the range the prompt can count down.</summary>
    public static int NormalizePromptTimeout(int seconds) => seconds <= 0 ? 0 : Math.Clamp(seconds, 15, 3600);

    /// <summary>Old installs auto-blocked unanswered prompts; lets the upgrade turn that off once without undoing a later choice.</summary>
    public bool ManualBlockDefaultApplied { get; set; } = false;
    /// <summary>Before 1.1.0 German Windows fell back to English; switch those installs once.</summary>
    public bool GermanDefaultApplied { get; set; } = false;
    public bool ToastAppInfoEnabled { get; set; } = true;
    public bool ToastInternetEventsEnabled { get; set; } = true;
    public bool ToastProtectionEventsEnabled { get; set; } = true;
    public bool ToastAutoBlockEnabled { get; set; } = true;
    /// <summary>Warns when a program sends more than this many GB to the internet in one day; 0 = never.</summary>
    public int UploadAlertGb { get; set; } = 0;
    public bool FloatingAlertsPausedPermanent { get; set; } = false;
    public DateTime? FloatingAlertsPausedUntilUtc { get; set; } = null;
    /// <summary>Quiet mode: the tray pause also holds back permission prompts; new programs stay blocked and wait in Notifications.</summary>
    public bool PausePromptsToo { get; set; } = false;

    public bool ArePromptsPaused(DateTime? nowUtc = null) => PausePromptsToo && IsFloatingAlertsPaused(nowUtc);

    /// <summary>Normalizes the stored pause expiry to UTC.</summary>
    public DateTime? GetFloatingAlertsPauseExpiryUtc()
    {
        if (FloatingAlertsPausedUntilUtc is not DateTime until) return null;
        return until.Kind switch
        {
            DateTimeKind.Utc => until,
            DateTimeKind.Unspecified => DateTime.SpecifyKind(until, DateTimeKind.Utc),
            _ => until.ToUniversalTime()
        };
    }

    /// <summary>Regular toasts pause, permission prompts only with <see cref="PausePromptsToo"/>, the Notifications panel never.</summary>
    public bool IsFloatingAlertsPaused(DateTime? nowUtc = null)
    {
        if (FloatingAlertsPausedPermanent) return true;
        var expiry = GetFloatingAlertsPauseExpiryUtc();
        return expiry is DateTime untilUtc && untilUtc > (nowUtc ?? DateTime.UtcNow);
    }

    /// <summary>Leaves the per-category toast preferences untouched.</summary>
    public void SetFloatingAlertsPause(TimeSpan? duration, DateTime? nowUtc = null)
    {
        if (duration is { } span && span > TimeSpan.Zero)
        {
            FloatingAlertsPausedUntilUtc = (nowUtc ?? DateTime.UtcNow) + span;
            FloatingAlertsPausedPermanent = false;
        }
        else
        {
            FloatingAlertsPausedUntilUtc = null;
            FloatingAlertsPausedPermanent = true;
        }
    }

    public bool ClearFloatingAlertsPause()
    {
        if (!FloatingAlertsPausedPermanent && FloatingAlertsPausedUntilUtc == null)
            return false;

        FloatingAlertsPausedPermanent = false;
        FloatingAlertsPausedUntilUtc = null;
        return true;
    }

    /// <summary>Critical safety alerts pass <paramref name="bypassPause"/> so they are never suppressed.</summary>
    public static bool ShouldSuppressRegularFloatingAlert(AppSettings? settings, bool bypassPause = false, DateTime? nowUtc = null)
        => !bypassPause && settings?.IsFloatingAlertsPaused(nowUtc) == true;
    public bool AllowedRulesExpanded { get; set; } = true;
    public bool BlockedRulesExpanded { get; set; } = true;
    public List<string> RecentSearches { get; set; } = new();

    public void AddRecentSearch(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;
        var trimmed = query.Trim();
        RecentSearches.RemoveAll(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
        RecentSearches.Insert(0, trimmed);
        if (RecentSearches.Count > 3)
        {
            RecentSearches.RemoveRange(3, RecentSearches.Count - 3);
        }
        Save();
    }

    public void ClearRecentSearches()
    {
        RecentSearches.Clear();
        Save();
    }
    public bool MainWindowBoundsSaved { get; set; } = false;
    public string MainWindowMonitor { get; set; } = "";

    public bool TrafficWidgetVisible { get; set; } = false;
    public bool TrafficWidgetAlwaysOnTop { get; set; } = true;
    public bool TrafficWidgetCompactMode { get; set; } = false;
    public bool TrafficWidgetShowGraph { get; set; } = true;
    public bool TrafficWidgetShowSession { get; set; } = true;
    public bool TrafficWidgetBoundsSaved { get; set; } = false;
    public double TrafficWidgetLeft { get; set; }
    public double TrafficWidgetTop { get; set; }
    /// <summary>Left/Top are screen pixels: DIPs depend on the monitor's scaling, and the widget opens on the primary's first.</summary>
    public bool TrafficWidgetInPixels { get; set; }
    public double MainWindowLeft { get; set; }
    public double MainWindowTop { get; set; }
    /// <summary>Left/Top are screen pixels, like the widget's: the window opens on the primary monitor, whose scaling would misread DIPs.</summary>
    public bool MainWindowInPixels { get; set; }
    public double MainWindowWidth { get; set; }
    public double MainWindowHeight { get; set; }
    public bool MainWindowMaximized { get; set; }

    /// <summary>The policy could not be restored on close; the next start warns, as the PC may be left offline.</summary>
    public bool PolicyRestoreFailed { get; set; }

    public const int MinBackupRetention = 1;
    public const int MaxBackupRetention = 7;
    public const int DefaultBackupRetention = 3;

    private int _backupRetentionCount = DefaultBackupRetention;

    public bool AutoBackupEnabled { get; set; } = true;
    public BackupFrequency AutoBackupFrequency { get; set; } = BackupFrequency.Daily;

    public int BackupRetentionCount
    {
        get => _backupRetentionCount;
        set => _backupRetentionCount = Math.Clamp(value, MinBackupRetention, MaxBackupRetention);
    }

    public string BackupDirectory { get; set; } = "";
    public DateTime? LastAutoBackupUtc { get; set; } = null;
    public string? LastAutoBackupHash { get; set; } = null;

    /// <summary>Removes the rules of uninstalled programs once a day (Settings › System › Clean up).</summary>
    public bool AutoCleanupEnabled { get; set; }
    public DateTime? LastCleanupUtc { get; set; }
    public int LastCleanupRemoved { get; set; }

    /// <summary>Adapter pinned for traffic speed; empty = automatic primary adapter.</summary>
    public string PreferredNetworkAdapterId { get; set; } = "";
    public string PreferredNetworkAdapterName { get; set; } = "";
    public NotificationSortBy NotificationsSortBy { get; set; } = NotificationSortBy.Date;

    public static event Action? Saved;

    internal static string? PathOverride { get; set; }
    private static string Path => PathOverride ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "settings.json");

    /// <summary>Default settings, keeping what a reset must not touch: language, mode, the Windows service switches, the backup folder and count.</summary>
    public static AppSettings DefaultsKeeping(AppSettings current) => new()
    {
        Language = current.Language,
        FirewallMode = current.FirewallMode,
        AllowWindowsUpdate = current.AllowWindowsUpdate,
        AllowMicrosoftAccount = current.AllowMicrosoftAccount,
        BackupDirectory = current.BackupDirectory,
        // Fewer copies would let the next automatic backup delete older ones.
        BackupRetentionCount = current.BackupRetentionCount,
    };

    /// <param name="isProtectedFolder">Checks another backup folder; the app passes a result it computed off the UI thread.</param>
    public void ApplyRestoredPreferences(AppSettings restored, Func<string, bool>? isProtectedFolder = null)
    {
        Language = restored.Language;
        Theme = restored.Theme;
        UiScale = restored.UiScale;
        // FirewallEnabled is left alone and "Disabled" is not taken over: a restore must never switch protection off silently.
        if (restored.FirewallMode is Models.FirewallMode.Ask or Models.FirewallMode.BlockAll or Models.FirewallMode.Killswitch)
            FirewallMode = restored.FirewallMode;
        NotificationPosition = restored.NotificationPosition;
        NotificationMonitor = restored.NotificationMonitor;
        AutoCheckForUpdates = restored.AutoCheckForUpdates;
        // A backup may close these openings, never open them: one from before 2.1.3 reads as "on".
        if (!restored.AllowWindowsUpdate) AllowWindowsUpdate = false;
        if (!restored.AllowMicrosoftAccount) AllowMicrosoftAccount = false;
        // Like FirewallEnabled: a backup may switch autostart on, never off (protection would be gone after the next logon).
        if (restored.RunAtStartup) RunAtStartup = true;
        StartMinimized = restored.StartMinimized;
        MinimizeToTrayOnClose = restored.MinimizeToTrayOnClose;
        PlaySoundOnPrompt = restored.PlaySoundOnPrompt;
        GlobalHotkey = restored.GlobalHotkey?.Trim() ?? "";
        WidgetHotkey = restored.WidgetHotkey?.Trim() ?? "";
        // Only plain local paths: merely touching a network or device path makes this elevated process authenticate against that host.
        if (!IsUntrustedPath(restored.CustomSoundPath)) CustomSoundPath = restored.CustomSoundPath;
        PopupAutoBlockEnabled = restored.PopupAutoBlockEnabled;
        PromptSound = restored.PromptSound ?? "marimba";
        PopupAutoBlockSeconds = NormalizePromptTimeout(restored.PopupAutoBlockSeconds);
        PromptReminderMinutes = Math.Clamp(restored.PromptReminderMinutes, 0, 1440);
        ToastAppInfoEnabled = restored.ToastAppInfoEnabled;
        ToastInternetEventsEnabled = restored.ToastInternetEventsEnabled;
        ToastProtectionEventsEnabled = restored.ToastProtectionEventsEnabled;
        ToastAutoBlockEnabled = restored.ToastAutoBlockEnabled;
        UploadAlertGb = restored.UploadAlertGb;
        AllowedRulesExpanded = restored.AllowedRulesExpanded;
        BlockedRulesExpanded = restored.BlockedRulesExpanded;
        TrafficWidgetAlwaysOnTop = restored.TrafficWidgetAlwaysOnTop;
        TrafficWidgetCompactMode = restored.TrafficWidgetCompactMode;
        TrafficWidgetShowGraph = restored.TrafficWidgetShowGraph;
        TrafficWidgetShowSession = restored.TrafficWidgetShowSession;
        AutoBackupEnabled = restored.AutoBackupEnabled;
        AutoBackupFrequency = restored.AutoBackupFrequency;
        // Raised, never lowered: fewer copies would let the next automatic backup delete the older ones restored from.
        BackupRetentionCount = Math.Max(BackupRetentionCount, restored.BackupRetentionCount);
        AutoCleanupEnabled = restored.AutoCleanupEnabled;
        PreferredNetworkAdapterId = restored.PreferredNetworkAdapterId ?? "";
        PreferredNetworkAdapterName = restored.PreferredNetworkAdapterName ?? "";
        NotificationsSortBy = restored.NotificationsSortBy;

        // Keep the current folder if the restored one is missing or other accounts could change it.
        if (IsUntrustedPath(restored.BackupDirectory))
        {
        }
        else if (!string.IsNullOrWhiteSpace(restored.BackupDirectory))
        {
            // The same folder needs no check (every reset): on an unreachable drive it waits for the network timeout.
            if (string.Equals(restored.BackupDirectory.Trim(), BackupDirectory?.Trim(), StringComparison.OrdinalIgnoreCase)) { }
            else if ((isProtectedFolder ?? Backups.BackupService.IsProtectedFolder)(restored.BackupDirectory.Trim()))
            {
                BackupDirectory = restored.BackupDirectory.Trim();
            }
        }
        else
        {
            BackupDirectory = "";
        }
        Sanitize();
    }

    /// <summary>Anything but empty or drive-rooted: UNC, device (\\?\, \??\UNC\…) and relative paths.</summary>
    public static bool IsUntrustedPath(string? path)
    {
        var p = path?.Trim().Replace('/', '\\');
        if (string.IsNullOrEmpty(p)) return false;
        return !(p.Length >= 3 && char.IsAsciiLetter(p[0]) && p[1] == ':' && p[2] == '\\');
    }

    /// <summary>Values a newer version, a downgrade or an edited file can leave out of range.</summary>
    internal void Sanitize()
    {
        if (!Enum.IsDefined(Language)) Language = Lang.En;
        if (!Enum.IsDefined(Theme)) Theme = AppTheme.GimboWall;
        UiScale = UiScale is >= 1.0 and <= 1.5 ? Math.Round(UiScale * 20) / 20 : 1.0;
        if (!Enum.IsDefined(FirewallMode)) FirewallMode = Models.FirewallMode.Ask;
        if (!Enum.IsDefined(NotificationPosition)) NotificationPosition = PopupPosition.BottomRight;
        if (!Enum.IsDefined(AutoBackupFrequency)) AutoBackupFrequency = BackupFrequency.Daily;
        if (!Enum.IsDefined(NotificationsSortBy)) NotificationsSortBy = NotificationSortBy.Date;
        // A huge value overflowed the reminder timer and crashed the app on "Not now"; a restore clamps it the same way.
        PromptReminderMinutes = Math.Clamp(PromptReminderMinutes, 0, 1440);
        UploadAlertGb = Math.Clamp(UploadAlertGb, 0, 1000);
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(Path))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(AtomicFile.ReadAllTextRetrying(Path)) ?? new AppSettings();
                loaded.Sanitize();
                // The service runs as SYSTEM, whose UI language says nothing about the user's.
                var german = Environment.UserInteractive && ApplyGermanDefault(loaded, SystemIsGerman);
                if (ApplyManualBlockDefault(loaded) | german)
                    loaded.Save();
                return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"AppSettings: settings in use or not readable, defaults until the next load: {ex.Message}");
            return Defaults(loadFailed: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppSettings: could not read settings, using defaults: {ex.Message}");
            AtomicFile.PreserveUnreadable(Path);
        }

        return Defaults(loadFailed: false);
    }

    private static AppSettings Defaults(bool loadFailed)
    {
        var s = new AppSettings { LoadFailed = loadFailed };
        s.ManualBlockDefaultApplied = true;
        s.GermanDefaultApplied = true;
        s.Language = SystemIsGerman ? Lang.De : Lang.En;
        return s;
    }

    private static bool SystemIsGerman =>
        System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";

    internal static bool ApplyGermanDefault(AppSettings settings, bool systemIsGerman)
    {
        if (settings.GermanDefaultApplied) return false;
        if (systemIsGerman) settings.Language = Lang.De;
        settings.GermanDefaultApplied = true;
        return true;
    }

    /// <summary>A file without the marker counts as an install from before unanswered prompts stopped blocking.</summary>
    internal static bool ApplyManualBlockDefault(AppSettings settings)
    {
        if (settings.ManualBlockDefaultApplied) return false;
        settings.PopupAutoBlockEnabled = false;
        settings.ManualBlockDefaultApplied = true;
        return true;
    }

    public void Save() => TrySave();

    public bool TrySave()
    {
        if (LoadFailed)
        {
            Debug.WriteLine("AppSettings: not saved, the settings file could not be read and would be overwritten with defaults.");
            return false;
        }
        try
        {
            AtomicFile.WriteAllText(Path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppSettings: could not save settings: {ex.Message}");
            return false;
        }

        try { Saved?.Invoke(); }
        catch (Exception ex) { Debug.WriteLine($"AppSettings: settings saved but subscriber failed: {ex.Message}"); }
        return true;
    }
}
