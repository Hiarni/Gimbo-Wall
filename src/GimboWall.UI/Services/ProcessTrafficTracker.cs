using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Windows.Threading;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Wfp;

namespace GimboWall.UI.Services;

public enum ProcessActivityLevel
{
    Idle = 0,
    ActiveAllowed = 1,
    BlockedAttempts = 2
}

public sealed record ProcessActivityInfo(
    ProcessActivityLevel Level,
    int ActiveSockets,
    string? LastEndpoint,
    string? LastBlockedEndpoint,
    DateTime LastActivityUtc,
    DateTime LastBlockedUtc,
    double DownloadBps = 0,
    double UploadBps = 0,
    long TotalBytesIn = 0,
    long TotalBytesOut = 0
)
{
    public double TotalBps => DownloadBps + UploadBps;
    public bool HasBandwidth => TotalBps > 100;
    public string FormattedSpeed
    {
        get
        {
            if (DownloadBps >= 100 && UploadBps >= 100)
            {
                return $"↓ {NetworkSpeedService.FormatSpeed(DownloadBps)}  ↑ {NetworkSpeedService.FormatSpeed(UploadBps)}";
            }
            if (DownloadBps >= 100)
            {
                return $"↓ {NetworkSpeedService.FormatSpeed(DownloadBps)}";
            }
            if (UploadBps >= 100)
            {
                return $"↑ {NetworkSpeedService.FormatSpeed(UploadBps)}";
            }
            return string.Empty;
        }
    }
}

public sealed class ProcessTrafficTracker : IDisposable
{
    private static readonly Lazy<ProcessTrafficTracker> _instance = new(() => new ProcessTrafficTracker());
    public static ProcessTrafficTracker Instance => _instance.Value;

    private readonly System.Threading.Timer _timer;
    private volatile bool _running;
    private int _pollLock;
    private readonly ConcurrentDictionary<string, ProcessActivityState> _activities = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, GeoResult> _appGeoCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, (string? Path, long Start)> _pidPathCache = new();
    private int[] _activePidsSnapshot = Array.Empty<int>();
    private bool _seeded;

    public event Action? ActivityUpdated;

    public IReadOnlyCollection<int> GetActivePids() => _activePidsSnapshot;

    private sealed class ProcessActivityState(string appPath)
    {
        /// <summary>Kept, as every rule row compares it on every tick.</summary>
        public string Key { get; } = Views.LogStats.ProgramKey(appPath);
        public int ActiveSockets { get; set; }
        public string? LastEndpoint { get; set; }
        public string? LastBlockedEndpoint { get; set; }
        public DateTime LastActivityUtc { get; set; } = DateTime.MinValue;
        public DateTime LastBlockedUtc { get; set; } = DateTime.MinValue;
    }

