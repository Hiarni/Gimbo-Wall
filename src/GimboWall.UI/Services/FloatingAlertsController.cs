using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Popup;

namespace GimboWall.UI.Services;

/// <summary>
/// Coordinates pausing and resuming regular floating toast alerts across the tray menu,
/// main window bell indicator, notifications dialog, and settings view without
/// touching interactive firewall permission prompts or NotificationStore recording.
/// </summary>
internal static class FloatingAlertsController
{
    public static event Action? PauseStateChanged;

    public static bool IsPaused(DateTime? nowUtc = null)
        => App.Settings.IsFloatingAlertsPaused(nowUtc);

    public static string? GetPausedStatusLabel(AppSettings? settings, DateTime? nowUtc = null)
    {
        if (settings == null || !settings.IsFloatingAlertsPaused(nowUtc))
            return null;

        var label = settings.FloatingAlertsPausedPermanent ? Strings.T("FloatingAlertsPausedPermanently")
            : settings.GetFloatingAlertsPauseExpiryUtc() is DateTime expiryUtc ? Strings.T("FloatingAlertsPausedUntil", expiryUtc.ToLocalTime().ToString("t"))
            : null;
        return label is not null && settings.PausePromptsToo ? $"{label} · {Strings.T("PromptsPausedToo")}" : label;
    }

    public static string? GetPausedBannerDescription(AppSettings? settings, DateTime? nowUtc = null)
    {
        var status = GetPausedStatusLabel(settings, nowUtc);
        if (string.IsNullOrEmpty(status)) return null;
        return $"{status}. {Strings.T(settings!.PausePromptsToo ? "PromptsPausedBannerDesc" : "FloatingAlertsPausedBannerDesc")}";
    }

    public static void Pause(TimeSpan? duration)
    {
        App.Settings.SetFloatingAlertsPause(duration);
        App.Settings.Save();
        AppInfoToast.CloseAll();
        AutoBlockToast.CloseAll();
        PauseStateChanged?.Invoke();
    }

    /// <summary>"Prompts too" switched: the pause labels mention it, so they must refresh like on pause and resume.</summary>
    public static void NotifyPauseChanged() => PauseStateChanged?.Invoke();

    public static void Resume()
    {
        if (App.Settings.ClearFloatingAlertsPause())
        {
            App.Settings.Save();
        }
        PauseStateChanged?.Invoke();
    }
}

