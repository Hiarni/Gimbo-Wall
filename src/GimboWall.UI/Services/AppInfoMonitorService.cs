using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Media;
using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.UI.Converters;
using GimboWall.UI.Popup;

namespace GimboWall.UI.Services;

public sealed class AppInfoMonitorService
{
    public static AppInfoMonitorService Instance { get; } = new();

    private readonly ConcurrentDictionary<string, (string? Version, long FileSize, DateTime WriteTime)> _sessionCache = new(StringComparer.OrdinalIgnoreCase);
    private System.Threading.Timer? _timer;
    private NotificationStore? _notifications;
    private FirewallService? _svc;
    private int _scanning;
    private long _nextSeenNote; // uptime
    private readonly ConcurrentDictionary<string, byte> _inspecting = new(StringComparer.OrdinalIgnoreCase);

    public void Start(NotificationStore notifications, FirewallService svc)
    {
        _notifications = notifications;
        _svc = svc;

        // Run initial scan after 3 seconds, then every 30 seconds
        _timer?.Dispose();
        _timer = new System.Threading.Timer(_ => ScanAllRules(), null, 3000, 30000);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public void CheckApp(string? appPath)
    {
        if (_notifications == null || _svc == null) return;
        // A network path would hold every blocked event on this thread until the share times out.
        if (string.IsNullOrWhiteSpace(appPath) || NetworkPath.IsRemote(appPath) || !File.Exists(appPath)) return;
        if (EngineOwnership.IsOwnExe(appPath)) return;

        try
        {
            InspectAppFile(appPath, _notifications, _svc);
        }
        catch { }
    }

    private void ScanAllRules()
    {
        if (_notifications == null || _svc == null) return;
        if (Interlocked.Exchange(ref _scanning, 1) == 1) return;

        try
        {
            WatchTraffic(_notifications, TrafficHistory.Instance, App.Settings.UploadAlertGb, DateTime.Now, ConnectionLogReader.Refresh,
                (msg, path) => AppInfoToast.ShowToast(Strings.T("NotifLargeUploadTitle"), msg, path, ToastBadgeType.Warning));
            var rules = _svc.Store.All;
            foreach (var rule in rules)
            {
                // Network paths (\\nas\...) are skipped: polling them every 30 s keeps a NAS awake and an offline one stalls the scan.
                if (string.IsNullOrWhiteSpace(rule.AppPath) || NetworkPath.IsRemote(rule.AppPath) || !File.Exists(rule.AppPath)) continue;
                if (EngineOwnership.IsOwnExe(rule.AppPath)) continue;

                InspectAppFile(rule.AppPath, _notifications, _svc);
            }
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
    }

    internal void WatchTraffic(NotificationStore notifications, TrafficHistory history, int limitGb, DateTime now,
        Func<IReadOnlyList<ConnectionLogEntry>> readLog, Action<string, string?> toast)
    {
        ReportLargeUploads(notifications, history, limitGb, now, toast);
        if (Environment.TickCount64 < _nextSeenNote) return;
        _nextSeenNote = Environment.TickCount64 + (long)TimeSpan.FromHours(6).TotalMilliseconds;
        history.NoteSeen(readLog, now);
    }

    /// <summary>Each program at most once a day, when it has sent more than the chosen amount to the internet.</summary>
    internal static void ReportLargeUploads(NotificationStore notifications, TrafficHistory history, int limitGb, DateTime now, Action<string, string?> toast)
    {
        if (limitGb <= 0) return;
        foreach (var (path, bytes) in history.TakeLargeUploads(limitGb * 1024L * 1024 * 1024, now))
        {
            var system = path == ProcessBandwidthService.SystemName;
            var name = system ? path : AppIdentity.DisplayFileName(path);
            var msg = Strings.T("NotifLargeUploadDesc", name, NetworkSpeedService.FormatBytes(bytes));
            notifications.Add(AppNotificationKind.LargeUpload, path, name, msg);
            toast(msg, system ? null : path);
        }
    }

    internal void InspectAppFile(string appPath, NotificationStore notifications, FirewallService svc)
    {
        // The live check and the 30 s scan can reach the same program at once: both would see it changed and report it twice.
        var key = AppRule.Normalize(appPath);
        if (!_inspecting.TryAdd(key, 0)) return;
        try { InspectAppFile(appPath, key, notifications, svc); }
        finally { _inspecting.TryRemove(key, out _); }
    }

    private void InspectAppFile(string appPath, string key, NotificationStore notifications, FirewallService svc)
    {
        // Not remembered without a rule: seen first by a prompt or a silent block, the program would never get its version and
        // size into the rule made right after.
        if (!svc.Store.TryGet(appPath, out var rule))
        {
            _sessionCache.TryRemove(key, out _);
            return;
        }

        FileInfo fi;
        try
        {
            fi = new FileInfo(appPath);
            if (!fi.Exists) return;
        }
        catch
        {
            return;
        }

        var currentSize = fi.Length;
        var currentWriteTime = fi.LastWriteTimeUtc;

        // Fast-path: if file metadata hasn't changed since last inspection, skip expensive PE parsing
        bool inCache = _sessionCache.TryGetValue(key, out var cached);
        if (inCache && cached.FileSize == currentSize && cached.WriteTime == currentWriteTime)
        {
            // Size and write time can be restored after a swap; the signer check behind its USN-keyed cache cannot be fooled.
            CheckSigner(ref rule, notifications, svc);
            return;
        }

        string? currentVersion = null;
        try
        {
            var vi = FileVersionInfo.GetVersionInfo(appPath);
            currentVersion = Clean(vi.ProductVersion) ?? Clean(vi.FileVersion);
        }
        catch { }

        var cleanCurrent = Clean(currentVersion);

        if (!CheckSigner(ref rule, notifications, svc))
        {
            // Into the rule too: after a restart the same change would be reported once more.
            if (svc.Store.TryGet(appPath, out var kept) && AppRule.Normalize(kept.AppPath) == key)
                svc.Store.UpdateMetadata(kept with { LastKnownVersion = cleanCurrent, LastKnownFileSize = currentSize, LastKnownWriteTimeUtc = currentWriteTime });
            _sessionCache[key] = (cleanCurrent, currentSize, currentWriteTime);
            return;
        }

        // A package's rule answers for every program in it, but its version, size and icon are those of its own program:
        // measured against another one they read as "changed" and were overwritten.
        // Not remembered: after an update this can be the new version before the rule moves to it, and the scan has to report that.
        if (AppRule.Normalize(rule.AppPath) != key) return;

        if (!inCache)
        {
            // First time seen in this runtime session
            var cleanOld = Clean(rule.LastKnownVersion);
            var hasStoredMeta = !string.IsNullOrEmpty(cleanOld) || rule.LastKnownFileSize.HasValue;

            if (hasStoredMeta)
            {
                // Check if file was modified/updated while GimboWall was closed
                var versionChanged = !string.IsNullOrEmpty(cleanOld) &&
                                     !string.IsNullOrEmpty(cleanCurrent) &&
                                     !cleanOld.Equals(cleanCurrent, StringComparison.OrdinalIgnoreCase);

                var binaryChanged = rule.LastKnownFileSize.HasValue &&
                                    (rule.LastKnownFileSize.Value != currentSize ||
                                     (rule.LastKnownWriteTimeUtc.HasValue &&
                                      Math.Abs((currentWriteTime - rule.LastKnownWriteTimeUtc.Value).TotalSeconds) > 3));

                if (versionChanged)
                {
                    var msg = Strings.T("NotifAppVersionChangedDesc", rule.DisplayName, cleanOld!, cleanCurrent!);
                    notifications.Add(AppNotificationKind.AppVersionChanged, rule.AppPath, rule.DisplayName, msg);
                    if (App.Settings.ToastAppInfoEnabled)
                        AppInfoToast.ShowToast(Strings.T("NotifAppVersionChangedTitle"), msg, rule.AppPath);

                    var (_, iconHash, _) = CheckIcon(appPath, rule.LastKnownIconHash);
                    var updatedRule = rule with
                    {
                        LastKnownVersion = cleanCurrent,
                        LastKnownFileSize = currentSize,
                        LastKnownWriteTimeUtc = currentWriteTime,
                        LastKnownIconHash = iconHash ?? rule.LastKnownIconHash
                    };
                    svc.Store.UpdateMetadata(updatedRule);
                }
                else if (binaryChanged || (rule.LastKnownVersion != cleanCurrent))
                {
                    if (binaryChanged)
                    {
                        var msg = Strings.T("NotifAppExecutableChangedDesc", rule.DisplayName);
                        notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, msg);
                        if (App.Settings.ToastAppInfoEnabled)
                            AppInfoToast.ShowToast(Strings.T("NotifAppExecutableChangedTitle"), msg, rule.AppPath);
                    }

                    var (_, iconHash, _) = CheckIcon(appPath, rule.LastKnownIconHash);
                    var updatedRule = rule with
                    {
                        LastKnownVersion = cleanCurrent,
                        LastKnownFileSize = currentSize,
                        LastKnownWriteTimeUtc = currentWriteTime,
                        LastKnownIconHash = iconHash ?? rule.LastKnownIconHash
                    };
                    svc.Store.UpdateMetadata(updatedRule);
                }
                else if (string.IsNullOrEmpty(rule.LastKnownIconHash))
                {
                    // Baseline icon hash setup for existing rule
                    var (_, iconHash, _) = CheckIcon(appPath, null);
                    if (!string.IsNullOrEmpty(iconHash))
                    {
                        var updatedRule = rule with { LastKnownIconHash = iconHash };
                        svc.Store.UpdateMetadata(updatedRule);
                    }
                }
            }
            else
            {
                // First initialization of baseline metadata for this rule
                var (_, iconHash, _) = CheckIcon(appPath, null);
                var initialRule = rule with
                {
                    LastKnownVersion = cleanCurrent,
                    LastKnownFileSize = currentSize,
                    LastKnownWriteTimeUtc = currentWriteTime,
                    LastKnownIconHash = iconHash
                };
                svc.Store.UpdateMetadata(initialRule);
            }

            _sessionCache[key] = (cleanCurrent, currentSize, currentWriteTime);
            return;
        }

        // Live check against active session cache: has the file changed since last tick?
        var fileModified = cached.FileSize != currentSize ||
                           Math.Abs((currentWriteTime - cached.WriteTime).TotalSeconds) > 2;

        if (fileModified)
        {
            var cleanCached = Clean(cached.Version);
            var versionChanged = !string.IsNullOrEmpty(cleanCached) &&
                                 !string.IsNullOrEmpty(cleanCurrent) &&
                                 !cleanCached.Equals(cleanCurrent, StringComparison.OrdinalIgnoreCase);

            if (versionChanged)
            {
                var msg = Strings.T("NotifAppVersionChangedDesc", rule.DisplayName, cleanCached!, cleanCurrent!);
                notifications.Add(AppNotificationKind.AppVersionChanged, rule.AppPath, rule.DisplayName, msg);
                if (App.Settings.ToastAppInfoEnabled)
                    AppInfoToast.ShowToast(Strings.T("NotifAppVersionChangedTitle"), msg, rule.AppPath);
            }
            else
            {
                var msg = Strings.T("NotifAppExecutableChangedDesc", rule.DisplayName);
                notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, msg);
                if (App.Settings.ToastAppInfoEnabled)
                    AppInfoToast.ShowToast(Strings.T("NotifAppExecutableChangedTitle"), msg, rule.AppPath);
            }

            var (_, liveIconHash, _) = CheckIcon(appPath, rule.LastKnownIconHash);
            var updatedRule = rule with
            {
                LastKnownVersion = cleanCurrent,
                LastKnownFileSize = currentSize,
                LastKnownWriteTimeUtc = currentWriteTime,
                LastKnownIconHash = liveIconHash ?? rule.LastKnownIconHash
            };
            svc.Store.UpdateMetadata(updatedRule);
            _sessionCache[key] = (cleanCurrent, currentSize, currentWriteTime);

            // The executable changed: its cached publisher and signature are stale and must be resolved again.
            AppIdentity.Invalidate(appPath);
        }
    }

