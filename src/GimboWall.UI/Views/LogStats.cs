using System.Globalization;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.UI.Services;

namespace GimboWall.UI.Views;

public enum StatPeriod
{
    Today,
    Last24Hours,
    Last7Days,
    Last30Days,
    AllTime
}

public enum StatVerdictFilter
{
    All,
    BlockedOnly,
    AllowedOnly
}

/// <summary>One bar of the timeline: an hour or a day. For the data volume: received and sent bytes.</summary>
public sealed record TimelineBucket(DateTime Start, long Allowed, long Blocked);

/// <summary>What the connections list is narrowed to; Country is an ISO code, Port the one that names the service.</summary>
public sealed record LogScope(string? App = null, string? Address = null, string? Country = null, int Port = 0);

/// <summary>One line of a top list. Distinct counts programs or targets, depending on the list.</summary>
public sealed record RankRow(string Key, string Name, string AppPath, int Count, int Distinct, DateTime First);

public sealed class LogSummary
{
    public int Total { get; init; }
    public int Blocked { get; init; }
    /// <summary>The same stretch of time before the period; null when the log does not reach back that far.</summary>
    public (int Total, int Blocked)? Before { get; init; }
    public int Outbound { get; init; }
    public int UniqueIps { get; init; }
    public int UniqueApps { get; init; }
    public int UniqueCountries { get; init; }
    public List<RankRow> Apps { get; init; } = new();
    /// <summary>Every program of the period, also while the page shows a single one.</summary>
    public List<RankRow> Programs { get; init; } = new();
    public List<(GeoResult Geo, int Count)> Countries { get; init; } = new();
    public List<RankRow> Services { get; init; } = new();
    public List<RankRow> Targets { get; init; } = new();
    public List<RankRow> MostBlocked { get; init; } = new();
    public List<RankRow> NewApps { get; init; } = new();
    public List<TimelineBucket> Timeline { get; init; } = new();
    public bool Hourly { get; init; }
}

/// <summary>Pure aggregation of the connection log for the statistics and the connections list; no WPF.</summary>
public static class LogStats
{
    /// <summary>
    /// Identity of a program across updates: a Store/MSIX app by its package family (its versioned folder
    /// changes, the rule keeps the old path, see RuleStore.TryGet), anything else by its path.
    /// </summary>
    public static string ProgramKey(string path) =>
        // WebView2 and Defender live in a folder per version, like their rules they stay one program across updates.
        RuleStore.StableWebViewPath(path) ?? RuleStore.StableDefenderPath(path)
        // The cheap check skips the full-path work for the many non-package entries of the log.
        ?? (path.Contains("Apps\\", StringComparison.OrdinalIgnoreCase) && PackagePath.TryGetFamilyName(path, out var family) ? family : path);