    private ProcessTrafficTracker()
    {
        _timer = new System.Threading.Timer(_ => Poll(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        if (!_seeded)
        {
            _seeded = true;
            Task.Run(SeedHistoryFromLog);
        }

        ProcessBandwidthService.Instance.Start();
        ProcessBandwidthService.Instance.BandwidthUpdated += OnBandwidthUpdated;

        if (!_running)
        {
            _running = true;
            // The first poll on the timer thread too: on the UI thread it held up the first window paint.
            _timer.Change(0, 1500);
        }
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        ProcessBandwidthService.Instance.BandwidthUpdated -= OnBandwidthUpdated;
        ProcessBandwidthService.Instance.Stop();
    }

    private void OnBandwidthUpdated()
    {
        ActivityUpdated?.Invoke();
    }

    public void RecordActivity(string appPath, string remoteAddress, int remotePort, bool isBlocked = false)
    {
        if (string.IsNullOrWhiteSpace(appPath)) return;
        if (string.IsNullOrWhiteSpace(remoteAddress) || remoteAddress == "0.0.0.0" || remoteAddress == "::") return;
        if (IPAddress.TryParse(remoteAddress, out var ip) && IPAddress.IsLoopback(ip)) return;

        var state = _activities.GetOrAdd(appPath, p => new ProcessActivityState(p));
        lock (state)
        {
            if (isBlocked)
            {
                state.LastBlockedEndpoint = GimboWall.Common.NetworkEndpoint.Join(remoteAddress, remotePort);
                state.LastBlockedUtc = DateTime.UtcNow;
            }
            else
            {
                state.LastEndpoint = GimboWall.Common.NetworkEndpoint.Join(remoteAddress, remotePort);
                state.LastActivityUtc = DateTime.UtcNow;
            }
        }

        var geo = GeoCountry.Lookup(remoteAddress);
        if (geo.HasCountry || geo.Kind == GeoKind.Local)
        {
            _appGeoCache[appPath] = geo;
            try
            {
                var norm = AppRule.Normalize(appPath);
                if (!string.Equals(norm, appPath, StringComparison.OrdinalIgnoreCase))
                {
                    _appGeoCache[norm] = geo;
                }
            }
            catch { }
        }
    }

    public GeoResult GetGeo(string appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath)) return GeoResult.Unknown;

        if (_activities.TryGetValue(appPath, out var state))
        {
            string? ep;
            lock (state) ep = state.LastEndpoint ?? state.LastBlockedEndpoint;
            if (!string.IsNullOrEmpty(ep))
            {
                var geo = GeoCountry.Lookup(ep);
                if (geo.HasCountry || geo.Kind == GeoKind.Local)
                {
                    _appGeoCache[appPath] = geo;
                    return geo;
                }
            }
        }

        try
        {
            var norm = AppRule.Normalize(appPath);
            if (!string.Equals(norm, appPath, StringComparison.OrdinalIgnoreCase) &&
                _activities.TryGetValue(norm, out state))
            {
                string? ep;
                lock (state) ep = state.LastEndpoint ?? state.LastBlockedEndpoint;
                if (!string.IsNullOrEmpty(ep))
                {
                    var geo = GeoCountry.Lookup(ep);
                    if (geo.HasCountry || geo.Kind == GeoKind.Local)
                    {
                        _appGeoCache[appPath] = geo;
                        _appGeoCache[norm] = geo;
                        return geo;
                    }
                }
            }
        }
        catch { }

        if (_appGeoCache.TryGetValue(appPath, out var cached) && (cached.HasCountry || cached.Kind == GeoKind.Local))
        {
            return cached;
        }

        try
        {
            var norm = AppRule.Normalize(appPath);
            if (_appGeoCache.TryGetValue(norm, out cached) && (cached.HasCountry || cached.Kind == GeoKind.Local))
            {
                return cached;
            }
        }
        catch { }

        // No fallback by file name: another vendor's updater.exe would lend its country.
        return GeoResult.Unknown;
    }

    /// <summary>The program itself, or for a rule that covers a whole Store package or every version folder the one of them active last.</summary>
    private ProcessActivityState? FindState(string appPath)
    {
        _activities.TryGetValue(appPath, out var own);
        var key = Views.LogStats.ProgramKey(appPath);
        if (key.Equals(appPath, StringComparison.OrdinalIgnoreCase)) return own;

        ProcessActivityState? best = own;
        foreach (var state in _activities.Values)
            if (state.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && (best == null || Rank(state).CompareTo(Rank(best)) > 0)) best = state;
        return best;

        static (bool Open, DateTime Last) Rank(ProcessActivityState s)
        {
            lock (s) return (s.ActiveSockets > 0, s.LastActivityUtc > s.LastBlockedUtc ? s.LastActivityUtc : s.LastBlockedUtc);
        }
    }

