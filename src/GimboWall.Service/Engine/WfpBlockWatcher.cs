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

/// <summary>
/// Real-time watcher for Windows Filtering Platform (WFP) dropped connection events (Event ID 5157).
/// This provides instantaneous event-driven detection for CLI tools (git, curl, dotnet) and transient processes.
/// </summary>
public sealed class WfpBlockWatcher : IDisposable
{
    public event Action<ConnectionEvent>? OnBlockedConnection;

    private EventLogWatcher? _watcher;
    private readonly ConcurrentDictionary<string, DateTime> _recentEvents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _deviceMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _mapLock = new();
    private DateTime _lastMapRefresh = DateTime.MinValue;
    private bool _isDisposed;

    private const string WfpConnectionSubcategoryGuid = "{0CCE9226-69AE-11D9-BED3-505054503030}";

    /// <summary>Null when the audit state was never read, otherwise the previous "failure" state.</summary>
    private static bool? _auditWasEnabled;

    public static bool IsAdmin =>
        new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);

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

            // Query Security log for Event ID 5157 (WFP Connection Blocked)
            var query = new EventLogQuery("Security", PathType.LogName, "*[System[(EventID=5157)]]");
            _watcher = new EventLogWatcher(query);
            _watcher.EventRecordWritten += OnEventRecordWritten;
            _watcher.Enabled = true;
            Debug.WriteLine("WfpBlockWatcher: Real-time WFP drop watcher started successfully.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Error starting watcher: {ex.Message}");
        }
    }

    public void Stop()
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
        RestoreAuditPolicy();
    }

    /// <summary>
    /// Enables the "Filtering Platform Connection" failure audit needed to receive
    /// event 5157. The previous state is remembered so it can be restored on stop,
    /// otherwise the Security log keeps filling with drop events forever.
    /// </summary>
    private static void EnableAuditPolicy()
    {
        try
        {
            // The marker of an owner that crashed: the auditing reads as on, but it was GimboWall that turned it on.
            if (File.Exists(PolicyRecovery.AuditMarkerPath)) _auditWasEnabled = false;
            // Unreadable stays null, which never turns the auditing off again: the user's setting wins.
            _auditWasEnabled ??= QueryFailureAuditing();

            RunAuditPol($"/set /subcategory:\"{WfpConnectionSubcategoryGuid}\" /failure:enable");

            // The subcategory was turned on by GimboWall, so it has to be turned off again
            // if the process dies before Stop() runs.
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

    /// <summary>Puts the audit subcategory back the way it was found.</summary>
    private static void RestoreAuditPolicy()
    {
        try
        {
            if (_auditWasEnabled != false) return; // never changed it, or it was already enabled
            RunAuditPol($"/set /subcategory:\"{WfpConnectionSubcategoryGuid}\" /failure:disable");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WfpBlockWatcher: Could not restore audit policy: {ex.Message}");
        }
        finally
        {
            _auditWasEnabled = null;
            PolicyRecovery.ClearSystemChange("restore-audit");
        }
    }

    /// <summary>
    /// Whether failure auditing of the subcategory is on, or null when it cannot be read. Read through the
    /// API, not auditpol: its text is localized ("Failure", "Fehler") and has no fixed layout.
    /// </summary>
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
            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(5000)) { try { p.Kill(); } catch { } return null; }
            return output;
        }
        catch { return null; }
    }

    private void OnEventRecordWritten(object? sender, EventRecordWrittenEventArgs e)
    {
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

            // Exclude GimboWall binaries
            if (EngineOwnership.IsOwnExe(resolvedPath)) return;

            // Debounce rapid repeat attempts (within 5 seconds per executable)
            var now = DateTime.UtcNow;
            if (_recentEvents.TryGetValue(resolvedPath, out var lastTime) && (now - lastTime).TotalSeconds < 5)
            {
                return;
            }
            _recentEvents[resolvedPath] = now;

            // Cleanup old items from debounce cache
            if (_recentEvents.Count > 100)
            {
                foreach (var kvp in _recentEvents.ToArray())
                {
                    if ((now - kvp.Value).TotalSeconds > 30)
                        _recentEvents.TryRemove(kvp.Key, out _);
                }
            }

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
            if (DateTime.UtcNow - _lastMapRefresh < (afterMiss ? TimeSpan.FromSeconds(10) : TimeSpan.FromMinutes(5)) && _deviceMap.Count > 0)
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
            _lastMapRefresh = DateTime.UtcNow;
        }
    }

    /// <summary>Drive letter path of an NT device path, or null when no known volume matches (never guessed).</summary>
    private string? ResolveNtDevicePath(string path, int pid)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        if (path.Length >= 2 && path[1] == ':') return path; // Already a drive letter path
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

    /// <summary>
    /// The path of the reporting process when it ends in the same folders and name as the device path, else null:
    /// a PID that was reused in the meantime belongs to another program and is not taken.
    /// </summary>
    internal static string? MatchImagePath(string devicePath, string? imagePath)
    {
        var rest = devicePath.IndexOf('\\', @"\Device\".Length);
        return imagePath != null && rest > 0 && imagePath.EndsWith(devicePath[rest..], StringComparison.OrdinalIgnoreCase) ? imagePath : null;
    }

    /// <summary>
    /// Maps \Device\HarddiskVolumeN\... to its drive. The prefix must end at a backslash:
    /// HarddiskVolume1 must not match HarddiskVolume10.
    /// </summary>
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
