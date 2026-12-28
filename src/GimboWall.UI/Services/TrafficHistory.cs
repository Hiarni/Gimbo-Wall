using System.Globalization;
using System.IO;
using System.Text.Json;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Service.Engine;
using GimboWall.UI.Views;

namespace GimboWall.UI.Services;

/// <summary>Bytes of one program in one hour (local time, as in the connection log).</summary>
public sealed record TrafficSlot(DateTime Start, string Key, string AppPath, long Down, long Up);

/// <summary>
/// Bytes per program and hour of the last 30 days, one small file per day: only today's is rewritten, and a damaged one costs
/// that day alone. Filled only from Windows' own trace; the I/O counters used without admin rights include the disk.
/// </summary>
public sealed class TrafficHistory
{
    public static TrafficHistory Instance { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "traffic"));

    internal const int KeepDays = 30;
    internal static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(5);
    private const string DayFormat = "yyyy-MM-dd";

    /// <summary>One program on one day, as stored under its path.</summary>
    internal sealed class AppDay
    {
        /// <summary>Hour of the day → received, sent.</summary>
        public Dictionary<int, long[]> Hours { get; set; } = new();
        /// <summary>Sent to the internet, without the home network: a backup to a NAS is no reason for a warning.</summary>
        public long InternetUp { get; set; }
        /// <summary>Its large upload has been reported today.</summary>
        public bool Reported { get; set; }
    }

    private sealed class Entry
    {
        public required string AppPath { get; set; }
        public required AppDay Data { get; init; }
    }

    private readonly string _dir;
    private readonly object _lock = new();
    private readonly Dictionary<DateTime, Dictionary<string, Entry>> _days = new();
    // Files not merged yet: until then the day must not be written, or what the file holds is lost.
    private readonly Dictionary<DateTime, string> _unread = new();
    private readonly HashSet<DateTime> _dirty = new();
    private bool _listed;
    private DateTime _lastSave = DateTime.MinValue;
    // When the recording without a gap began, and the newest log line NoteSeen has read. In a file of their own: the days themselves go after 30.
    private DateTime? _began, _noted;
    private bool _stateDirty;
    private const string StateFormat = "yyyy-MM-dd HH:mm:ss";
    private string StateFile => Path.Combine(_dir, "since.txt");

    internal TrafficHistory(string dir) => _dir = dir;

    public void Add(string appPath, long down, long up, long internetUp, DateTime now)
    {
        if (down <= 0 && up <= 0) return;
        lock (_lock)
        {
            var entry = EntryOf(now.Date, appPath);
            if (!entry.Data.Hours.TryGetValue(now.Hour, out var bytes)) entry.Data.Hours[now.Hour] = bytes = new long[2];
            bytes[0] += down;
            bytes[1] += up;
            entry.Data.InternetUp += internetUp;
            _dirty.Add(now.Date);
        }
    }

    /// <summary>
    /// The last day each program appears in the log, as an hour without bytes: the log is also trimmed by size and may forget
    /// it long before the 30 days are over, and a program that lived under a second was never measured.
    /// </summary>
    /// <param name="readLog">Called under the lock: clearing the log clears it first and this second, so no old line comes back.</param>
    public void NoteSeen(Func<IReadOnlyList<ConnectionLogEntry>> readLog, DateTime now)
    {
        lock (_lock)
        {
            ReadFiles();
            if (!_listed) return;
            var last = new Dictionary<string, ConnectionLogEntry>(StringComparer.OrdinalIgnoreCase);
            var log = readLog();
            // The service went on logging without the app, and what was read last is trimmed already: lines in between are lost unseen.
            if (log.Count > 0 && _noted <= now && log[0].Timestamp > _noted && log[0].Timestamp <= now) (_began, _stateDirty) = (log[0].Timestamp, true);
            foreach (var e in log)
            {
                if (string.IsNullOrEmpty(e.AppPath) || e.Timestamp > now || e.Timestamp.Date < now.Date.AddDays(-KeepDays)) continue;
                var key = LogStats.ProgramKey(e.AppPath);
                if (!last.TryGetValue(key, out var known) || e.Timestamp > known.Timestamp) last[key] = e;
            }
            if (last.Count > 0) (_noted, _stateDirty) = (last.Values.Max(e => e.Timestamp), true);
            foreach (var (key, e) in last)
            {
                var day = e.Timestamp.Date;
                if (_unread.ContainsKey(day) || (_days.TryGetValue(day, out var apps) && apps.ContainsKey(key))) continue;
                EntryOf(day, e.AppPath).Data.Hours[e.Timestamp.Hour] = new long[2];
                _dirty.Add(day);
            }
        }
    }

    /// <summary>Since when "not seen" means something: the start of the recording, null while fewer than seven of the last
    /// thirty days hold any traffic (a new installation, or the PC was off for weeks and everything looks unused).</summary>
    public DateTime? RecordingSince(DateTime now)
    {
        lock (_lock)
        {
            ReadFiles();
            SetBegan();
            return _days.Count(d => d.Key >= now.Date.AddDays(-KeepDays) && d.Key <= now.Date && HasBytes(d.Value)) >= MinDays ? _began : null;
        }
    }

    private const int MinDays = 7;

    private static bool HasBytes(Dictionary<string, Entry> apps) => apps.Values.Any(a => a.Data.Hours.Values.Any(b => b[0] > 0 || b[1] > 0));

    private void SetBegan()
    {
        // Once known it stays, also when it lies ahead: the clock is behind then, and what it calls today must not become the start.
        if (!_listed || _unread.Count > 0 || _began != null) return;
        var days = _days.Where(d => HasBytes(d.Value)).Select(d => d.Key).ToList();
        if (days.Count > 0) (_began, _stateDirty) = (days.Min(), true);
    }

    private Entry EntryOf(DateTime day, string appPath)
    {
        if (!_days.TryGetValue(day, out var apps)) _days[day] = apps = new(StringComparer.OrdinalIgnoreCase);
        var key = LogStats.ProgramKey(appPath);
        if (!apps.TryGetValue(key, out var entry)) apps[key] = entry = new Entry { AppPath = appPath, Data = new AppDay() };
        entry.AppPath = appPath; // a program in a folder per version: the newest path still exists
        return entry;
    }

    /// <summary>Everything recorded, oldest day first; the first call reads the files. Hours without bytes come from <see cref="NoteSeen"/>.</summary>
    public IReadOnlyList<TrafficSlot> Snapshot()
    {
        lock (_lock)
        {
            ReadFiles();
            return _days.OrderBy(d => d.Key)
                .SelectMany(d => d.Value.SelectMany(a => a.Value.Data.Hours
                    .Select(h => new TrafficSlot(d.Key.AddHours(h.Key), a.Key, a.Value.AppPath, h.Value[0], h.Value[1]))))
                .ToList();
        }
    }

    /// <summary>Programs that sent more than the limit to the internet in one day and were not reported yet; each is returned once a day.</summary>
    public IReadOnlyList<(string AppPath, long Bytes)> TakeLargeUploads(long limit, DateTime now)
    {
        lock (_lock)
        {
            ReadFiles();
            if (!_listed) return [];
            var found = new List<Entry>();
            // Right after midnight also yesterday: its last seconds came after the last check.
            foreach (var day in new[] { now.AddMinutes(-5).Date, now.Date }.Distinct())
            {
                // The file still held by a scanner: what it already reported is not known yet.
                if (_unread.ContainsKey(day) || !_days.TryGetValue(day, out var apps)) continue;
                foreach (var a in apps.Values.Where(a => !a.Data.Reported && a.Data.InternetUp >= limit))
                {
                    a.Data.Reported = true;
                    found.Add(a);
                    _dirty.Add(day);
                }
            }
            if (found.Count > 0) Save(now); // a crash before the next save would report it again
            return found.Select(a => (a.AppPath, a.Data.InternetUp)).ToList();
        }
    }

    public void SaveIfDue(DateTime now)
    {
        // Also when the clock was set back.
        if ((now - _lastSave).Duration() >= SaveEvery) Save(now);
    }

    public void Save(DateTime now)
    {
        lock (_lock)
        {
            _lastSave = now;
            ReadFiles();
            if (!_listed) return; // a day already on disk would be overwritten
            foreach (var day in _dirty.Where(d => !_unread.ContainsKey(d)).ToList())
            {
                try
                {
                    var data = _days.TryGetValue(day, out var apps)
                        ? apps.Values.ToDictionary(a => a.AppPath, a => a.Data)
                        : new();
                    AtomicFile.WriteAllText(FileOf(day), JsonSerializer.Serialize(data));
                    _dirty.Remove(day);
                }
                catch (Exception ex) { App.LogError(nameof(TrafficHistory), ex); }
            }
            SetBegan();
            if (_stateDirty)
            {
                try
                {
                    string Text(DateTime? at) => at?.ToString(StateFormat, CultureInfo.InvariantCulture) ?? "";
                    AtomicFile.WriteAllText(StateFile, $"{Text(_began)}|{Text(_noted)}");
                    _stateDirty = false;
                }
                catch (Exception ex) { App.LogError(nameof(TrafficHistory), ex); }
            }
            if (ClockGuard.IsFarAhead(now)) return;
            foreach (var old in _days.Keys.Where(d => d < now.Date.AddDays(-KeepDays)).ToList())
            {
                _days.Remove(old);
                _unread.Remove(old);
                _dirty.Remove(old);
                try { File.Delete(FileOf(old)); }
                catch (Exception ex) { App.LogError(nameof(TrafficHistory), ex); }
            }
        }
    }

    /// <summary>Forgets everything, in memory and on disk.</summary>
    /// <returns>False when a file could not be deleted.</returns>
    public bool Clear()
    {
        lock (_lock)
        {
            _days.Clear();
            _unread.Clear();
            _dirty.Clear();
            (_began, _noted, _stateDirty) = (null, null, false);
            try
            {
                if (Directory.Exists(_dir))
                    foreach (var file in Directory.GetFiles(_dir)) File.Delete(file);
                return true;
            }
            catch (Exception ex)
            {
                App.LogError(nameof(TrafficHistory), ex);
                _listed = false; // what is left is read again
                return false;
            }
        }
    }

    private string FileOf(DateTime day) => Path.Combine(_dir, day.ToString(DayFormat, CultureInfo.InvariantCulture) + ".json");

    private void ReadFiles()
    {
        if (!_listed)
        {
            try
            {
                if (Directory.Exists(_dir))
                {
                    AtomicFile.DeleteLeftovers(_dir);
                    // Before the days: when it is held, everything is tried again, and days already listed would count twice.
                    if (File.Exists(StateFile) && File.ReadAllText(StateFile).Split('|') is [var began, var noted])
                    {
                        static DateTime? Parse(string text) =>
                            DateTime.TryParseExact(text, StateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
                        (_began, _noted) = (Parse(began), Parse(noted));
                    }
                    foreach (var file in Directory.GetFiles(_dir, "*.json"))
                        if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                            _unread[day] = file;
                }
                _listed = true;
            }
            catch (Exception ex) { App.LogError(nameof(TrafficHistory), ex); }
        }
        foreach (var (day, file) in _unread.ToList())
        {
            Dictionary<string, AppDay?>? stored = null;
            try { stored = JsonSerializer.Deserialize<Dictionary<string, AppDay?>>(File.ReadAllText(file)); }
            catch (JsonException) { } // cut off or edited: nothing to save from it
            catch (FileNotFoundException) { }
            catch (Exception) { continue; } // held or refused: tried again next time
            _unread.Remove(day);
            _days.TryAdd(day, new(StringComparer.OrdinalIgnoreCase)); // also a damaged one, or it is never cleaned up
            foreach (var (path, data) in stored ?? new()) if (data != null) Merge(day, path, data);
        }
    }

    private void Merge(DateTime day, string path, AppDay stored)
    {
        var known = _days.TryGetValue(day, out var apps) && apps.TryGetValue(LogStats.ProgramKey(path), out var e) ? e.AppPath : path;
        var entry = EntryOf(day, path);
        entry.AppPath = known; // counted before the file could be read: newer than what it says
        entry.Data.InternetUp += Math.Max(0, stored.InternetUp);
        entry.Data.Reported |= stored.Reported;
        foreach (var (hour, bytes) in stored.Hours ?? new())
        {
            if (hour is < 0 or > 23 || bytes is not { Length: 2 }) continue;
            if (!entry.Data.Hours.TryGetValue(hour, out var sum)) entry.Data.Hours[hour] = sum = new long[2];
            sum[0] += Math.Max(0, bytes[0]);
            sum[1] += Math.Max(0, bytes[1]);
        }
    }
}