    public ProcessActivityInfo GetActivity(string appPath, Verdict verdict = Verdict.Allow)
    {
        var bw = ProcessBandwidthService.Instance.GetBandwidth(appPath);
        double downBps = bw?.DownloadBps ?? 0;
        double upBps = bw?.UploadBps ?? 0;
        long totalIn = bw?.TotalBytesIn ?? 0;
        long totalOut = bw?.TotalBytesOut ?? 0;
        bool hasActiveBandwidth = (downBps + upBps) > 100;

        if (string.IsNullOrWhiteSpace(appPath) || FindState(appPath) is not { } state)
        {
            var level = (verdict == Verdict.Allow && hasActiveBandwidth) ? ProcessActivityLevel.ActiveAllowed : ProcessActivityLevel.Idle;
            return new ProcessActivityInfo(
                level,
                0,
                null,
                null,
                DateTime.MinValue,
                DateTime.MinValue,
                downBps,
                upBps,
                totalIn,
                totalOut);
        }

        lock (state)
        {
            ProcessActivityLevel level;
            if (verdict == Verdict.Block)
            {
                // In Block list: Orange LED if WFP intercepted connection attempts in the last 6 seconds. Longer than the
                // watcher's 5-second throttle, or a program blocked non-stop flickers to Idle between its events.
                bool hasRecentBlocked = IsRecent(state.LastBlockedUtc, 6.0);
                level = hasRecentBlocked ? ProcessActivityLevel.BlockedAttempts : ProcessActivityLevel.Idle;
            }
            else
            {
                // In Allow list: Green LED if active established sockets, recent permitted data flow, or active throughput
                bool hasActiveSockets = state.ActiveSockets > 0;
                bool hasRecentAllowed = IsRecent(state.LastActivityUtc, 3.5);
                level = (hasActiveSockets || hasRecentAllowed || hasActiveBandwidth) ? ProcessActivityLevel.ActiveAllowed : ProcessActivityLevel.Idle;
            }

            return new ProcessActivityInfo(
                level,
                state.ActiveSockets,
                state.LastEndpoint,
                state.LastBlockedEndpoint,
                state.LastActivityUtc,
                state.LastBlockedUtc,
                downBps,
                upBps,
                totalIn,
                totalOut);
        }
    }

