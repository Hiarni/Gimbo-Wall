using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Media;
using GimboWall.Common;
using GimboWall.Common.I18n;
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
        if (string.IsNullOrWhiteSpace(appPath) || appPath.StartsWith(@"\\") || !File.Exists(appPath)) return;
        if (appPath.Contains("GimboWall", StringComparison.OrdinalIgnoreCase)) return;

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
            var rules = _svc.Store.All;
            foreach (var rule in rules)
            {
                // Network paths (\\nas\...) are skipped: polling them every 30 s keeps a NAS awake and an offline one stalls the scan.
                if (string.IsNullOrWhiteSpace(rule.AppPath) || rule.AppPath.StartsWith(@"\\") || !File.Exists(rule.AppPath)) continue;
                if (rule.AppPath.Contains("GimboWall", StringComparison.OrdinalIgnoreCase)) continue;

                InspectAppFile(rule.AppPath, _notifications, _svc);
            }
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
    }

    private void InspectAppFile(string appPath, NotificationStore notifications, FirewallService svc)
    {
        var key = AppRule.Normalize(appPath);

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
            // A rule written during this session has no signer yet; without one a later swap is never caught.
            RecordMissingSigner(appPath, svc.Store);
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

        if (!svc.Store.TryGet(appPath, out var rule))
        {
            _sessionCache[key] = (cleanCurrent, currentSize, currentWriteTime);
            return;
        }

        if (!CheckSigner(appPath, ref rule, notifications, svc))
        {
            _sessionCache[key] = (cleanCurrent, currentSize, currentWriteTime);
            return;
        }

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

            // The executable changed on disk, so the cached publisher and signature
            // of the program are stale and have to be resolved again.
            AppIdentity.Invalidate(appPath);
        }
    }

    public enum SignerChange { None, Remember, Revoke }

    /// <summary>
    /// Signer of an allowed program then and now (null = unsigned or never seen). A lost or
    /// changed signature revokes the allow; a first or new signature is only remembered.
    /// </summary>
    internal static SignerChange EvaluateSigner(string? lastKnown, string? current)
    {
        if (string.Equals(lastKnown, current, StringComparison.OrdinalIgnoreCase)) return SignerChange.None;
        return lastKnown == null ? SignerChange.Remember : SignerChange.Revoke;
    }

    /// <summary>
    /// Remembers the signer of an allowed program whose rule has none yet. Never revokes:
    /// without a known signer there is nothing to compare against.
    /// </summary>
    internal static void RecordMissingSigner(string appPath, GimboWall.Service.Rules.RuleStore store)
    {
        if (!store.TryGet(appPath, out var rule) || rule.LastKnownSigner != null) return;
        if (rule.EffectiveOutboundVerdict != Verdict.Allow && rule.EffectiveInboundVerdict != Verdict.Allow) return;
        if (AppIdentity.TryGetSignature(appPath) is { Signed: true, Publisher: { Length: > 0 } publisher })
            store.UpdateMetadata(rule with { LastKnownSigner = publisher });
    }

    /// <summary>Returns false when the allow of the program was revoked.</summary>
    private static bool CheckSigner(string appPath, ref AppRule rule, NotificationStore notifications, FirewallService svc)
    {
        // Only allows are at stake; a rewritten rule keeps the signer known before (FirewallService).
        if (rule.EffectiveOutboundVerdict != Verdict.Allow && rule.EffectiveInboundVerdict != Verdict.Allow) return true;

        var sig = AppIdentity.TryGetSignature(appPath);
        // Not checkable right now, or signed without a readable signer: no verdict either way.
        if (sig is not { } s || (s.Signed && string.IsNullOrEmpty(s.Publisher))) return true;
        var current = s.Signed ? s.Publisher : null;

        switch (EvaluateSigner(rule.LastKnownSigner, current))
        {
            case SignerChange.Remember:
                rule = rule with { LastKnownSigner = current };
                svc.Store.UpdateMetadata(rule);
                return true;
            case SignerChange.Revoke:
                var msg = Strings.T("NotifAppSignerChangedDesc", rule.DisplayName, rule.LastKnownSigner!, current ?? Strings.T("Unsigned"));
                svc.RemoveRule(rule.AppPath);
                notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, msg);
                AppInfoToast.ShowToast(Strings.T("NotifAppSignerChangedTitle"), msg, rule.AppPath, ToastBadgeType.Danger, bypassPause: true);
                var app = System.Windows.Application.Current;
                app?.Dispatcher.BeginInvoke(() => (app.MainWindow as MainWindow)?.RefreshRules());
                return false;
            default:
                return true;
        }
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
