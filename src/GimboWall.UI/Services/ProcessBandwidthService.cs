using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.Models;
using GimboWall.Service.Wfp;

namespace GimboWall.UI.Services;

public sealed record ProcessBandwidthUsage(
    string AppPath,
    string DisplayName,
    double DownloadBps,
    double UploadBps,
    long TotalBytesIn,
    long TotalBytesOut
)
{
    public double TotalBps => DownloadBps + UploadBps;
    /// <summary>As in the rule list: invisible and direction-changing characters made visible.</summary>
    public string ShownPath => AppPath == ProcessBandwidthService.SystemName
        ? GimboWall.Common.I18n.Strings.T("TrafficSystemNote")
        : AppIdentity.ShowPath(AppPath);
    public string FormattedDownload => NetworkSpeedService.FormatSpeed(DownloadBps);
    public string FormattedUpload => NetworkSpeedService.FormatSpeed(UploadBps);
    public string QuickBlockText => GimboWall.Common.I18n.Strings.T("BandwidthQuickBlock");
    public double UsagePercent { get; set; }

    public GeoResult Geo { get; set; } = GeoResult.Unknown;
    public bool HasCountry => Geo.HasCountry;
    public string CountryCode => Geo.HasCountry ? Geo.Iso2 ?? "" : "";
    public string CountryLabel => CountryDisplay.Label(Geo);
}

public sealed class ProcessBandwidthService : IDisposable
{
    private static readonly Lazy<ProcessBandwidthService> _instance = new(() => new ProcessBandwidthService());
    public static ProcessBandwidthService Instance => _instance.Value;

    private readonly ConcurrentDictionary<string, ProcessBandwidthUsage> _appBandwidths = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, (string? Path, DateTime CachedAt, long Start)> _pidPathCache = new();
    private static readonly TimeSpan PidPathCacheTtl = TimeSpan.FromSeconds(45);
    private readonly ConcurrentDictionary<int, (ulong ReadTransfer, ulong WriteTransfer, long Start)> _lastIoCounters = new();

    private volatile NetworkTrafficTrace? _trace;
    private volatile bool _running;
    private int _aggregating;
    private readonly System.Threading.Timer _aggregationTimer;
    private readonly Stopwatch _stopwatch = new();
    private TimeSpan _lastAggregationTime;

    public event Action? BandwidthUpdated;

    private ProcessBandwidthService()
    {
        _aggregationTimer = new System.Threading.Timer(_ => Aggregate(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _stopwatch.Restart();
        _lastAggregationTime = _stopwatch.Elapsed;

        NetworkSpeedService.Instance.Start();
        _trace = NetworkTrafficTrace.TryStart();

        _aggregationTimer.Change(1000, 1000);
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _aggregationTimer.Change(Timeout.Infinite, Timeout.Infinite);
        _trace?.Dispose();
        TrafficHistory.Instance.Save(DateTime.Now);

        _stopwatch.Stop();
    }

    public ProcessBandwidthUsage? GetBandwidth(string appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath)) return null;
        // One rule covers a whole Store package or every version folder: their traffic counts together.
        var key = Views.LogStats.ProgramKey(appPath);
        if (!key.Equals(appPath, StringComparison.OrdinalIgnoreCase))
            return Sum(appPath, _appBandwidths.Values.Where(u => Views.LogStats.ProgramKey(u.AppPath).Equals(key, StringComparison.OrdinalIgnoreCase)));
        if (_appBandwidths.TryGetValue(appPath, out var usage)) return usage;

        try
        {
            var norm = AppRule.Normalize(appPath);
            if (_appBandwidths.TryGetValue(norm, out usage)) return usage;
        }
        catch { }

        return null;
    }

    internal static ProcessBandwidthUsage? Sum(string appPath, IEnumerable<ProcessBandwidthUsage> parts)
    {
        ProcessBandwidthUsage? sum = null;
        foreach (var p in parts)
            sum = sum == null ? p with { AppPath = appPath } : sum with
            {
                DownloadBps = sum.DownloadBps + p.DownloadBps, UploadBps = sum.UploadBps + p.UploadBps,
                TotalBytesIn = sum.TotalBytesIn + p.TotalBytesIn, TotalBytesOut = sum.TotalBytesOut + p.TotalBytesOut
            };
        return sum;
    }

    private static bool IsActive(ProcessBandwidthUsage usage) => usage.TotalBps > 100; // the rest is idle noise

