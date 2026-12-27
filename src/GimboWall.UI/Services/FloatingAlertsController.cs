using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Popup;

namespace GimboWall.UI.Services;

/// <summary>Pauses and resumes floating toasts across tray menu, bell, notifications and settings, without touching permission prompts or NotificationStore recording.</summary>
internal static class FloatingAlertsController
{
    public static event Action? PauseStateChanged;

    public static string? GetPausedStatusLabel(AppSettings? settings, DateTime? nowUtc = null)
    {
        if (settings == null || !settings.IsFloatingAlertsPaused(nowUtc))
            return null;

        var label = settings.FloatingAlertsPausedPermanent ? Strings.T("FloatingAlertsPausedPermanently")
            : settings.GetFloatingAlertsPauseExpiryUtc() is DateTime expiryUtc ? Strings.T("FloatingAlertsPausedUntil", UntilText(expiryUtc.ToLocalTime(), (nowUtc ?? DateTime.UtcNow).ToLocalTime()))
            : null;
        return label is not null && settings.PausePromptsToo ? $"{label} · {Strings.T("PromptsPausedToo")}" : label;
    }

    /// <summary>With the weekday when the pause does not end today: "until 15:05" at 15:05 looked over already.</summary>
    internal static string UntilText(DateTime end, DateTime now)
    {
        var culture = Views.LogStats.UiCulture;
        var time = end.ToString("t", culture);
        return end.Date == now.Date ? time : $"{end.ToString("ddd", culture)} {time}";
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

