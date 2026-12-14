using GimboWall.Common.Geo;
using GimboWall.UI;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class Fixes211bUiTests
{
    [Fact]
    public void AnExpiryYearsAheadShowsTheDate()
    {
        var now = DateTime.UtcNow;
        var end = now.AddYears(10);
        Assert.Contains(end.ToLocalTime().Year.ToString(), AppRuleRow.FormatExpiry(end, now));
    }

    [Fact]
    public void AnExpiryLaterTodayShowsOnlyTheTime()
    {
        var now = DateTime.UtcNow;
        Assert.DoesNotContain(now.ToLocalTime().Year.ToString(), AppRuleRow.FormatExpiry(now.AddHours(2), now));
    }

    [Fact]
    public void TheCountryIsNotBorrowedFromAnotherProgramWithTheSameFileName()
    {
        var tracker = ProcessTrafficTracker.Instance;
        tracker.RecordActivity(@"C:\VendorA\fixes211b-updater.exe", "192.168.1.10", 443);
        Assert.Equal(GeoKind.Local, tracker.GetGeo(@"C:\VendorA\fixes211b-updater.exe").Kind);
        Assert.Equal(GeoResult.Unknown, tracker.GetGeo(@"C:\VendorB\fixes211b-updater.exe"));
    }
}