    public string FormatTooltip(string appPath, Verdict verdict = Verdict.Allow)
    {
        var info = GetActivity(appPath, verdict);
        var sb = new System.Text.StringBuilder();

        if (info.Level == ProcessActivityLevel.BlockedAttempts)
        {
            sb.AppendLine(Strings.T("ActivityBlockedStatus"));
            sb.AppendLine(Strings.T("ActivityBlockedDesc"));
            if (info.LastBlockedUtc > DateTime.MinValue)
            {
                var localTime = info.LastBlockedUtc.ToLocalTime().ToString("HH:mm:ss");
                sb.AppendLine(Strings.T("ActivityLastBlockedSeenActive", localTime));
            }
            var endpoint = info.LastBlockedEndpoint ?? info.LastEndpoint;
            if (!string.IsNullOrEmpty(endpoint) && !endpoint.StartsWith("0.0.0.0"))
            {
                sb.Append(Strings.T("ActivityBlockedEndpoint", endpoint));
            }
        }
        else if (info.Level == ProcessActivityLevel.ActiveAllowed)
        {
            sb.AppendLine(Strings.T("ActivityActiveStatus"));
            if (info.ActiveSockets > 0)
            {
                sb.AppendLine(Strings.T("ActivityConnections", info.ActiveSockets));
            }
            if (info.LastActivityUtc > DateTime.MinValue)
            {
                var localTime = info.LastActivityUtc.ToLocalTime().ToString("HH:mm:ss");
                sb.AppendLine(Strings.T("ActivityLastSeenActive", localTime));
            }
            if (!string.IsNullOrEmpty(info.LastEndpoint) && !info.LastEndpoint.StartsWith("0.0.0.0"))
            {
                sb.Append(Strings.T("ActivityLastEndpoint", info.LastEndpoint));
            }
        }
        else
        {
            sb.AppendLine(Strings.T("ActivityIdleStatus"));
            var mostRecent = (verdict == Verdict.Block && info.LastBlockedUtc > DateTime.MinValue)
                ? info.LastBlockedUtc
                : (info.LastActivityUtc > DateTime.MinValue ? info.LastActivityUtc : info.LastBlockedUtc);

            bool wasBlocked = verdict == Verdict.Block && info.LastBlockedUtc > DateTime.MinValue;

            if (mostRecent > DateTime.MinValue)
            {
                var elapsed = DateTime.UtcNow - mostRecent;
                var localDt = mostRecent.ToLocalTime();
                string timeFormatted = localDt.Date == DateTime.Today
                    ? localDt.ToString("HH:mm:ss")
                    : localDt.ToString("yyyy-MM-dd HH:mm");

                string relativeStr;
                if (elapsed.TotalSeconds < 10)
                    relativeStr = Strings.T("TimeJustNow");
                else if (elapsed.TotalSeconds < 60)
                    relativeStr = Strings.T("TimeSecondsAgo", (int)elapsed.TotalSeconds);
                else if (elapsed.TotalMinutes < 60)
                    relativeStr = Strings.T("TimeMinutesAgo", (int)elapsed.TotalMinutes);
                else if (elapsed.TotalHours < 24)
                    relativeStr = Strings.T("TimeHoursAgo", (int)elapsed.TotalHours);
                else
                    relativeStr = Strings.T("TimeDaysAgo", (int)elapsed.TotalDays);

                if (wasBlocked)
                {
                    sb.AppendLine(Strings.T("ActivityLastBlockedRelative", timeFormatted, relativeStr));
                    var ep = info.LastBlockedEndpoint ?? info.LastEndpoint;
                    if (!string.IsNullOrEmpty(ep) && !ep.StartsWith("0.0.0.0"))
                    {
                        sb.Append(Strings.T("ActivityBlockedEndpoint", ep));
                    }
                }
                else
                {
                    sb.AppendLine(Strings.T("ActivityLastSeenRelative", timeFormatted, relativeStr));
                    if (!string.IsNullOrEmpty(info.LastEndpoint) && !info.LastEndpoint.StartsWith("0.0.0.0"))
                    {
                        sb.Append(Strings.T("ActivityLastEndpoint", info.LastEndpoint));
                    }
                }
            }
            else
            {
                sb.Append(Strings.T("ActivityNoHistory"));
            }
        }

        if (info.HasBandwidth)
        {
            sb.AppendLine();
            sb.Append($"{Strings.T("BandwidthSpeed")}: {info.FormattedSpeed}");
        }
        if (info.TotalBytesIn > 0 || info.TotalBytesOut > 0)
        {
            sb.AppendLine();
            sb.Append($"{Strings.T("BandwidthSessionTotal")}: {NetworkSpeedService.FormatBytes(info.TotalBytesIn + info.TotalBytesOut)}");
        }

        return sb.ToString().TrimEnd();
    }

    private void SeedHistoryFromLog()
    {
        try
        {
            // The parsed entries are shared, so the log is not read again here.
            var entries = ConnectionLogReader.Refresh();

            foreach (var entry in entries)
            {
                try
                {
                    var appPath = entry.AppPath;
                    if (string.IsNullOrWhiteSpace(appPath)) continue;
                    var endpoint = entry.RemoteEndpoint;
                    if (endpoint.StartsWith("0.0.0.0") || endpoint.StartsWith("::") || endpoint.StartsWith("127.0.0.1") || endpoint.StartsWith("::1")) continue;

                    var state = _activities.GetOrAdd(appPath, p => new ProcessActivityState(p));
                    lock (state)
                    {
                        // Same fields as the live events (RecordActivity): an allowed line is activity, not a block.
                        var utc = entry.Timestamp.ToUniversalTime();
                        if (entry.Verdict == Verdict.Block && utc > state.LastBlockedUtc)
                        {
                            state.LastBlockedUtc = utc;
                            state.LastBlockedEndpoint = endpoint;
                        }
                        else if (entry.Verdict == Verdict.Allow && utc > state.LastActivityUtc)
                        {
                            state.LastActivityUtc = utc;
                            state.LastEndpoint = endpoint;
                        }
                    }

                    if (entry.Geo.HasCountry || entry.Geo.Kind == GeoKind.Local)
                    {
                        _appGeoCache[appPath] = entry.Geo;
                    }
                    else
                    {
                        var geo = GeoCountry.Lookup(endpoint);
                        if (geo.HasCountry || geo.Kind == GeoKind.Local)
                        {
                            _appGeoCache[appPath] = geo;
                        }
                    }
                }
                catch { }
            }
            ActivityUpdated?.Invoke();
        }
        catch { }
    }