    /// <summary>All programs moving data right now, also those past the end of the list.</summary>
    public int ActiveCount => _appBandwidths.Values.Count(IsActive);

    public IReadOnlyList<ProcessBandwidthUsage> GetTopConsumers(int maxCount = 6)
    {
        var items = _appBandwidths.Values
            .Where(IsActive)
            .OrderByDescending(b => b.TotalBps)
            .Take(maxCount)
            .ToList();

        double maxBps = items.Count > 0 ? items.Max(i => i.TotalBps) : 0;
        foreach (var item in items)
        {
            if (maxBps > 0)
            {
                item.UsagePercent = Math.Clamp((item.TotalBps / maxBps) * 100.0, 5.0, 100.0);
            }
            item.Geo = ProcessTrafficTracker.Instance.GetGeo(item.AppPath);
        }

        return items;
    }

    private void Aggregate()
    {
        if (!_running) return;
        // A pass slower than the 1 s timer would otherwise run twice on the same _lastIoCounters and count twice.
        if (Interlocked.Exchange(ref _aggregating, 1) == 1) return;

        try
        {
            var nowTime = _stopwatch.Elapsed;
            double elapsedSeconds = (nowTime - _lastAggregationTime).TotalSeconds;
            if (elapsedSeconds < 0.2) return;
            _lastAggregationTime = nowTime;

            // Drop expired PID entries: Windows reuses PIDs, and a stale path would send the
            // quick block to the wrong program.
            var nowUtc = DateTime.UtcNow;
            foreach (var kvp in _pidPathCache)
            {
                if (nowUtc - kvp.Value.CachedAt > PidPathCacheTtl)
                {
                    _pidPathCache.TryRemove(kvp.Key, out _);
                }
            }

            var deltaDownByPath = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var deltaUpByPath = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

            if (_trace is { IsRunning: true } trace)
            {
                var now = DateTime.Now;
                foreach (var (pid, bytes) in trace.Take())
                {
                    if (TracePath(pid) is not { Length: > 0 } path) continue;
                    TrafficHistory.Instance.Add(path, bytes.Down, bytes.Up, bytes.InternetUp, now);
                    deltaDownByPath[path] = deltaDownByPath.GetValueOrDefault(path) + bytes.Down / elapsedSeconds;
                    deltaUpByPath[path] = deltaUpByPath.GetValueOrDefault(path) + bytes.Up / elapsedSeconds;
                }
            }
            else
            {
                SampleProcessIoCounters(elapsedSeconds, deltaDownByPath, deltaUpByPath);
                CapByAdapters(elapsedSeconds, deltaDownByPath, deltaUpByPath);
            }
            // Nothing is measured without the trace, and then nothing is written either.
            if (_trace != null) TrafficHistory.Instance.SaveIfDue(DateTime.Now);

            var allKnownPaths = _appBandwidths.Keys.Concat(deltaDownByPath.Keys).Concat(deltaUpByPath.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(); // like the dictionaries, or one program counts twice
            foreach (var path in allKnownPaths)
            {
                bool hasCurrent = deltaDownByPath.TryGetValue(path, out double currentDown) && currentDown >= 100;
                bool hasCurrentUp = deltaUpByPath.TryGetValue(path, out double currentUp) && currentUp >= 100;

                if (hasCurrent || hasCurrentUp)
                {
                    var existing = _appBandwidths.GetValueOrDefault(path);
                    long totalIn = (existing?.TotalBytesIn ?? 0) + (long)(currentDown * elapsedSeconds);
                    long totalOut = (existing?.TotalBytesOut ?? 0) + (long)(currentUp * elapsedSeconds);

                    string displayName;
                    try { displayName = AppIdentity.ShowPath(Path.GetFileNameWithoutExtension(path)); }
                    catch { displayName = path; }

                    _appBandwidths[path] = new ProcessBandwidthUsage(
                        path,
                        displayName,
                        hasCurrent ? currentDown : 0,
                        hasCurrentUp ? currentUp : 0,
                        totalIn,
                        totalOut
                    );
                }
                else if (_appBandwidths.TryGetValue(path, out var existing))
                {
                    if (existing.TotalBps > 100)
                    {
                        // Rapid decay to 0 when process stops sending/receiving
                        double newDown = existing.DownloadBps * 0.3;
                        double newUp = existing.UploadBps * 0.3;
                        if ((newDown + newUp) < 100)
                        {
                            newDown = 0;
                            newUp = 0;
                        }

                        _appBandwidths[path] = existing with
                        {
                            DownloadBps = newDown,
                            UploadBps = newUp
                        };
                    }
                    else if (existing.TotalBps > 0)
                    {
                        _appBandwidths[path] = existing with { DownloadBps = 0, UploadBps = 0 };
                    }
                }
            }

            BandwidthUpdated?.Invoke();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ProcessBandwidthService.Aggregate error: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _aggregating, 0);
        }
    }

