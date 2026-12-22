using System.Diagnostics;
using GimboWall.Common;

namespace GimboWall.Tests;

public class SystemToolsTests
{
    private static ProcessStartInfo Ping(int count) =>
        new(Path.Combine(Environment.SystemDirectory, "PING.EXE"), $"-n {count} 127.0.0.1")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };

    /// <summary>The output was read to its end before the wait: a hung netsh or PowerShell blocked the engine for good.</summary>
    [Fact]
    public void AToolThatOutlastsItsTimeoutIsStopped()
    {
        var watch = Stopwatch.StartNew();
        Assert.Null(SystemTools.RunCapture(Ping(30), 1000));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
    }

    [Fact]
    public void AToolThatEndsInTimeGivesItsOutput()
    {
        Assert.Contains("127.0.0.1", SystemTools.RunCapture(Ping(1), 10000));
    }
}
