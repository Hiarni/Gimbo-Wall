using GimboWall.UI.Services;

namespace GimboWall.UI.Views;

/// <summary>Received and sent bytes of one program.</summary>
public sealed record VolumeRow(string AppPath, long Down, long Up)
{
    public long Total => Down + Up;
}

public sealed class VolumeSummary
{
    public long Down { get; init; }
    public long Up { get; init; }
    public long Total => Down + Up;
    /// <summary>The full hours of the period and the same hours of the period before; null when that was not recorded.</summary>
    public (long Now, long Before)? Compared { get; init; }
    public List<VolumeRow> Apps { get; init; } = new();
    /// <summary>Paths of all programs of the period, also when only one was counted.</summary>
    public List<string> Programs { get; init; } = new();
    public List<TimelineBucket> Timeline { get; init; } = new();
    /// <summary>First recorded hour, when it lies within the period: the numbers cover only the time since.</summary>
    public DateTime? Since { get; init; }

    internal bool SameAs(VolumeSummary other) => Down == other.Down && Up == other.Up && Compared == other.Compared && Since == other.Since
        && Apps.SequenceEqual(other.Apps) && Timeline.SequenceEqual(other.Timeline);
}

/// <summary>Adds up the recorded bytes for the statistics page; no WPF.</summary>
public static class VolumeStats
{
    /// <summary>The first hour with bytes: the others only say that the program was seen.</summary>
    public static DateTime? Since(IEnumerable<TrafficSlot> slots) => slots.Where(s => s.Down > 0 || s.Up > 0).Min(s => (DateTime?)s.Start);

    /// <param name="program">Only this program (<see cref="LogStats.ProgramKey"/>); null for all.</param>
    public static VolumeSummary Compute(IReadOnlyList<TrafficSlot> slots, StatPeriod period, DateTime now, int top, string? program = null)
    {
        // An hour ahead was recorded while the clock was wrong: it would count in every period until it is reached.
        slots = slots.Where(s => (s.Down > 0 || s.Up > 0) && s.Start <= now).ToList();
        var cutoff = LogStats.Cutoff(period, now);
        var first = Since(slots);
        var mine = program == null ? slots : slots.Where(s => s.Key.Equals(program, StringComparison.OrdinalIgnoreCase)).ToList();
        var inPeriod = mine.Where(s => s.Start >= cutoff).ToList();

        (long, long)? compared = null;
        if (LogStats.Previous(period, now) is { } before && first <= before.From)
        {
            // Hours are the smallest unit: the one still running counts on neither side.
            var hour = now.Date.AddHours(now.Hour);
            compared = (inPeriod.Where(s => s.Start < hour).Sum(s => s.Down + s.Up),
                mine.Where(s => s.Start >= before.From && s.Start < before.From + (hour - cutoff)).Sum(s => s.Down + s.Up));
        }

        return new VolumeSummary
        {
            Down = inPeriod.Sum(s => s.Down),
            Up = inPeriod.Sum(s => s.Up),
            Compared = compared,
            Apps = inPeriod.GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => new VolumeRow(g.MaxBy(s => s.Start)!.AppPath, g.Sum(s => s.Down), g.Sum(s => s.Up)))
                .OrderByDescending(r => r.Total).ThenBy(r => r.AppPath, StringComparer.OrdinalIgnoreCase).Take(top).ToList(),
            Programs = slots.Where(s => s.Start >= cutoff).GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase).Select(g => g.MaxBy(s => s.Start)!.AppPath).ToList(),
            Timeline = LogStats.Bars(inPeriod.Select(s => (s.Start, s.Down, s.Up)).ToList(), period, now).Buckets,
            Since = first > cutoff ? first : null,
        };
    }
}
