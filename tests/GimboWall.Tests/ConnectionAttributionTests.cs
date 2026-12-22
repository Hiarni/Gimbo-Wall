using GimboWall.Service.Engine;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// A blocked connection has to be pinned on the right program: the right volume for the
/// NT device path, and only the same program when its connections are cut.
/// </summary>
public class ConnectionAttributionTests
{
    private static readonly Dictionary<string, string> Volumes = new(StringComparer.OrdinalIgnoreCase)
    {
        [@"\Device\HarddiskVolume1"] = "C:",
        [@"\Device\HarddiskVolume10"] = "D:",
    };

    [Theory]
    [InlineData(@"\Device\HarddiskVolume1\Apps\a.exe", @"C:\Apps\a.exe")]
    [InlineData(@"\device\harddiskvolume10\Apps\a.exe", @"D:\Apps\a.exe")]
    public void TheDevicePathMapsToItsOwnVolume(string device, string expected)
    {
        Assert.Equal(expected, WfpBlockWatcher.MapDevicePath(device, Volumes));
    }

    [Fact]
    public void AProgramOnANetworkShareGetsItsUncPath()
    {
        Assert.Equal(@"\\nas\tools\app.exe", WfpBlockWatcher.MapDevicePath(@"\device\mup\nas\tools\app.exe", Volumes));
    }

    [Theory]
    [InlineData(@"C:\Spiele\games\x.exe", @"C:\Spiele\games\x.exe")]
    [InlineData(@"C:\Other\y.exe", null)]
    [InlineData(null, null)]
    public void AVolumeWithoutLetterTakesThePathOfTheSameProcess(string? image, string? expected) =>
        Assert.Equal(expected, WfpBlockWatcher.MatchImagePath(@"\device\harddiskvolume9\games\x.exe", image));

    [Fact]
    public void AnUnknownVolumeIsNotGuessed()
    {
        Assert.Null(WfpBlockWatcher.MapDevicePath(@"\Device\HarddiskVolume3\Apps\a.exe", Volumes));
    }

    [Fact]
    public void OnlyTheSameProgramCountsAsTheSameApp()
    {
        Assert.True(ProcessIdentity.IsSameApp(@"C:\Apps\tool.exe", null, @"c:\apps\TOOL.exe", null));
        Assert.False(ProcessIdentity.IsSameApp(@"C:\Other\tool.exe", null, @"C:\Apps\tool.exe", null));
        Assert.False(ProcessIdentity.IsSameApp(null, null, @"C:\Apps\tool.exe", null));
    }

    [Fact]
    public void AStoreAppMatchesByItsPackageFamily()
    {
        Assert.True(ProcessIdentity.IsSameApp(@"C:\Program Files\WindowsApps\A_1.0_x64__abc\app.exe", "A_abc",
            @"C:\Program Files\WindowsApps\A_2.0_x64__abc\app.exe", "A_abc"));
        Assert.False(ProcessIdentity.IsSameApp(@"C:\Program Files\WindowsApps\B_1.0_x64__xyz\app.exe", "B_xyz",
            @"C:\Program Files\WindowsApps\A_2.0_x64__abc\app.exe", "A_abc"));
    }

    /// <summary>Inbound drops every second kept the 5-second slot, so the outbound block that heals a lost allow came late.</summary>
    [Fact]
    public void TheBlockThrottleKeepsTheDirectionsApart()
    {
        using var watcher = new WfpBlockWatcher();
        var t = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Inbound, t));
        Assert.True(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Outbound, t.AddSeconds(1)));
        Assert.False(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Inbound, t.AddSeconds(2)));
        Assert.True(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Inbound, t.AddSeconds(6)));
    }

    /// <summary>After the clock was set back every further block event was dropped: nobody was asked until it caught up.</summary>
    [Fact]
    public void AClockSetBackDoesNotMuteTheBlockEvents()
    {
        using var watcher = new WfpBlockWatcher();
        var t = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Outbound, t));
        Assert.True(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Outbound, t.AddHours(-1)));
        Assert.False(watcher.PassesThrottle(@"C:\A\a.exe", GimboWall.Common.Models.Direction.Outbound, t.AddHours(-1).AddSeconds(2)));
    }

    /// <summary>All WebView2 apps share one runtime path: a blocked app's helper took the slot of an allowed app's.</summary>
    [Fact]
    public void WebView2HelpersOfTwoAppsAreThrottledApart()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\EdgeWebView\Application");
        var runtime = Directory.Exists(folder)
            ? Directory.GetDirectories(folder).Select(d => Path.Combine(d, "msedgewebview2.exe")).FirstOrDefault(File.Exists)
            : null;
        if (runtime == null) return; // no WebView2 runtime on this machine
        using var watcher = new WfpBlockWatcher();
        var t = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(watcher.PassesThrottle(runtime, GimboWall.Common.Models.Direction.Outbound, t, 100));
        Assert.True(watcher.PassesThrottle(runtime, GimboWall.Common.Models.Direction.Outbound, t.AddSeconds(1), 200));
        Assert.False(watcher.PassesThrottle(runtime, GimboWall.Common.Models.Direction.Outbound, t.AddSeconds(2), 100));
    }
}
