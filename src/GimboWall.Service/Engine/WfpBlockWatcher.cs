using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>Watches WFP drop events (5157) live, which also catches short-lived processes like git or curl.</summary>
public sealed class WfpBlockWatcher : IDisposable
{
    /// <summary>One event per executable and direction within 5 seconds: chatty inbound drops (mDNS) must not hide the
    /// outbound block that shows a lost allow or asks.</summary>
    internal bool PassesThrottle(string path, Direction direction, DateTime nowUtc, int pid = 0)
    {
        var key = path + "|" + direction;
        // One WebView2 runtime serves every app: a blocked app's helper retrying kept the slot from an allowed app's, whose healing
        // waited. Each helper process stands for its own app.
        if (pid > 0 && HostAppResolver.IsSharedRuntime(path)) key += "|" + pid;
        if (_recentEvents.TryGetValue(key, out var lastTime)
            // A clock set back counts as due, else the program would not be asked about until the clock catches up.
            && nowUtc >= lastTime && (nowUtc - lastTime).TotalSeconds < 5) return false;
        _recentEvents[key] = nowUtc;

        if (_recentEvents.Count > 100)
        {
            foreach (var kvp in _recentEvents.ToArray())
            {
                if ((nowUtc - kvp.Value).TotalSeconds > 30)
                    _recentEvents.TryRemove(kvp.Key, out _);
            }
        }
        return true;
    }

    public event Action<ConnectionEvent>? OnBlockedConnection;

    private EventLogWatcher? _watcher;
    private readonly ConcurrentDictionary<string, DateTime> _recentEvents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _deviceMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _mapLock = new();
    private long _lastMapRefresh;
    /// <summary>The watcher did not start or lost its subscription (the event log service restarted): it never subscribes again by itself.</summary>
    private volatile bool _watcherLost;
    private bool _isDisposed;

    private const string WfpConnectionSubcategoryGuid = "{0CCE9226-69AE-11D9-BED3-505054503030}";

    /// <summary>Null when the audit state was never read, otherwise the previous "failure" state.</summary>
    private static bool? _auditWasEnabled;

    public static bool IsAdmin => RealFirewall.IsAdmin;

    public void Start()
    {
        if (!IsAdmin)
        {
            Debug.WriteLine("WfpBlockWatcher: Not running as Administrator. Event 5157 auditing will not be enabled.");
            return;
        }

        try
        {
            EnableAuditPolicy();
            RefreshDeviceMap();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Error starting watcher: {ex.Message}");
        }
        Subscribe();
    }

    private void Subscribe()
    {
        _watcherLost = false;
        try
        {
            _watcher?.Dispose();
            var query = new EventLogQuery("Security", PathType.LogName, "*[System[(EventID=5157)]]");
            _watcher = new EventLogWatcher(query);
            _watcher.EventRecordWritten += OnEventRecordWritten;
            _watcher.Enabled = true;
            Debug.WriteLine("WfpBlockWatcher: Real-time WFP drop watcher started successfully.");
        }
        catch (Exception ex)
        {
            _watcherLost = true;
            Debug.WriteLine($"WfpBlockWatcher: Error starting watcher: {ex.Message}");
        }
    }

