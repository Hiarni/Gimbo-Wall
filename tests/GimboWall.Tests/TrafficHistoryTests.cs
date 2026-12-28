using System.Buffers.Binary;
using System.IO;
using System.Net;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>The bytes per program were gone with every restart; now they are kept for 30 days.</summary>
public sealed class TrafficHistoryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 27, 14, 30, 0);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTraffic-" + Guid.NewGuid().ToString("N"));
    private string FileOf(DateTime day) => Path.Combine(_dir, $"{day:yyyy-MM-dd}.json");

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void ARestartGoesOnCountingWhereItStopped()
    {
        var first = new TrafficHistory(_dir);
        first.Add(@"C:\Apps\A.exe", 100, 10, 10, Now);
        first.Add(@"c:\apps\a.exe", 50, 5, 0, Now);
        first.Save(Now);

        var second = new TrafficHistory(_dir);
        second.Add(@"C:\Apps\A.exe", 1, 1, 1, Now); // counted before the file was read
        second.Add(@"C:\Apps\A.exe", 7, 0, 0, Now.AddHours(1));
        second.Save(Now);

        var slots = new TrafficHistory(_dir).Snapshot().OrderBy(s => s.Start).ToList();
        Assert.Equal([(Now.Date.AddHours(14), 151L, 16L), (Now.Date.AddHours(15), 7L, 0L)], slots.Select(s => (s.Start, s.Down, s.Up)));
    }

    [Fact]
    public void AFileHeldByAnotherProgramIsNotOverwritten()
    {
        var first = new TrafficHistory(_dir);
        first.Add(@"C:\A.exe", 100, 0, 0, Now);
        first.Save(Now);

        var second = new TrafficHistory(_dir);
        using (new FileStream(FileOf(Now), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            second.Add(@"C:\A.exe", 1, 0, 0, Now);
            second.Save(Now);
        }
        second.Save(Now);
        Assert.Equal(101, Assert.Single(new TrafficHistory(_dir).Snapshot()).Down);
    }

    [Fact]
    public void AHeldStartFileDoesNotCountTheDaysTwice()
    {
        var first = new TrafficHistory(_dir);
        first.Add(@"C:\A.exe", 100, 0, 0, Now);
        first.Save(Now);

        var second = new TrafficHistory(_dir);
        using (new FileStream(Path.Combine(_dir, "since.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            second.Snapshot();
            second.Snapshot();
        }
        Assert.Equal(100, Assert.Single(second.Snapshot()).Down);
    }

    [Fact]
    public void AClockFarBehindDoesNotMoveTheStartOfTheRecording()
    {
        var history = new TrafficHistory(_dir);
        for (var day = -9; day <= 0; day++) history.Add(@"C:\A.exe", 1, 0, 0, Now.AddDays(day));
        history.Save(Now);
        var empty = new DateTime(2000, 1, 1, 12, 0, 0); // the battery on the board
        history.Add(@"C:\A.exe", 1, 0, 0, empty);
        history.Save(empty);
        Assert.Equal(Now.Date.AddDays(-9), new TrafficHistory(_dir).RecordingSince(Now));
    }

    [Fact]
    public void ADamagedDayCostsOnlyThatDay()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FileOf(Now.AddDays(-1)), "{\"C:\\\\A.exe\":{\"Hours\":{\"3\":[5,");
        File.WriteAllText(FileOf(Now.AddDays(-2)), "{\"C:\\\\A.exe\":{\"Hours\":{\"3\":[5,6],\"99\":[1,1],\"4\":[1],\"5\":null}},\"C:\\\\B.exe\":null,\"C:\\\\C.exe\":{\"Hours\":null}}");
        File.WriteAllText(Path.Combine(_dir, "readme.json"), "x");
        var slot = Assert.Single(new TrafficHistory(_dir).Snapshot());
        Assert.Equal((Now.Date.AddDays(-2).AddHours(3), 5L, 6L), (slot.Start, slot.Down, slot.Up));
    }

    [Fact]
    public void DaysOlderThanThirtyAreDeletedAndClearDeletesTheRest()
    {
        var history = new TrafficHistory(_dir);
        foreach (var age in new[] { 0, 30, 31 })
        {
            history.Add(@"C:\A.exe", 1, 0, 0, Now.AddDays(-age));
            history.Save(Now.AddDays(-age));
        }
        history.Save(Now);
        Assert.Equal([FileOf(Now.AddDays(-30)), FileOf(Now)], Directory.GetFiles(_dir, "*.json").Order());
        Assert.Equal(2, history.Snapshot().Count);

        Assert.True(history.Clear());
        Assert.Empty(Directory.GetFiles(_dir));
        history.Save(Now);
        Assert.Empty(history.Snapshot());
        Assert.Empty(new TrafficHistory(_dir).Snapshot());
    }

    [Fact]
    public void AnUpdatedStoreAppStaysOneProgramWithItsNewestPath()
    {
        const string old = @"C:\Program Files\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe";
        const string current = @"C:\Program Files\WindowsApps\Contoso.App_2.0.0.0_x64__8wekyb3d8bbwe\App.exe";
        var history = new TrafficHistory(_dir);
        history.Add(old, 1, 0, 0, Now);
        history.Add(current, 2, 0, 0, Now);
        var slot = Assert.Single(history.Snapshot());
        Assert.Equal((current, 3L), (slot.AppPath, slot.Down));
    }

    [Fact]
    public void ALargeUploadIsReportedOncePerDayAlsoAfterARestart()
    {
        const long limit = 1000;
        var history = new TrafficHistory(_dir);
        history.Add(@"C:\Nas.exe", 0, 5000, 0, Now);      // home network only
        history.Add(@"C:\Down.exe", 5000, 0, 0, Now);
        history.Add(@"C:\Cloud.exe", 0, 999, 999, Now);
        Assert.Empty(history.TakeLargeUploads(limit, Now));
        history.Add(@"C:\Cloud.exe", 0, 1, 1, Now);
        Assert.Equal((@"C:\Cloud.exe", 1000L), Assert.Single(history.TakeLargeUploads(limit, Now)));
        history.Add(@"C:\Cloud.exe", 0, 1, 1, Now);
        Assert.Empty(history.TakeLargeUploads(limit, Now));
        history.Save(Now);
        Assert.Empty(new TrafficHistory(_dir).TakeLargeUploads(limit, Now));

        history.Add(@"C:\Cloud.exe", 0, 1000, 1000, Now.AddDays(1));
        Assert.Single(history.TakeLargeUploads(limit, Now.AddDays(1)));
    }

    [Fact]
    public async Task AProgramSeenInTheLogIsRememberedWithoutBytes()
    {
        ConnectionLogEntry Line(string path, DateTime at) => new() { AppPath = path, Timestamp = at };
        var history = new TrafficHistory(_dir);
        history.Add(@"C:\Moved.exe", 5, 0, 0, Now.AddDays(-3));
        history.NoteSeen(() => [Line(@"C:\Short.exe", Now.AddDays(-9)), Line(@"c:\short.exe", Now.AddDays(-4)), Line(@"C:\Moved.exe", Now.AddDays(-3)),
            Line(@"C:\Old.exe", Now.AddDays(-31)), Line(@"C:\Ahead.exe", Now.AddDays(2))], Now);
        history.Save(Now);

        // Clearing the log while it is read waits, and wins.
        var cleared = new TrafficHistory(Path.Combine(_dir, "cleared"));
        Task<bool>? clear = null;
        cleared.NoteSeen(() =>
        {
            clear = Task.Run(cleared.Clear);
            Thread.Sleep(50);
            return [Line(@"C:\Gone.exe", Now)];
        }, Now);
        Assert.True(await clear!);
        Assert.Empty(cleared.Snapshot());

        // The log has been trimmed since: the day is still known after a restart.
        var slots = new TrafficHistory(_dir).Snapshot();
        Assert.Equal([(Now.Date.AddDays(-4).AddHours(14), @"c:\short.exe", 0L), (Now.Date.AddDays(-3).AddHours(14), @"C:\Moved.exe", 5L)],
            slots.Select(s => (s.Start, s.AppPath, s.Down)));

        // For the statistics it is no recording: neither a row nor an earlier start.
        var volume = VolumeStats.Compute(slots, StatPeriod.Last7Days, Now, 10);
        Assert.Equal(@"C:\Moved.exe", Assert.Single(volume.Apps).AppPath);
        Assert.Equal(Now.Date.AddDays(-3).AddHours(14), volume.Since);
        Assert.Equal(volume.Since, VolumeStats.Since(slots)); // nor thirty days of recording for "Inactive"
    }

    [Fact]
    public void AReportedUploadIsStoredAtOnceAndTheLastSecondsOfADayCount()
    {
        var late = Now.Date.AddDays(1).AddSeconds(-15);
        var history = new TrafficHistory(_dir);
        history.Add(@"C:\Backup.exe", 0, 1000, 1000, late);
        Assert.Single(history.TakeLargeUploads(1000, late.AddSeconds(25)));
        Assert.Empty(new TrafficHistory(_dir).TakeLargeUploads(1000, late.AddSeconds(55))); // killed without a save

        // Much later yesterday is over: a limit lowered then says nothing about it.
        history.Add(@"C:\Other.exe", 0, 1000, 1000, late);
        Assert.Empty(history.TakeLargeUploads(1000, late.AddHours(8)));
    }

    [Fact]
    public void AClockFarAheadDeletesNothingAndItsDayDoesNotCount()
    {
        var (today, ahead) = (DateTime.Now, DateTime.Now.AddYears(1));
        var history = new TrafficHistory(_dir);
        history.Add(@"C:\A.exe", 1, 0, 0, today);
        history.Save(today);
        history.Add(@"C:\A.exe", 100, 0, 0, ahead);
        history.Save(ahead);
        Assert.True(File.Exists(FileOf(today)));

        history.Save(today); // set right again
        Assert.Equal(1, VolumeStats.Compute(new TrafficHistory(_dir).Snapshot(), StatPeriod.AllTime, today, 5).Down);
    }

    private static HashSet<string> Idle(TrafficHistory history, DateTime now) =>
        LogStats.IdleRules([new() { AppPath = @"C:\Unused.exe", Verdict = Verdict.Allow, CreatedAt = now.AddDays(-90) },
            new() { AppPath = @"C:\Seen.exe", Verdict = Verdict.Allow, CreatedAt = now.AddDays(-90) }], new(), history, now, (_, seen) => seen);

    [Fact]
    public void InactiveNeedsThirtyDaysOfRecordingAlsoWithDaysOffInBetween()
    {
        var start = Now.AddDays(-31);
        var history = new TrafficHistory(_dir);
        // Lines older than the recording say who was seen, not that everything was.
        var log = new List<ConnectionLogEntry> { new() { AppPath = @"C:\Seen.exe", Timestamp = start.AddDays(-20) } };
        void Use(int day)
        {
            var at = start.AddDays(day);
            history.Add(@"C:\A.exe", 1, 0, 0, at);
            log.Add(new() { AppPath = @"C:\A.exe", Timestamp = at });
            if (day == 26) log.Add(new() { AppPath = @"C:\Seen.exe", Timestamp = at });
            history.NoteSeen(() => log, at);
            history.Save(at);
        }
        for (var day = 0; day < 31; day++) if (day is not (1 or 2 or 3 or 4)) Use(day);
        Assert.Empty(Idle(history, start.AddDays(29)));

        // The first day is deleted by now and the next four were days off: the start is still known, also after a restart.
        history.Save(Now);
        Assert.False(File.Exists(FileOf(start)));
        Assert.Equal([@"C:\Unused.exe"], Idle(new TrafficHistory(_dir), Now));

        // Off for weeks: everything looks unused.
        Assert.Empty(Idle(new TrafficHistory(_dir), Now.AddDays(26)));
        Assert.True(history.Clear());
        Assert.Null(history.RecordingSince(Now));
    }

    [Fact]
    public void LinesLostWithoutTheAppStartTheRecordingAnew()
    {
        var history = new TrafficHistory(_dir);
        for (var day = -31; day <= 0; day++) history.Add(@"C:\A.exe", 1, 0, 0, Now.AddDays(day));
        ConnectionLogEntry Line(int day) => new() { AppPath = @"C:\Seen.exe", Timestamp = Now.AddDays(day) };
        history.NoteSeen(() => [Line(-25), Line(-20)], Now.AddDays(-20));
        history.NoteSeen(() => [Line(-20), Line(-10)], Now.AddDays(-10)); // trimmed, but nothing unread
        Assert.NotEmpty(Idle(history, Now));

        history.NoteSeen(() => [Line(-3)], Now); // the service logged on, and trimmed what the app never read
        Assert.Empty(Idle(history, Now));
        Assert.Equal(Now.AddDays(-3), history.RecordingSince(Now));
    }

    [Fact]
    public void TheMonitorReadsTheLogOnceAndNotAtEveryScan()
    {
        var history = new TrafficHistory(_dir);
        var notifications = new GimboWall.Common.Notifications.NotificationStore(Path.Combine(_dir, "notifications.json"));
        var (monitor, reads) = (new AppInfoMonitorService(), 0);
        void Scan() => monitor.WatchTraffic(notifications, history, 0, Now, () => { reads++; return [new() { AppPath = @"C:\Seen.exe", Timestamp = Now }]; }, (_, _) => { });
        Scan();
        Scan();
        Assert.Equal(1, reads);
        Assert.Equal(@"C:\Seen.exe", Assert.Single(history.Snapshot()).AppPath);
    }

    [Fact]
    public void ADamagedDayIsCleanedUpToo()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FileOf(Now.AddDays(-40)), "{");
        new TrafficHistory(_dir).Save(Now);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Theory]
    [InlineData(10, "192.168.1.5", "192.168.1.20", true)]
    [InlineData(10, "93.184.216.34", "192.168.1.20", false)]
    [InlineData(26, "2001:db8:1:2::5", "2001:db8:1:2::20", true)] // a NAS with a public address in the same home network
    [InlineData(26, "2001:db8:1:3::5", "2001:db8:1:2::20", false)]
    [InlineData(26, "::ffff:192.168.1.5", "::ffff:192.168.1.20", true)]
    public void TheHomeNetworkIsNotTheInternet(int id, string remote, string own, bool local)
    {
        var (r, o) = (IPAddress.Parse(remote).GetAddressBytes(), IPAddress.Parse(own).GetAddressBytes());
        var data = new byte[8 + r.Length * 2 + 4];
        BinaryPrimitives.WriteInt32LittleEndian(data, 4711);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), 100);
        r.CopyTo(data, 8);
        o.CopyTo(data, 8 + r.Length);
        Assert.True(NetworkTrafficTrace.TryRead(id, data, out _, out _, out var up, out var isLocal));
        Assert.Equal((100L, local), (up, isLocal));
    }
}