    /// <summary>Returns false when the allow of the program was revoked.</summary>
    private static bool CheckSigner(ref AppRule rule, NotificationStore notifications, FirewallService svc)
    {
        if (SignerCheck.Run(ref rule, svc, notifications) is not { } msg) return true;
        AppInfoToast.ShowToast(Strings.T("NotifAppSignerChangedTitle"), msg, rule.AppPath, ToastBadgeType.Danger, bypassPause: true);
        var app = System.Windows.Application.Current;
        app?.Dispatcher.BeginInvoke(() => (app.MainWindow as MainWindow)?.RefreshRules());
        return false;
    }

    private static (ImageSource? Icon, string? Hash, bool Changed) CheckIcon(string appPath, string? lastKnownHash)
    {
        var (icon, hash) = PathToIconConverter.ExtractIconWithHash(appPath);
        bool changed = !string.IsNullOrEmpty(lastKnownHash) &&
                       !string.IsNullOrEmpty(hash) &&
                       !lastKnownHash.Equals(hash, StringComparison.OrdinalIgnoreCase);

        if (hash != null)
        {
            PathToIconConverter.UpdateCache(appPath, icon, notify: changed);
        }

        return (icon, hash, changed);
    }

    private static string? Clean(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return null;
        var trimmed = val.Trim();

        // Strip +buildmetadata / +git_hash
        var plusIdx = trimmed.IndexOf('+');
        if (plusIdx > 0)
            trimmed = trimmed[..plusIdx].Trim();

        // Strip " SHA: ..." or " SHA ..."
        var shaIdx = trimmed.IndexOf(" SHA", StringComparison.OrdinalIgnoreCase);
        if (shaIdx > 0)
            trimmed = trimmed[..shaIdx].Trim();

        // Strip " Commit: ..." or " commit ..."
        var commitIdx = trimmed.IndexOf(" Commit", StringComparison.OrdinalIgnoreCase);
        if (commitIdx > 0)
            trimmed = trimmed[..commitIdx].Trim();

        return trimmed.Length == 0 ? null : trimmed;
    }
}