    /// <param name="restoreAudit">False on a handover: the next owner may have turned the auditing on already and depends on it.
    /// The marker stays, so that owner's stop restores it, or the recovery task if none takes over.</param>
    public void Stop(bool restoreAudit = true)
    {
        try
        {
            if (_watcher != null)
            {
                _watcher.Enabled = false;
                _watcher.Dispose();
                _watcher = null;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Error stopping watcher: {ex.Message}");
        }
        _watcherLost = false;
        if (restoreAudit) RestoreAuditPolicy();
        else _auditWasEnabled = null;
    }

    /// <summary>Event 5157 needs the "Filtering Platform Connection" failure audit; the old state is restored on stop, or the Security log fills forever.</summary>
    private static void EnableAuditPolicy()
    {
        try
        {
            // The marker of an owner that crashed: the auditing reads as on, but it was GimboWall that turned it on.
            if (File.Exists(PolicyRecovery.AuditMarkerPath)) _auditWasEnabled = false;
            // Unreadable stays null, which never turns the auditing off again: the user's setting wins.
            _auditWasEnabled ??= QueryFailureAuditing();

            RunAuditPol($"/set /subcategory:\"{WfpConnectionSubcategoryGuid}\" /failure:enable");

            // Turned on by GimboWall: it has to be turned off again if the process dies before Stop().
            if (_auditWasEnabled == false)
            {
                PolicyRecovery.MarkSystemChange("restore-audit");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Could not set audit policy: {ex.Message}");
        }
    }

    /// <summary>Switched off from outside while running (a policy refresh, a tuning tool): without event 5157 nothing is asked and
    /// nothing heals, silently. Turned on again; what Stop restores stays what was found at the start. A lost watcher is set up anew.</summary>
    public void KeepAuditing()
    {
        if (_watcherLost) Subscribe();
        if (_watcher == null || QueryFailureAuditing() != false) return;
        try { RunAuditPol($"/set /subcategory:\"{WfpConnectionSubcategoryGuid}\" /failure:enable"); }
        catch (Exception ex) { Debug.WriteLine($"WfpBlockWatcher: Could not turn auditing on again: {ex.Message}"); }
    }

    /// <summary>Puts the audit subcategory back the way it was found.</summary>
    private static void RestoreAuditPolicy()
    {
        // Never changed it, or it was already enabled: the marker, if any, belongs to the process that did (the service beside this app).
        var turnedOn = _auditWasEnabled == false;
        _auditWasEnabled = null;
        if (!turnedOn) return;
        RunAuditPol($"/set /subcategory:\"{WfpConnectionSubcategoryGuid}\" /failure:disable");
        // Failed (auditpol timed out, Windows shutting down): the marker stays, or the next start takes the auditing for the
        // user's own setting and never turns it off.
        if (QueryFailureAuditing() == false) PolicyRecovery.ClearSystemChange("restore-audit");
    }

    /// <summary>Null when unreadable. Via the API, not auditpol: its text is localized ("Failure", "Fehler") without a fixed layout.</summary>
    private static bool? QueryFailureAuditing()
    {
        try
        {
            // The query needs this privilege, which administrators and SYSTEM hold but have disabled.
            DataFolderSecurity.EnablePrivilege("SeSecurityPrivilege");
            var subcategory = new Guid(WfpConnectionSubcategoryGuid);
            if (!AuditQuerySystemPolicy(ref subcategory, 1, out var policy)) return null;
            // AUDIT_POLICY_INFORMATION: the subcategory GUID (16 bytes), then AuditingInformation.
            try { return HasFailureAuditing((uint)Marshal.ReadInt32(policy + 16)); }
            finally { AuditFree(policy); }
        }
        catch { return null; }
    }

    /// <summary>POLICY_AUDIT_EVENT_FAILURE (2) in the AuditingInformation flags.</summary>
    internal static bool HasFailureAuditing(uint auditingInformation) => (auditingInformation & 2) != 0;

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)] // BOOLEAN, one byte
    private static extern bool AuditQuerySystemPolicy(ref Guid subCategoryGuids, uint policyCount, out nint auditPolicy);

    [DllImport("advapi32.dll")]
    private static extern void AuditFree(nint buffer);

    private static string? RunAuditPol(string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo(SystemTools.Auditpol, arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            return SystemTools.RunCapture(psi, 5000);
        }
        catch { return null; }
    }

    private void OnEventRecordWritten(object? sender, EventRecordWrittenEventArgs e)
    {
        if (e.EventException != null) _watcherLost = true;
        if (e.EventRecord == null || _isDisposed) return;

        try
        {
            using var record = e.EventRecord;
            var xml = record.ToXml();
            var parsed = ParseEventXml(xml);
            if (parsed == null) return;

            // Null for "System", "-" and volumes that cannot be mapped to a drive.
            var resolvedPath = ResolveNtDevicePath(parsed.AppPath, parsed.ProcessId);
            if (string.IsNullOrWhiteSpace(resolvedPath)) return;

            if (EngineOwnership.IsOwnExe(resolvedPath)) return;

            var now = DateTime.UtcNow;
            if (!PassesThrottle(resolvedPath, parsed.Direction, now, parsed.ProcessId)) return;

            var ev = new ConnectionEvent
            {
                AppPath = resolvedPath,
                RemoteAddress = parsed.RemoteAddress,
                RemotePort = parsed.RemotePort,
                LocalPort = parsed.LocalPort,
                Direction = parsed.Direction,
                ProcessId = parsed.ProcessId,
                Protocol = parsed.Protocol,
                Timestamp = now
            };

            OnBlockedConnection?.Invoke(ev);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Error processing event: {ex.Message}");
        }
    }

    internal sealed class RawEventData
    {
        public string AppPath { get; set; } = string.Empty;
        public string RemoteAddress { get; set; } = string.Empty;
        public int RemotePort { get; set; }
        public int LocalPort { get; set; }
        public Direction Direction { get; set; } = Direction.Outbound;
        public string Protocol { get; set; } = "TCP";
        public int ProcessId { get; set; }
    }

