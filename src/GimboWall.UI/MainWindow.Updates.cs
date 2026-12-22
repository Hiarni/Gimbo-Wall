using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using Forms = System.Windows.Forms;

namespace GimboWall.UI;

public partial class MainWindow
{
    private readonly CancellationTokenSource _updateLifetime = new();
    private Task<UpdateCheckResult>? _updateCheck;
    private bool _hasCheckedUpdates;
    private System.Windows.Threading.DispatcherTimer? _dailyUpdateCheck;
    private bool _manualUpdateRequested;
    private bool _updatesClosed;
    private UpdateCheckResult? _activeUpdateResult;
    private UpdateNoticeWindow? _updateNotice;
    private UpdatePhase _updatePhase;
    private CancellationTokenSource? _updateDownload;
    private UpdateDownloadProgress _updateProgress;
    private string? _updateError;
    private string? _verifiedPackage;
    private bool _installRequested;

    internal async void CheckForUpdatesOnStartup()
    {
        _ = Task.Run(UpdateService.PurgeOldDownloads);
        _notifications.PurgeObsoleteUpdateNotifications(UpdateService.GetCurrentVersion());
        if (Version.TryParse(App.Settings.SkippedUpdateVersion, out var skipped))
            _notifications.PurgeObsoleteUpdateNotifications(skipped);
        if (_svc.IsMasterOn)
            _notifications.PurgeObsoleteProtectionOffNotifications();

        // Weeks in the tray would otherwise never see a fix released after the start.
        _dailyUpdateCheck ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromHours(24),
            System.Windows.Threading.DispatcherPriority.Background, async (_, _) => await CheckDailyAsync(), Dispatcher);