    /// <summary>The I/O counters include the disk: what the adapters carried is the most that can be network.</summary>
    private void CapByAdapters(double elapsedSeconds, Dictionary<string, double> deltaDownByPath, Dictionary<string, double> deltaUpByPath)
    {
        var netSnap = NetworkSpeedService.Instance.CurrentSnapshot;
        // The adapter on screen may not carry the traffic (Wi-Fi pinned while the dock's Ethernet downloads, a split VPN):
        // capped by it alone, every program fell to "no traffic". All connected adapters together bound what goes out.
        var all = AllAdaptersRate(elapsedSeconds);
        double globalDown = Math.Max(Math.Max(0, netSnap.DownloadBps), all.Down);
        double globalUp = Math.Max(Math.Max(0, netSnap.UploadBps), all.Up);

        // Reconcile candidate rates with physical network adapter throughput
        double totalCandidateUp = deltaUpByPath.Values.Sum();
        if (totalCandidateUp > 0)
        {
            if (globalUp > 0 && totalCandidateUp > globalUp)
            {
                double upScale = globalUp / totalCandidateUp;
                foreach (var path in deltaUpByPath.Keys.ToList())
                {
                    deltaUpByPath[path] = Math.Min(globalUp, deltaUpByPath[path] * upScale);
                }
            }
            else if (globalUp <= 0 && netSnap.IsConnected)
            {
                // Global upload is virtually 0 B/s; clamp process upload to prevent false I/O spikes
                foreach (var path in deltaUpByPath.Keys.ToList())
                {
                    deltaUpByPath[path] = Math.Min(50, deltaUpByPath[path]);
                }
            }
        }

        double totalCandidateDown = deltaDownByPath.Values.Sum();
        if (totalCandidateDown > 0)
        {
            if (globalDown > 0 && totalCandidateDown > globalDown)
            {
                double downScale = globalDown / totalCandidateDown;
                foreach (var path in deltaDownByPath.Keys.ToList())
                {
                    deltaDownByPath[path] = Math.Min(globalDown, deltaDownByPath[path] * downScale);
                }
            }
            else if (globalDown <= 0 && netSnap.IsConnected)
            {
                // Global download is virtually 0 B/s; clamp process download
                foreach (var path in deltaDownByPath.Keys.ToList())
                {
                    deltaDownByPath[path] = Math.Min(50, deltaDownByPath[path]);
                }
            }
        }
    }

    private ulong[] _adapterLuids = [];
    private long _adapterListAt = NeverListed;
    // Not long.MinValue: "now - listedAt" overflowed to a negative number and the list was never read.
    internal const long NeverListed = -30_001;
    internal static bool AdapterListDue(long now, long listedAt) => now - listedAt > 30_000;
    private long _lastAllIn = -1, _lastAllOut = -1;

    /// <summary>Bytes per second over every connected adapter; the list is read every 30 s, the counters every pass.</summary>
    private (double Down, double Up) AllAdaptersRate(double elapsedSeconds)
    {
        try
        {
            var now = Environment.TickCount64;
            if (AdapterListDue(now, _adapterListAt))
            {
                _adapterListAt = now;
                var luids = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                        && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                    .Select(n => NetworkSpeedService.TryResolveInterfaceLuid(n.Id, out var luid) ? luid : 0UL)
                    .Where(luid => luid != 0)
                    .ToArray();
                // Another set of adapters gives another sum: no delta across the change.
                if (!luids.SequenceEqual(_adapterLuids)) _lastAllIn = _lastAllOut = -1;
                _adapterLuids = luids;
            }

            long bytesIn = 0, bytesOut = 0;
            foreach (var luid in _adapterLuids)
            {
                if (!NetworkSpeedService.TryReadInterfaceOctets(luid, out _, out var received, out var sent)) continue;
                bytesIn += received;
                bytesOut += sent;
            }
            var rate = _lastAllIn < 0 || elapsedSeconds <= 0
                ? (0d, 0d)
                : (Math.Max(0, bytesIn - _lastAllIn) / elapsedSeconds, Math.Max(0, bytesOut - _lastAllOut) / elapsedSeconds);
            (_lastAllIn, _lastAllOut) = (bytesIn, bytesOut);
            return rate;
        }
        catch { return (0, 0); }
    }

