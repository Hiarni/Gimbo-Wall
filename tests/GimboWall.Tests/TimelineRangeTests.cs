using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>A click on a timeline bar opens the connections of exactly that hour or day.</summary>
public class TimelineRangeTests
{
    [Fact]
    public void HourBarCoversOneHourAndDayBarOneDay()
    {
        var start = new DateTime(2026, 12, 13, 14, 0, 0);
        Assert.Equal((start, start.AddHours(1)), TimelineChart.RangeOf(new TimelineBucket(start, 1, 0), hourly: true));
        Assert.Equal((start.Date, start.Date.AddDays(1)), TimelineChart.RangeOf(new TimelineBucket(start.Date, 1, 0), hourly: false));
    }

    [Fact]
    public void RangeIncludesTheStartAndExcludesTheEnd()
    {
        var from = new DateTime(2026, 12, 13, 14, 0, 0);
        var to = from.AddHours(1);
        Assert.True(ConnectionsLogView.InRange(from, from, to));
        Assert.True(ConnectionsLogView.InRange(to.AddTicks(-1), from, to));
        Assert.False(ConnectionsLogView.InRange(to, from, to));
        Assert.False(ConnectionsLogView.InRange(from.AddTicks(-1), from, to));
    }

    [Fact]
    public void EveryEntryOfABarFallsIntoItsRange()
    {
        // The bars count an entry at 14:59:59 into 14:00 and one at 15:00 into 15:00; the ranges must agree.
        var now = new DateTime(2026, 12, 13, 15, 30, 0);
        var entries = new[]
        {
            new GimboWall.Service.Engine.ConnectionLogEntry { Timestamp = new DateTime(2026, 12, 13, 14, 59, 59) },
            new GimboWall.Service.Engine.ConnectionLogEntry { Timestamp = new DateTime(2026, 12, 13, 15, 0, 0) },
        };
        foreach (var (period, hourly) in new[] { (StatPeriod.Today, true), (StatPeriod.Last7Days, false) })
        {
            var (buckets, isHourly) = LogStats.Timeline(entries, period, now);
            Assert.Equal(hourly, isHourly);
            foreach (var b in buckets)
            {
                var (from, to) = TimelineChart.RangeOf(b, isHourly);
                Assert.Equal(b.Allowed + b.Blocked, entries.Count(e => ConnectionsLogView.InRange(e.Timestamp, from, to)));
            }
        }
    }
}