    internal static RawEventData? ParseEventXml(string xml)
    {
        try
        {
            var appPath = ExtractDataValue(xml, "Application");
            if (string.IsNullOrEmpty(appPath)) return null;

            var data = new RawEventData
            {
                AppPath = appPath,
                RemoteAddress = ExtractDataValue(xml, "DestAddress") ?? string.Empty
            };

            var portStr = ExtractDataValue(xml, "DestPort");
            if (portStr != null && int.TryParse(portStr, out var port))
                data.RemotePort = port;

            // Windows reports from the local side: the source is this PC in both directions.
            if (int.TryParse(ExtractDataValue(xml, "SourcePort"), out var localPort))
                data.LocalPort = localPort;

            var pidStr = ExtractDataValue(xml, "ProcessId");
            if (pidStr != null && int.TryParse(pidStr, out var pid))
                data.ProcessId = pid;

            var protoCode = ExtractDataValue(xml, "Protocol");
            if (protoCode != null)
            {
                data.Protocol = protoCode switch
                {
                    "6" => "TCP",
                    "17" => "UDP",
                    "1" or "58" => "ICMP",
                    _ => protoCode
                };
            }

            var dirVal = ExtractDataValue(xml, "Direction");
            if (dirVal != null)
            {
                data.Direction = dirVal.Contains("14592") || dirVal.Equals("Inbound", StringComparison.OrdinalIgnoreCase)
                    ? Direction.Inbound
                    : Direction.Outbound;
            }

            return data;
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractDataValue(string xml, string name)
    {
        string prefix = $"Name=\"{name}\">";
        int idx = xml.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            prefix = $"Name='{name}'>";
            idx = xml.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return null;
        }

        int start = idx + prefix.Length;
        int end = xml.IndexOf("</Data>", start, StringComparison.Ordinal);
        if (end < 0) return null;
        // The event XML escapes &, ' and < in paths like "command &amp; conquer".
        return WebUtility.HtmlDecode(xml.Substring(start, end - start).Trim());
    }

    /// <param name="afterMiss">A path matched no volume: refresh sooner (a drive was just added), but at most every 10 seconds.</param>
    private void RefreshDeviceMap(bool afterMiss = false)
    {
        lock (_mapLock)
        {
            if (Environment.TickCount64 - _lastMapRefresh < (afterMiss ? 10_000 : 300_000) && _deviceMap.Count > 0)
                return;

            _deviceMap.Clear();
            var drives = DriveInfo.GetDrives();
            var sb = new StringBuilder(512);

            foreach (var drive in drives)
            {
                var driveLetter = drive.Name.TrimEnd('\\'); // e.g. "C:"
                if (QueryDosDevice(driveLetter, sb, sb.Capacity) > 0)
                {
                    var devicePath = sb.ToString();
                    if (!string.IsNullOrEmpty(devicePath))
                    {
                        _deviceMap[devicePath] = driveLetter;
                    }
                }
            }
            _lastMapRefresh = Environment.TickCount64;
        }
    }

    /// <summary>Drive letter path of an NT device path, or null when no known volume matches (never guessed).</summary>
    private string? ResolveNtDevicePath(string path, int pid)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        if (path.Length >= 2 && path[1] == ':') return path;
        if (!path.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase)) return null; // "System", "-"

        RefreshDeviceMap();
        string? resolved;
        lock (_mapLock) resolved = MapDevicePath(path, _deviceMap);
        if (resolved != null) return resolved;

        RefreshDeviceMap(afterMiss: true);
        lock (_mapLock) resolved = MapDevicePath(path, _deviceMap);
        // A volume mounted in a folder has no drive letter: the running process still knows its path.
        return resolved ?? MatchImagePath(path, ProcessIdentity.GetImagePath(pid));
    }

    /// <summary>The reporting process's path if it ends in the device path's folders and name, else null: a reused PID belongs to another program.</summary>
    internal static string? MatchImagePath(string devicePath, string? imagePath)
    {
        var rest = devicePath.IndexOf('\\', @"\Device\".Length);
        return imagePath != null && rest > 0 && imagePath.EndsWith(devicePath[rest..], StringComparison.OrdinalIgnoreCase) ? imagePath : null;
    }

    /// <summary>The prefix must end at a backslash: HarddiskVolume1 must not match HarddiskVolume10.</summary>
    internal static string? MapDevicePath(string path, IReadOnlyDictionary<string, string> deviceMap)
    {
        // A program started from a network share: no drive letter maps to the redirector.
        const string mup = @"\Device\Mup\";
        if (path.StartsWith(mup, StringComparison.OrdinalIgnoreCase) && path.Length > mup.Length) return @"\\" + path[mup.Length..];
        foreach (var (devicePrefix, driveLetter) in deviceMap)
        {
            var prefix = devicePrefix.TrimEnd('\\') + "\\";
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return driveLetter + path[(prefix.Length - 1)..];
        }
        return null;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern uint QueryDosDevice(string lpDeviceName, StringBuilder lpTargetPath, int ucchMax);

    public void Dispose()
    {
        _isDisposed = true;
        Stop();
    }
}
