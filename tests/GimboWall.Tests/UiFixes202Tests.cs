using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class UiFixes202Tests
{
    [Fact]
    public void AllTimeTimelineCopesWithEntriesThatAllLieInTheFuture()
    {
        var now = new DateTime(2026, 12, 13, 15, 30, 0);
        var entries = new List<ConnectionLogEntry>
        {
            new() { Timestamp = now.AddDays(3), AppPath = @"C:\a.exe", DisplayName = "a.exe", RemoteAddress = "1.1.1.1", RemotePort = 443 },
        };

        var (buckets, hourly) = LogStats.Timeline(entries, StatPeriod.AllTime, now);

        Assert.False(hourly);
        var today = Assert.Single(buckets);
        Assert.Equal(now.Date, today.Start);
        Assert.Equal(0, today.Allowed + today.Blocked);
    }
}