    private void SampleProcessIoCounters(double elapsed, Dictionary<string, double> downMap, Dictionary<string, double> upMap)
    {
        // Query active processes with established non-loopback network sockets
        var activePids = ProcessTrafficTracker.Instance.GetActivePids();
        if (activePids.Count == 0)
        {
            _lastIoCounters.Clear();
            _pidPathCache.Clear();
            return;
        }

        var activePidsSet = new HashSet<int>(activePids);

        // Remove cached PIDs that are no longer active network sockets. The path cache goes
        // too: once the PID is gone it may be reused by another program.
        foreach (var key in _lastIoCounters.Keys)
        {
            if (!activePidsSet.Contains(key))
            {
                _lastIoCounters.TryRemove(key, out _);
            }
        }
        foreach (var key in _pidPathCache.Keys)
        {
            if (!activePidsSet.Contains(key))
            {
                _pidPathCache.TryRemove(key, out _);
            }
        }

        foreach (var pid in activePids)
        {
            if (pid <= 4) continue;
            try
            {
                // Limited query access also opens protected processes (e.g. MsMpEng), which refuse Process.Handle.
                using var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
                if (handle.IsInvalid) continue;

                // shortcut: counts all process I/O (disk too), not only network; only used without admin rights, where the trace is refused.
                if (GetProcessIoCounters(handle, out var io))
                {
                    // A PID reused within the second belongs to another program: its counters are no delta of the old ones.
                    var start = GetProcessTimes(handle, out var created, out _, out _, out _) ? created : 0;
                    if (_lastIoCounters.TryGetValue(pid, out var last) && last.Start == start)
                    {
                        if (io.ReadTransferCount >= last.ReadTransfer && io.WriteTransferCount >= last.WriteTransfer)
                        {
                            ulong deltaRead = io.ReadTransferCount - last.ReadTransfer;
                            ulong deltaWrite = io.WriteTransferCount - last.WriteTransfer;

                            if (deltaRead > 64 || deltaWrite > 64)
                            {
                                var path = ResolvePidToPath(pid);
                                if (!string.IsNullOrWhiteSpace(path))
                                {
                                    if (deltaRead > 64)
                                        downMap[path] = downMap.GetValueOrDefault(path) + (deltaRead / elapsed);
                                    if (deltaWrite > 64)
                                        upMap[path] = upMap.GetValueOrDefault(path) + (deltaWrite / elapsed);
                                }
                            }
                        }
                    }
                    _lastIoCounters[pid] = (io.ReadTransferCount, io.WriteTransferCount, start);
                }
            }
            catch { }
        }
    }

    /// <summary>The Windows kernel, under the name its rule carries: file shares and drivers send from it, it has no file.</summary>
    internal const string SystemName = "System";

    internal string? TracePath(int pid) => pid == 4 ? SystemName : pid > 4 ? ResolvePidToPath(pid) : null;

    internal string? ResolvePidToPath(int pid)
    {
        // The start time tells a reused PID from the program the path was cached for; 0 once it has exited,
        // when the bytes of its last second are still to count.
        var start = ProcessIdentity.GetStartTime(pid);
        if (_pidPathCache.TryGetValue(pid, out var cached) && (cached.Start == start || start == 0) && DateTime.UtcNow - cached.CachedAt <= PidPathCacheTtl)
        {
            return cached.Path;
        }

        string? path = null;
        try
        {
            path = ProcessIdentity.GetImagePath(pid);
            if (path != null && HostAppResolver.TryResolveHost(pid, path, out var hostPath, out _))
            {
                path = hostPath;
            }
        }
        catch { }

        _pidPathCache[pid] = (path, DateTime.UtcNow, start);
        return path;
    }

    #region Win32 P/Invoke

    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetProcessIoCounters(SafeProcessHandle hProcess, out IO_COUNTERS lpIoCounters);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle hProcess, out long creation, out long exit, out long kernel, out long user);

    #endregion

    public void Dispose()
    {
        Stop();
        _aggregationTimer.Dispose();
    }
}