        if (_hasCheckedUpdates || !App.Settings.AutoCheckForUpdates) return;
        _hasCheckedUpdates = true;
        try
        {
            await Task.Delay(3000, _updateLifetime.Token);
            if (_manualUpdateRequested || !App.Settings.AutoCheckForUpdates) return;
            var result = await GetUpdateResultAsync();
            if (_updatesClosed || _manualUpdateRequested || !App.Settings.AutoCheckForUpdates) return;

            RecordUpdateResult(result, manual: false);
            ShowBackgroundCheckResult(result);
            if (_activeUpdateResult is not null && !AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings))
                ShowUpdateNotice(activate: false);
        }
        catch (OperationCanceledException) when (_updatesClosed) { }
    }

    private async Task CheckDailyAsync()
    {
        // Also with a package ready: a newer release replaces it (RecordUpdateResult).
        if (_updatesClosed || !App.Settings.AutoCheckForUpdates || _updatePhase == UpdatePhase.Downloading) return;
        var known = _activeUpdateResult?.LatestVersion;
        var result = await GetUpdateResultAsync();
        if (_updatesClosed || !App.Settings.AutoCheckForUpdates) return;

        RecordUpdateResult(result, manual: false);
        ShowBackgroundCheckResult(result);
        // Only for a newer release than the one offered already: a closed notice does not come back every day.
        if (_activeUpdateResult?.LatestVersion is { } latest && latest != known && !AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings))
            ShowUpdateNotice(activate: false);
    }

    private void ShowBackgroundCheckResult(UpdateCheckResult result)
    {
        SettingsTabContent.ApplyUpdateResult(result);
        AboutTabContent.RefreshCheckResult(result);
        // A failed check (no network yet at logon) tries again within the hour instead of the next day.
        if (_dailyUpdateCheck != null) _dailyUpdateCheck.Interval = TimeSpan.FromHours(result.IsCheckError ? 1 : 24);
    }

    private async Task<UpdateCheckResult> GetUpdateResultAsync()
    {
        if (_updatesClosed) return UpdateService.CheckFailed("UpdateCheckConnectionError");
        var check = _updateCheck ??= UpdateService.CheckForUpdatesAsync(_updateLifetime.Token);
        try
        {
            return await check;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not check for updates: {ex}");
            return UpdateService.CheckFailed("UpdateCheckConnectionError");
        }
        finally
        {
            if (ReferenceEquals(_updateCheck, check)) _updateCheck = null;
        }
    }

    private async Task<UpdateCheckResult> CheckForUpdateFromAboutAsync()
    {
        _manualUpdateRequested = true;
        var result = await GetUpdateResultAsync();
        if (_updatesClosed) return result;

        RecordUpdateResult(result, manual: true);
        // Settings and About show the same result, whichever of the two asked.
        SettingsTabContent.ApplyUpdateResult(result);
        AboutTabContent.ApplyCheckResult(result);
        if (result.IsUpdateAvailable || _updatePhase != UpdatePhase.Available)
            TryOpenPendingUpdate();
        return result;
    }

    /// <summary>A newer release replaces a package downloaded but not yet installed: only the newest release stays on GitHub.</summary>
    internal static bool SupersedesReadyPackage(UpdatePhase phase, Version? ready, Version? latest, bool installing) =>
        phase == UpdatePhase.Ready && !installing && ready is not null && latest > ready;

    private void RecordUpdateResult(UpdateCheckResult result, bool manual)
    {
        if (result.IsCheckError) return;
        if (SupersedesReadyPackage(_updatePhase, _activeUpdateResult?.LatestVersion, result.LatestVersion, _installRequested))
        {
            _verifiedPackage = null;
            _updatePhase = UpdatePhase.Available;
        }
        if (_updatePhase != UpdatePhase.Available) return;
        bool skipped = result.LatestVersion is { } latest &&
            latest.ToString() == App.Settings.SkippedUpdateVersion;
        if (!result.IsUpdateAvailable)
        {
            ClearPendingUpdate();
            _notifications.RemoveRelated(AppNotificationKind.UpdateAvailable, null);
            return;
        }

        if (skipped && !manual) return;

        if (_activeUpdateResult?.LatestVersion != result.LatestVersion)
            _updateError = null;
        _activeUpdateResult = result;
        if (!skipped && !_notifications.All.Any(n => n.Kind == AppNotificationKind.UpdateAvailable &&
            string.Equals(n.Detail, result.LatestVersionLabel, StringComparison.OrdinalIgnoreCase)))
            _notifications.Add(AppNotificationKind.UpdateAvailable, detail: result.LatestVersionLabel);
        UpdateAvailableButtonState();
        RenderUpdateNotice();
    }

    private bool TryOpenPendingUpdate()
    {
        if (_activeUpdateResult is null || _updatesClosed) return false;
        _notifications.MarkRelatedRead(AppNotificationKind.UpdateAvailable, null);
        ShowUpdateNotice(activate: true);
        return true;
    }

    private async void OpenUpdateFromNotification()
    {
        if (TryOpenPendingUpdate()) return;
        _manualUpdateRequested = true;
        var result = await GetUpdateResultAsync();
        if (_updatesClosed) return;

        RecordUpdateResult(result, manual: true);
        if (TryOpenPendingUpdate()) return;
        OpenAbout();
        AboutTabContent.ApplyCheckResult(result);
    }

    // A notice the prompts closed or kept from showing comes back once they are answered.
    private bool _updateNoticeHeld;

    /// <summary>It sits in the corner the prompts use: the second click of a double click on a card would hit its "Restart".</summary>
    internal void HoldUpdateNoticeForPrompts()
    {
        if (_updateNotice is null) return;
        _updateNotice.Close();
        _updateNoticeHeld = true;
    }

    /// <summary>Not at once: it would open where the last card's "Allow" was, and the second click of a double click would
    /// hit its "Restart". A prompt arriving meanwhile holds it again.</summary>
    internal void ShowHeldUpdateNotice()
    {
        if (!_updateNoticeHeld) return;
        var timer = new DispatcherTimer { Interval = PopupWindowHelper.AllowClickDelay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!_updateNoticeHeld || AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings)) return;
            _updateNoticeHeld = false;
            ShowUpdateNotice(activate: false);
        };
        timer.Start();
    }

    private void ShowUpdateNotice(bool activate)
    {
        if (_updatesClosed || _activeUpdateResult is null) return;
        if (!activate && PopupWindowHelper.HasOpenPermissionPopup())
        {
            _updateNoticeHeld = true;
            return;
        }
        _updateNoticeHeld = false;

        if (_updateNotice is null)
        {
            var notice = new UpdateNoticeWindow();
            notice.Closed += (_, _) => _updateNotice = null;
            notice.OpenReleaseRequested += OpenUpdateRelease;
            notice.SkipRequested += SkipPendingUpdate;
            notice.CancelDownloadRequested += CancelUpdateDownload;
            notice.PrimaryRequested += RunUpdateActionAsync;
            _updateNotice = notice;
        }

        RenderUpdateNotice();
        var screen = activate && IsVisible && WindowState != WindowState.Minimized
            ? Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle)
            : Forms.Screen.FromPoint(Forms.Cursor.Position);
        var screens = PopupWindowHelper.GetSortedScreens();
        int selectedMonitor = App.Settings.NotificationMonitor;
        int monitor = !activate && selectedMonitor >= 0 && selectedMonitor < screens.Length
            ? selectedMonitor : Array.FindIndex(screens, candidate => candidate.DeviceName == screen.DeviceName);
        _updateNotice.Present(monitor, App.Settings.NotificationPosition, activate);
    }

    private void RenderUpdateNotice()
    {
        if (_activeUpdateResult is { } result)
            _updateNotice?.Render(result, _updatePhase, _updateProgress,
                _updateDownload?.IsCancellationRequested == true, _installRequested, _updateError);
    }

    private void OpenUpdateRelease()
    {
        if (_activeUpdateResult is not { } result || !UpdateService.IsGitHubUrl(result.ReleaseUrl)) return;
        if (ShellOpen.Url(result.ReleaseUrl)) return;
        _updateError = "UpdateOpenReleaseFailed";
        RenderUpdateNotice();
    }

    private void SkipPendingUpdate()
    {
        if (_updatePhase != UpdatePhase.Available || _activeUpdateResult?.LatestVersion is not { } version) return;
        var previous = App.Settings.SkippedUpdateVersion;
        App.Settings.SkippedUpdateVersion = version.ToString();
        if (!App.Settings.TrySave())
        {
            App.Settings.SkippedUpdateVersion = previous;
            _updateError = "UpdateSkipFailed";
            RenderUpdateNotice();
            return;
        }

        _notifications.PurgeObsoleteUpdateNotifications(version);
        ClearPendingUpdate();
    }

    private void ClearPendingUpdate()
    {
        _activeUpdateResult = null;
        _updateError = null;
        _updateNotice?.Close();
        UpdateAvailableButtonState();
    }

    private Task RunUpdateActionAsync() => _updatePhase switch
    {
        UpdatePhase.Available => DownloadPendingUpdateAsync(),
        UpdatePhase.Ready => InstallPendingUpdateAsync(),
        _ => Task.CompletedTask
    };

    private async Task DownloadPendingUpdateAsync()
    {
        if (_activeUpdateResult is not { PackageError: null } release || _updateDownload is not null) return;
        using var download = CancellationTokenSource.CreateLinkedTokenSource(_updateLifetime.Token);
        _updateDownload = download;
        _updatePhase = UpdatePhase.Downloading;
        _updateProgress = default;
        _updateError = null;
        RenderUpdateNotice();
        var progress = new Progress<UpdateDownloadProgress>(value =>
        {
            if (!ReferenceEquals(_updateDownload, download) || download.IsCancellationRequested) return;
            _updateProgress = value;
            _updateNotice?.RenderProgress(value);
        });

        try
        {
            var destination = Path.Combine(UpdateService.DownloadRoot, release.LatestVersion!.ToString(), release.AssetName!);
            await UpdateService.DownloadVerifiedAsync(release.DownloadUrl!, destination, release.AssetSha256, progress,
                download.Token);
            _verifiedPackage = destination;
            _updatePhase = UpdatePhase.Ready;
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            _updatePhase = UpdatePhase.Available;
        }
        catch (Exception ex)
        {
            _updatePhase = UpdatePhase.Available;
            ReportUpdateError(ex, ex is InvalidDataException ? "UpdateVerifyFailed" : "UpdateDownloadFailed");
        }
        finally
        {
            _updateDownload = null;
        }

        if (_updatesClosed) return;
        if (_updateNotice is null && (_updatePhase == UpdatePhase.Ready || _updateError is not null))
            ShowUpdateNotice(activate: false);
        else
            RenderUpdateNotice();
    }

    private void CancelUpdateDownload()
    {
        _updateDownload?.Cancel();
        RenderUpdateNotice();
    }

    private async Task InstallPendingUpdateAsync()
    {
        if (_installRequested || _activeUpdateResult is not { } release || _verifiedPackage is not { } package) return;
        _installRequested = true;
        _updateError = null;
        RenderUpdateNotice();
        bool archive = Path.GetExtension(package).Equals(".zip", StringComparison.OrdinalIgnoreCase);
        try
        {
            // The verified handle stays open until the installer runs, so the file cannot be
            // swapped between the check and the elevated start.
            await using var verified = File.Exists(package)
                ? await UpdateService.OpenVerifiedAsync(package, release.AssetSha256, _updateLifetime.Token)
                : null;
            if (verified is null)
            {
                _verifiedPackage = null;
                _updatePhase = UpdatePhase.Available;
                _updateError = File.Exists(package) ? "UpdateVerifyFailed" : "UpdatePackageMissing";
                return;
            }

            if (_updatesClosed) return;
            if (archive)
            {
                // Explorer runs without admin rights and cannot open the data folder: it is shown a copy of the checked file.
                string copy;
                await using (var target = ShellOpen.CreateUserCopy(Path.GetFileName(package), out copy))
                {
                    verified.Position = 0;
                    await verified.CopyToAsync(target, _updateLifetime.Token);
                }
                ShellOpen.Explorer($"/select,\"{copy}\"");
            }
            else
                UpdateService.LaunchInstallerAndExit(package);
        }
        catch (OperationCanceledException) when (_updatesClosed) { }
        catch (Exception ex)
        {
            ReportUpdateError(ex, archive ? "UpdateOpenFolderFailed" : "UpdateInstallFailed");
        }
        finally
        {
            _installRequested = false;
            RenderUpdateNotice();
        }
    }

    private void ReportUpdateError(Exception exception, string messageKey)
    {
        Debug.WriteLine($"Update: {exception}");
        _updateError = messageKey;
        RenderUpdateNotice();
    }

    private void CloseUpdateFlow()
    {
        _updatesClosed = true;
        _dailyUpdateCheck?.Stop();
        _updateLifetime.Cancel();
        _updateLifetime.Dispose();
        _updateNotice?.Close();
    }
}
