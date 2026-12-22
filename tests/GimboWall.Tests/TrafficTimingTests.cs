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
    [Fact]
    public void TheStartTimeNamesTheRunningProcess()
    {
        using var self = Process.GetCurrentProcess();
        Assert.Equal(self.StartTime.ToUniversalTime().ToFileTimeUtc(), ProcessIdentity.GetStartTime(self.Id));
        Assert.Equal(0, ProcessIdentity.GetStartTime(-1));
    }
}
