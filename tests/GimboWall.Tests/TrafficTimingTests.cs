using System.Diagnostics;
using GimboWall.Service.Wfp;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class TrafficTimingTests
{
    /// <summary>With the clock set back an hour, the last activity lay in the future and the LED stayed lit for that hour.</summary>
    [Fact]
    public void AnActivityInTheFutureIsNotRecent()
    {
        Assert.False(ProcessTrafficTracker.IsRecent(DateTime.UtcNow.AddHours(1), 3.5));
        Assert.True(ProcessTrafficTracker.IsRecent(DateTime.UtcNow.AddSeconds(-1), 3.5));
        Assert.False(ProcessTrafficTracker.IsRecent(DateTime.UtcNow.AddSeconds(-10), 3.5));
    }

    /// <summary>The start time tells a reused PID from the program a path was cached for.</summary>
    /// <summary>The adapter list started at long.MinValue: "now - listedAt" overflowed, so it was never read and every
    /// program was still capped by the adapter on screen alone.</summary>
    [Fact]
    public void TheAdapterListIsReadOnTheFirstPass()
    {
        Assert.True(ProcessBandwidthService.AdapterListDue(0, ProcessBandwidthService.NeverListed));
        Assert.True(ProcessBandwidthService.AdapterListDue(Environment.TickCount64, ProcessBandwidthService.NeverListed));
        Assert.False(ProcessBandwidthService.AdapterListDue(40_000, 20_000));
        Assert.True(ProcessBandwidthService.AdapterListDue(60_000, 20_000));
    }

    [Fact]
    public void TheStartTimeNamesTheRunningProcess()
    {
        using var self = Process.GetCurrentProcess();
        Assert.Equal(self.StartTime.ToUniversalTime().ToFileTimeUtc(), ProcessIdentity.GetStartTime(self.Id));
        Assert.Equal(0, ProcessIdentity.GetStartTime(-1));
    }
}