    /// <summary>Within the last <paramref name="seconds"/>; a time in the future (clock set back) is not recent, or the LED
    /// stays lit until the clock catches up.</summary>
    internal static bool IsRecent(DateTime whenUtc, double seconds)
    {
        var age = (DateTime.UtcNow - whenUtc).TotalSeconds;
        return age >= 0 && age < seconds;
    }

    private void Poll()
    {
        if (!_running) return;
        if (Interlocked.Exchange(ref _pollLock, 1) == 1) return;

        try
        {
            var activeByPath = new Dictionary<string, (int Established, string? Endpoint)>(StringComparer.OrdinalIgnoreCase);

            var connections = GetActiveTcpConnections();
            _activePidsSnapshot = connections.Select(c => c.Pid).Distinct().ToArray();
            // A PID without connections may belong to another program by the next poll (Windows reuses them).
            var active = _activePidsSnapshot.ToHashSet();
            foreach (var pid in _pidPathCache.Keys)
                if (!active.Contains(pid)) _pidPathCache.TryRemove(pid, out _);
            // The start time once per PID and poll: a PID that ended and went to another program between two polls keeps
            // its connections, so only the start time tells the old path from the new.
            var starts = new Dictionary<int, long>();
            foreach (var conn in connections)
            {
                if (!starts.TryGetValue(conn.Pid, out var start)) starts[conn.Pid] = start = ProcessIdentity.GetStartTime(conn.Pid);
                string? path;
                if (_pidPathCache.TryGetValue(conn.Pid, out var cached) && cached.Start == start) path = cached.Path;
                else
                {
                    path = ProcessIdentity.GetImagePath(conn.Pid);
                    if (path != null && HostAppResolver.TryResolveHost(conn.Pid, path, out var hostPath, out _))
                    {
                        path = hostPath;
                    }
                    _pidPathCache[conn.Pid] = (path, start);
                }

                if (string.IsNullOrWhiteSpace(path)) continue;

                if (!activeByPath.TryGetValue(path, out var current))
                {
                    activeByPath[path] = (1, GimboWall.Common.NetworkEndpoint.Join(conn.Remote, conn.Port));
                }
                else
                {
                    activeByPath[path] = (
                        current.Established + 1,
                        current.Endpoint ?? GimboWall.Common.NetworkEndpoint.Join(conn.Remote, conn.Port));
                }
            }

            var now = DateTime.UtcNow;

            foreach (var kvp in activeByPath)
            {
                var state = _activities.GetOrAdd(kvp.Key, p => new ProcessActivityState(p));
                lock (state)
                {
                    state.ActiveSockets = kvp.Value.Established;
                    state.LastEndpoint = kvp.Value.Endpoint;
                    state.LastActivityUtc = now;
                }
            }

            foreach (var kvp in _activities)
            {
                if (!activeByPath.ContainsKey(kvp.Key))
                {
                    lock (kvp.Value)
                    {
                        kvp.Value.ActiveSockets = 0;
                    }
                }
            }

            ActivityUpdated?.Invoke();
        }
        catch { }
        finally
        {
            Interlocked.Exchange(ref _pollLock, 0);
        }
    }

    private static List<(int Pid, string Remote, int Port)> GetActiveTcpConnections()
    {
        var list = new List<(int, string, int)>();
        foreach (var v6 in new[] { false, true })
        {
            // Only established connections with a real, non-loopback remote address.
            foreach (var c in ProcessIdentity.ReadTcpConnections(v6))
            {
                if (c.State == ProcessIdentity.TcpStateEstablished && c.HasRemote && !IPAddress.IsLoopback(c.Remote))
                    list.Add((c.Pid, c.Remote.ToString(), c.RemotePort));
            }
        }
        return list;
    }

    public void Dispose()
    {
        Stop();
    }
}