    public static bool SameApp(string a, string b) =>
        a.Equals(b, StringComparison.OrdinalIgnoreCase) || ProgramKey(a).Equals(ProgramKey(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Start of a period. Periods are whole hours or days, so they line up with the timeline bars.</summary>
    public static DateTime Cutoff(StatPeriod period, DateTime now) => period switch
    {
        StatPeriod.Today => now.Date,
        StatPeriod.Last24Hours => FloorHour(now).AddHours(-23),
        StatPeriod.Last7Days => now.Date.AddDays(-6),
        StatPeriod.Last30Days => now.Date.AddDays(-29),
        _ => DateTime.MinValue
    };

    /// <summary>The time a period is compared with: as long as what has passed of it, just before. Null for 30 days and all time,
    /// the log keeps nothing older.</summary>
    public static (DateTime From, DateTime To)? Previous(StatPeriod period, DateTime now)
    {
        var days = period switch { StatPeriod.Today or StatPeriod.Last24Hours => 1, StatPeriod.Last7Days => 7, _ => 0 };
        return days == 0 ? null : (Cutoff(period, now).AddDays(-days), now.AddDays(-days));
    }

    /// <summary>"▲ 23 % vs. yesterday"; empty without anything to compare with.</summary>
    public static string ChangeText(long current, long before, StatPeriod period)
    {
        if (before <= 0) return "";
        var percent = Math.Round((current - before) * 100.0 / before);
        var arrow = percent > 0 ? "▲ " : percent < 0 ? "▼ " : "± ";
        return Strings.T(period switch
        {
            StatPeriod.Today => "StatsVsYesterday",
            StatPeriod.Last24Hours => "StatsVs24h",
            _ => "StatsVs7d"
        }, arrow + Math.Abs(percent).ToString("N0", UiCulture));
    }

    public static bool Passes(ConnectionLogEntry e, StatVerdictFilter filter) => filter switch
    {
        StatVerdictFilter.BlockedOnly => e.Verdict == Verdict.Block,
        StatVerdictFilter.AllowedOnly => e.Verdict == Verdict.Allow,
        _ => true
    };

    // Per program, not per Store app version: an update must not split it or make it "new".
    public static string AppKey(ConnectionLogEntry e) => string.IsNullOrWhiteSpace(e.AppPath) ? e.DisplayName : ProgramKey(e.AppPath);

    /// <summary>The port that names the service: the local one for inbound, where the service runs here.</summary>
    public static int ServicePort(ConnectionLogEntry e) => e.Direction == Direction.Inbound && e.LocalPort > 0 ? e.LocalPort : e.RemotePort;

    private static DateTime FloorHour(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Kind);

    private sealed class Tally
    {
        public string Name = "";
        public string AppPath = "";
        public int Count;
        public readonly HashSet<string> Distinct = new(StringComparer.OrdinalIgnoreCase);
    }

    private static void Add(Dictionary<string, Tally> map, string key, string name, string appPath, string distinct)
    {
        if (!map.TryGetValue(key, out var t)) map[key] = t = new Tally { Name = name, AppPath = appPath };
        else
        {
            // Block events report the path in lower case; a name with its real casing wins.
            if (t.Name == t.Name.ToLowerInvariant() && name != name.ToLowerInvariant()) t.Name = name;
            // The log reads oldest first: a program in a folder per version (WebView2) shows its newest, still existing path,
            // with the name that goes with it (a package groups several programs).
            if (!string.IsNullOrEmpty(appPath) && !appPath.Equals(t.AppPath, StringComparison.OrdinalIgnoreCase))
            {
                t.AppPath = appPath;
                if (!string.IsNullOrEmpty(name) && !name.Equals(t.Name, StringComparison.OrdinalIgnoreCase)) t.Name = name;
            }
        }
        t.Count++;
        if (!string.IsNullOrEmpty(distinct)) t.Distinct.Add(distinct);
    }

    private static List<RankRow> Top(Dictionary<string, Tally> map, int top) => map
        .OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Take(top)
        .Select(kv => new RankRow(kv.Key, kv.Value.Name, kv.Value.AppPath, kv.Value.Count, kv.Value.Distinct.Count, default))
        .ToList();

    /// <summary>Counts everything the statistics page shows in one pass over the log.</summary>
    /// <param name="rules">The log is trimmed after 30 days and at 20 MB: a rule's age keeps a long-known program from counting as new.</param>
    /// <param name="program">Only this program (its <see cref="AppKey"/>); null for all.</param>
    public static LogSummary Compute(IReadOnlyList<ConnectionLogEntry> entries, StatPeriod period, StatVerdictFilter filter, DateTime now, int top = 5,
        IEnumerable<AppRule>? rules = null, string? program = null)
    {
        var cutoff = Cutoff(period, now);
        var previous = Previous(period, now);
        int total = 0, blocked = 0, outbound = 0, totalBefore = 0, blockedBefore = 0;
        var ips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var apps = new Dictionary<string, Tally>(StringComparer.OrdinalIgnoreCase);
        var countries = new Dictionary<string, (GeoResult Geo, int Count)>(StringComparer.OrdinalIgnoreCase);
        var services = new Dictionary<string, Tally>(StringComparer.Ordinal);
        var targets = new Dictionary<string, Tally>(StringComparer.OrdinalIgnoreCase);
        var blockedApps = new Dictionary<string, Tally>(StringComparer.OrdinalIgnoreCase);
        var firstSeen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var withRule = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var logStart = DateTime.MaxValue;
        foreach (var rule in rules ?? [])
        {
            var key = ProgramKey(rule.AppPath);
            withRule.Add(key);
            var created = rule.CreatedAt.ToLocalTime();
            if (!firstSeen.TryGetValue(key, out var known) || created < known) firstSeen[key] = created;
        }
        var inPeriod = new List<ConnectionLogEntry>();

        foreach (var e in entries)
        {
            var app = AppKey(e);
            if (e.Timestamp < logStart) logStart = e.Timestamp;
            // First appearance over the whole log, whatever the filters, for "new in this period".
            if (!firstSeen.TryGetValue(app, out var first) || e.Timestamp < first) firstSeen[app] = e.Timestamp;

            if (!Passes(e, filter)) continue;
            var wanted = program == null || app.Equals(program, StringComparison.OrdinalIgnoreCase);
            if (e.Timestamp < cutoff)
            {
                if (wanted && previous is { } p && e.Timestamp >= p.From && e.Timestamp < p.To)
                {
                    totalBefore++;
                    if (e.Verdict == Verdict.Block) blockedBefore++;
                }
                continue;
            }
            Add(apps, app, e.DisplayName, e.AppPath, "");
            if (!wanted) continue;
            inPeriod.Add(e);
            total++;
            if (e.Verdict == Verdict.Block) blocked++;
            if (e.Direction == Direction.Outbound) outbound++;
            if (!string.IsNullOrEmpty(e.RemoteAddress)) ips.Add(e.RemoteAddress);

            var port = ServicePort(e);
            if (port > 0) Add(services, port.ToString(CultureInfo.InvariantCulture), "", "", app);
            if (!string.IsNullOrEmpty(e.RemoteAddress)) Add(targets, e.RemoteAddress, e.RemoteAddress, "", app);
            if (e.Verdict == Verdict.Block) Add(blockedApps, app, e.DisplayName, e.AppPath, e.RemoteAddress);

            if (e.Geo.HasCountry && e.Geo.Iso2 is { Length: 2 } iso)
                countries[iso] = countries.TryGetValue(iso, out var c) ? (c.Geo, c.Count + 1) : (e.Geo, 1);
        }

        // A log trimmed by size starts at some time: a program without a rule seen in its first 24 hours may be much older
        // (svchost, Defender). By time, not date: also when the log starts just before the cutoff (23:30 the day before "today").
        var newApps = apps
            .Where(kv => firstSeen[kv.Key] >= cutoff
                && (withRule.Contains(kv.Key) || firstSeen[kv.Key] >= logStart.AddDays(1)))
            .OrderByDescending(kv => firstSeen[kv.Key]).Take(top)
            .Select(kv => new RankRow(kv.Key, kv.Value.Name, kv.Value.AppPath, kv.Value.Count, 0, firstSeen[kv.Key]))
            .ToList();

        var (timeline, hourly) = Timeline(inPeriod, period, now);
        return new LogSummary
        {
            Total = total,
            Blocked = blocked,
            Before = previous is { } window && logStart <= window.From ? (totalBefore, blockedBefore) : null,
            Outbound = outbound,
            UniqueIps = ips.Count,
            UniqueApps = apps.Count,
            UniqueCountries = countries.Count,
            Apps = Top(apps, top),
            Programs = Top(apps, int.MaxValue),
            Countries = countries.Values.OrderByDescending(c => c.Count).Take(top).ToList(),
            Services = Top(services, top),
            Targets = Top(targets, top),
            MostBlocked = Top(blockedApps, top),
            NewApps = newApps,
            Timeline = timeline,
            Hourly = hourly,
        };
    }

    /// <summary>Events per hour for today and 24 hours, per day for longer periods.</summary>
    public static (List<TimelineBucket> Buckets, bool Hourly) Timeline(IReadOnlyCollection<ConnectionLogEntry> entries, StatPeriod period, DateTime now) =>
        Bars(entries.Select(e => e.Verdict == Verdict.Block ? (e.Timestamp, 0L, 1L) : (e.Timestamp, 1L, 0L)).ToList(), period, now);

    /// <summary>Two amounts per hour or day, stacked in one bar.</summary>
    internal static (List<TimelineBucket> Buckets, bool Hourly) Bars(IReadOnlyCollection<(DateTime Time, long First, long Second)> items, StatPeriod period, DateTime now)
    {
        var hourly = period is StatPeriod.Today or StatPeriod.Last24Hours;
        DateTime start;
        int count;
        if (hourly)
        {
            start = Cutoff(period, now);
            count = 24;
        }
        else if (period == StatPeriod.AllTime)
        {
            if (items.Count == 0) return (new List<TimelineBucket>(), false);
            // The log keeps about a month; the cap only guards against a far-off stray timestamp.
            start = items.Min(e => e.Time).Date;
            if (start < now.Date.AddDays(-365)) start = now.Date.AddDays(-365);
            if (start > now.Date) start = now.Date; // every entry lies ahead after the clock was set back
            count = (now.Date - start).Days + 1;
        }
        else
        {
            start = Cutoff(period, now);
            count = period == StatPeriod.Last7Days ? 7 : 30;
        }

        var firsts = new long[count];
        var seconds = new long[count];
        foreach (var (time, first, second) in items)
        {
            var index = hourly ? (int)Math.Floor((time - start).TotalHours) : (time.Date - start).Days;
            if (index < 0 || index >= count) continue;
            firsts[index] += first;
            seconds[index] += second;
        }

        var buckets = new List<TimelineBucket>(count);
        for (int i = 0; i < count; i++)
            buckets.Add(new TimelineBucket(hourly ? start.AddHours(i) : start.AddDays(i), firsts[i], seconds[i]));
        return (buckets, hourly);
    }

    public static CultureInfo UiCulture => CultureInfo.GetCultureInfo(Strings.Current == Lang.De ? "de-DE" : "en-US");

    /// <summary>"Today", "Yesterday" or the date, for the day groups of the connections list.</summary>
    public static string DayLabel(DateTime day, DateTime now)
    {
        if (day.Date == now.Date) return Strings.T("LogToday");
        if (day.Date == now.Date.AddDays(-1)) return Strings.T("LogYesterday");
        var de = Strings.Current == Lang.De;
        var format = day.Year == now.Year ? (de ? "dddd, d. MMMM" : "dddd, MMMM d") : (de ? "dddd, d. MMMM yyyy" : "dddd, MMMM d, yyyy");
        return day.ToString(format, UiCulture);
    }

    /// <summary>"just now", "5 min ago", "3 h ago" or "on 12/11/2026".</summary>
    public static string Ago(DateTime then, DateTime now)
    {
        var span = now - then;
        if (span.TotalMinutes < 1) return Strings.T("AgoJustNow");
        if (span.TotalHours < 1) return Strings.T("AgoMinutes", (int)span.TotalMinutes);
        if (span.TotalDays < 1) return Strings.T("AgoHours", (int)span.TotalHours);
        return Strings.T("AgoOn", then.ToString("d", UiCulture));
    }

    internal static readonly TimeSpan IdleAfter = TimeSpan.FromDays(30);

    /// <summary>Allowed programs that have not been online for 30 days: permissions that may no longer be needed.</summary>
    /// <param name="trafficSinceUtc">Start of the recording (<see cref="TrafficHistory.RecordingSince"/>).
    /// If that is shorter, "not seen" says nothing, and nothing is returned.</param>
    internal static HashSet<string> IdleRules(IEnumerable<AppRule> rules, Func<AppRule, DateTime?> lastActiveUtc, DateTime? trafficSinceUtc, DateTime nowUtc)
    {
        var idle = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var limit = nowUtc - IdleAfter;
        if (!(trafficSinceUtc <= limit)) return idle;
        foreach (var rule in rules)
            if (rule.Verdict == Verdict.Allow && rule.CreatedAt.ToUniversalTime() < limit && !(lastActiveUtc(rule) > limit))
                idle.Add(rule.AppPath);
        return idle;
    }

    /// <summary>Whatever knows of the program counts: the log, this session, and the data volume (a connection that stays open for days is logged once).</summary>
    /// <param name="lastSeenUtc">Last line of the log per <see cref="ProgramKey"/>.</param>
    /// <param name="withSession">Adds what this session knows of the rule to the time known so far.</param>
    internal static HashSet<string> IdleRules(IEnumerable<AppRule> rules, Dictionary<string, DateTime> lastSeenUtc, TrafficHistory history, DateTime now,
        Func<AppRule, DateTime?, DateTime?> withSession)
    {
        var traffic = history.Snapshot().Where(s => s.Start <= now).GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(s => s.Start).ToUniversalTime(), StringComparer.OrdinalIgnoreCase);
        return IdleRules(rules, rule =>
        {
            var key = ProgramKey(rule.AppPath);
            DateTime? seen = lastSeenUtc.TryGetValue(key, out var logged) ? logged : null;
            if (traffic.TryGetValue(key, out var moved) && !(seen > moved)) seen = moved;
            return withSession(rule, seen);
        }, history.RecordingSince(now)?.ToUniversalTime(), now.ToUniversalTime());
    }

    /// <summary>The last seven days of one program: bars per day, totals and its newest connection.</summary>
    public static (List<TimelineBucket> Days, int Total, int Blocked, ConnectionLogEntry? Last) AppWeek(
        IReadOnlyList<ConnectionLogEntry> entries, string appPath, DateTime now)
    {
        var cutoff = Cutoff(StatPeriod.Last7Days, now);
        var mine = entries.Where(e => e.Timestamp >= cutoff && SameApp(e.AppPath, appPath)).ToList();
        var (days, _) = Timeline(mine, StatPeriod.Last7Days, now);
        return (days, (int)days.Sum(d => d.Allowed + d.Blocked), (int)days.Sum(d => d.Blocked), mine.MaxBy(e => e.Timestamp));
    }

    /// <summary>Today's allowed and blocked connections and the newest blocked one of any day.</summary>
    public static (int Allowed, int Blocked, ConnectionLogEntry? LastBlocked) Today(IReadOnlyList<ConnectionLogEntry> entries, DateTime now)
    {
        int allowed = 0, blocked = 0;
        ConnectionLogEntry? last = null;
        foreach (var e in entries)
        {
            var isBlock = e.Verdict == Verdict.Block;
            if (isBlock && (last == null || e.Timestamp >= last.Timestamp)) last = e;
            if (e.Timestamp.Date != now.Date) continue;
            if (isBlock) blocked++; else allowed++;
        }
        return (allowed, blocked, last);
    }
}
