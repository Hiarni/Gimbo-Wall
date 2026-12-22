using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class LogStatsTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 15, 30, 0);

    private static ConnectionLogEntry E(DateTime t, string app, string ip, int port, Verdict v = Verdict.Allow,
        Direction d = Direction.Outbound, int localPort = 0) => new()
    {
        Timestamp = t, AppPath = app, DisplayName = Path.GetFileName(app), RemoteAddress = ip, RemotePort = port,
        Verdict = v, Direction = d, LocalPort = localPort,
    };

    [Theory]
    [InlineData(443, "HTTPS")]
    [InlineData(53, "DNS")]
    [InlineData(587, "SMTP")]
    [InlineData(3389, "RDP")]
    [InlineData(5353, "mDNS")]
    [InlineData(68, "DHCP")]
    public void WellKnownPortsHaveAName(int port, string name) => Assert.Equal(name, ServiceNames.Get(port));

    [Fact]
    public void UnknownPortsShowTheNumberAndZeroShowsNothing()
    {
        Assert.Null(ServiceNames.Get(6881));
        Assert.Equal("6881", ServiceNames.Label(6881));
        Assert.Equal("", ServiceNames.Label(0));
    }

    [Fact]
    public void CutoffsAreWholeHoursAndDays()
    {
        Assert.Equal(Now.Date, LogStats.Cutoff(StatPeriod.Today, Now));
        Assert.Equal(new DateTime(2026, 12, 12, 16, 0, 0), LogStats.Cutoff(StatPeriod.Last24Hours, Now));
        Assert.Equal(new DateTime(2026, 12, 7), LogStats.Cutoff(StatPeriod.Last7Days, Now));
        Assert.Equal(DateTime.MinValue, LogStats.Cutoff(StatPeriod.AllTime, Now));
    }

    [Fact]
    public void TimelineCountsEveryEntryOfThePeriodOnce()
    {
        var entries = new[]
        {
            E(Now.Date.AddHours(1), @"C:\a.exe", "1.1.1.1", 443),
            E(Now.Date.AddHours(1).AddMinutes(59), @"C:\a.exe", "1.1.1.1", 443, Verdict.Block),
            E(Now, @"C:\a.exe", "1.1.1.1", 443),
        };
        var (hours, hourly) = LogStats.Timeline(entries, StatPeriod.Today, Now);
        Assert.True(hourly);
        Assert.Equal(24, hours.Count);
        Assert.Equal((1, 1), (hours[1].Allowed, hours[1].Blocked));
        Assert.Equal(1, hours[15].Allowed);

        var (days, daily) = LogStats.Timeline(entries.Append(E(Now.Date.AddDays(-6), @"C:\a.exe", "1.1.1.1", 443)).ToList(), StatPeriod.Last7Days, Now);
        Assert.False(daily);
        Assert.Equal(7, days.Count);
        Assert.Equal(1, days[0].Allowed);
        Assert.Equal(3, days[6].Allowed + days[6].Blocked);
    }

    [Fact]
    public void ComputeRespectsPeriodAndVerdictAndFindsNewApps()
    {
        var entries = new List<ConnectionLogEntry>
        {
            E(Now.AddDays(-3), @"C:\old.exe", "8.8.8.8", 53),
            E(Now.AddHours(-1), @"C:\old.exe", "8.8.8.8", 53),
            E(Now.AddHours(-2), @"C:\new.exe", "1.1.1.1", 443, Verdict.Block),
            E(Now.AddHours(-1), @"C:\new.exe", "9.9.9.9", 443, Verdict.Block),
            E(Now.AddMinutes(-5), @"C:\server.exe", "5.5.5.5", 50000, Verdict.Allow, Direction.Inbound, localPort: 3389),
        };

        var s = LogStats.Compute(entries, StatPeriod.Today, StatVerdictFilter.All, Now);
        Assert.Equal(4, s.Total);
        Assert.Equal(2, s.Blocked);
        Assert.Equal("443", s.Services[0].Key);
        Assert.Equal(2, s.Services[0].Count);
        Assert.Contains(s.Services, r => r.Key == "3389"); // inbound counts the local port
        var blocked = Assert.Single(s.MostBlocked);
        Assert.Equal((@"C:\new.exe", 2, 2), (blocked.AppPath, blocked.Count, blocked.Distinct));
        Assert.Equal(new[] { @"C:\server.exe", @"C:\new.exe" }, s.NewApps.Select(r => r.AppPath));

        var allowedOnly = LogStats.Compute(entries, StatPeriod.Today, StatVerdictFilter.AllowedOnly, Now);
        Assert.Equal(2, allowedOnly.Total);
        Assert.Empty(allowedOnly.MostBlocked);
        Assert.Equal(new[] { @"C:\server.exe" }, allowedOnly.NewApps.Select(r => r.AppPath));
    }

    [Fact]
    public void AStoreAppUpdateStaysOneProgramAndIsNotNewAgain()
    {
        const string v1 = @"C:\Program Files\WindowsApps\Contoso.Chat_1.2.3.0_x64__8wekyb3d8bbwe\app\Chat.exe";
        const string v2 = @"C:\Program Files\WindowsApps\Contoso.Chat_1.3.0.0_x64__8wekyb3d8bbwe\app\Chat.exe";
        var entries = new[]
        {
            E(Now.AddDays(-3), v1, "1.1.1.1", 443),
            E(Now.AddHours(-1), v2, "1.1.1.1", 443),
            E(Now.AddMinutes(-5), v2, "1.1.1.1", 443),
        };

        var s = LogStats.Compute(entries, StatPeriod.Today, StatVerdictFilter.All, Now);

        Assert.Equal(2, Assert.Single(s.Apps).Count);
        Assert.Empty(s.NewApps);       // known for three days, the update does not make it new
    }

    /// <summary>Trimmed by size the log covered 18 days: svchost (no rule) on its first day showed as new in "30 days" and "All".</summary>
    [Fact]
    public void AProgramWithoutRuleOnTheFirstDayOfATrimmedLogIsNotNew()
    {
        var entries = new[]
        {
            E(Now.AddDays(-18), @"C:\Windows\System32\svchost.exe", "1.1.1.1", 443),
            E(Now.AddDays(-18), @"C:\asked.exe", "1.1.1.1", 443),
            E(Now.AddDays(-2), @"C:\fresh.exe", "1.1.1.1", 443),
        };
        var rules = new[] { new AppRule { AppPath = @"C:\asked.exe", CreatedAt = Now.AddDays(-18).ToUniversalTime() } };

        foreach (var period in new[] { StatPeriod.Last30Days, StatPeriod.AllTime })
        {
            var s = LogStats.Compute(entries, period, StatVerdictFilter.All, Now, rules: rules);
            Assert.Equal(new[] { @"C:\fresh.exe", @"C:\asked.exe" }, s.NewApps.Select(r => r.AppPath));
        }
    }

    /// <summary>WebView2 and Defender live in a folder per version: after an update they were listed as new and their count split.</summary>
    [Fact]
    public void AnUpdatedWebViewIsTheSameProgram()
    {
        const string root = @"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\";
        var entries = new[]
        {
            E(Now.AddDays(-20), root + @"130.0.1.0\msedgewebview2.exe", "1.1.1.1", 443),
            E(Now.AddDays(-1), root + @"131.0.2.0\msedgewebview2.exe", "1.1.1.1", 443),
        };

        var s = LogStats.Compute(entries, StatPeriod.Last30Days, StatVerdictFilter.All, Now);

        Assert.Single(s.Apps);
        Assert.Equal(2, s.Apps[0].Count);
        // The old version folder is gone after the update: icon and tooltip come from the newest path.
        Assert.Equal(entries[1].AppPath, s.Apps[0].AppPath);
        Assert.Empty(s.NewApps);
        Assert.True(LogStats.SameApp(entries[0].AppPath, entries[1].AppPath));
    }

    [Fact]
    public void TheFirstDayOfATrimmedLogLastsADayEvenWhenItStartsLate()
    {
        var start = Now.Date.AddDays(-5).AddHours(23).AddMinutes(30);
        var entries = new[]
        {
            E(start, @"C:\first.exe", "1.1.1.1", 443),
            E(start.AddHours(3), @"C:\Windows\System32\CompatTelRunner.exe", "1.1.1.1", 443),
            E(start.AddDays(2), @"C:\fresh.exe", "1.1.1.1", 443),
        };

        var s = LogStats.Compute(entries, StatPeriod.Last7Days, StatVerdictFilter.All, Now);

        Assert.Equal(new[] { @"C:\fresh.exe" }, s.NewApps.Select(r => r.AppPath));
    }

    /// <summary>A package groups several programs: the row showed the first one's name with the newest one's icon and path.</summary>
    [Fact]
    public void APackageRowShowsNameAndPathOfTheSameProgram()
    {
        const string root = @"C:\Program Files\WindowsApps\Microsoft.WindowsTerminal_1.21.0.0_x64__8wekyb3d8bbwe\";
        var entries = new[]
        {
            E(Now.AddDays(-3), root + "WindowsTerminal.exe", "1.1.1.1", 443),
            E(Now.AddDays(-1), root + "OpenConsole.exe", "1.1.1.1", 443),
        };

        var row = Assert.Single(LogStats.Compute(entries, StatPeriod.Last7Days, StatVerdictFilter.All, Now).Apps);

        Assert.Equal(("OpenConsole.exe", root + "OpenConsole.exe"), (row.Name, row.AppPath));
    }

    /// <summary>A log starting just before "today" skipped the first-day grace: long-known programs were new after midnight.</summary>
    [Fact]
    public void ALogStartingJustBeforeTodayKeepsItsFirstDay()
    {
        var entries = new[]
        {
            E(Now.Date.AddMinutes(-30), @"C:\early.exe", "1.1.1.1", 443),
            E(Now.Date.AddMinutes(5), @"C:\Windows\System32\svchost.exe", "1.1.1.1", 443),
        };

        var s = LogStats.Compute(entries, StatPeriod.Today, StatVerdictFilter.All, Now);

        Assert.Empty(s.NewApps);
    }

    [Fact]
    public void TodayDoesNotCountProgramsOfALogTrimmedToStartToday()
    {
        var entries = new[]
        {
            E(Now.Date.AddHours(10), @"C:\Windows\System32\svchost.exe", "1.1.1.1", 443),
            E(Now.Date.AddHours(11), @"C:\asked.exe", "1.1.1.1", 443),
        };
        var rules = new[] { new AppRule { AppPath = @"C:\asked.exe", CreatedAt = Now.Date.AddHours(11).ToUniversalTime() } };

        foreach (var period in new[] { StatPeriod.Today, StatPeriod.Last24Hours })
        {
            var s = LogStats.Compute(entries, period, StatVerdictFilter.All, Now, rules: rules);
            Assert.Equal(new[] { @"C:\asked.exe" }, s.NewApps.Select(r => r.AppPath));
        }
    }

    [Fact]
    public void AProgramWithAnOldRuleIsNotNewAfterTheLogWasTrimmed()
    {
        // A weekly backup tool: its older runs were trimmed from the log, its rule is 60 days old.
        var entries = new[] { E(Now.AddDays(-20), @"C:\backup.exe", "1.1.1.1", 443), E(Now.AddDays(-2), @"C:\fresh.exe", "1.1.1.1", 443) };
        var rules = new[]
        {
            new AppRule { AppPath = @"C:\BACKUP.exe", CreatedAt = Now.AddDays(-60).ToUniversalTime() },
            new AppRule { AppPath = @"C:\fresh.exe", CreatedAt = Now.AddDays(-2).ToUniversalTime() },
        };

        var s = LogStats.Compute(entries, StatPeriod.Last30Days, StatVerdictFilter.All, Now, rules: rules);

        Assert.Equal(new[] { @"C:\fresh.exe" }, s.NewApps.Select(r => r.AppPath));
    }

    [Fact]
    public void TheLogSortKeepsRowsWithTheSameValueNewestFirst()
    {
        LogItem I(int minutesAgo, string app, string ip) => new() { Entry = E(Now.AddMinutes(-minutesAgo), app, ip, 443) };
        var newestFirst = new[] { I(1, @"C:\b.exe", "9.9.9.9"), I(2, @"C:\a.exe", "1.1.1.1"), I(3, @"C:\b.exe", "2.2.2.2"), I(4, @"C:\a.exe", "8.8.8.8") };

        var byName = ConnectionsLogView.Sorted(newestFirst, "DisplayName", System.ComponentModel.ListSortDirection.Ascending);
        Assert.Equal(new[] { "1.1.1.1", "8.8.8.8", "9.9.9.9", "2.2.2.2" }, byName.Select(x => x.RemoteAddress));

        var oldestFirst = ConnectionsLogView.Sorted(newestFirst, "Time", System.ComponentModel.ListSortDirection.Ascending);
        Assert.Equal(new[] { "8.8.8.8", "2.2.2.2", "1.1.1.1", "9.9.9.9" }, oldestFirst.Select(x => x.RemoteAddress));
        Assert.Equal("9.9.9.9", ConnectionsLogView.Sorted(newestFirst, "Target", System.ComponentModel.ListSortDirection.Descending)[0].RemoteAddress);
    }

    [Fact]
    public void DayLabelsAndAgoAreReadable()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Current = Lang.De;
            Assert.Equal("Heute", LogStats.DayLabel(Now.AddHours(-3), Now));
            Assert.Equal("Gestern", LogStats.DayLabel(Now.AddDays(-1), Now));
            Assert.Equal("Freitag, 11. Dezember", LogStats.DayLabel(Now.AddDays(-2), Now));
            Assert.Equal("vor 5 Min.", LogStats.Ago(Now.AddMinutes(-5), Now));
            Assert.Equal("am 10.12.2026", LogStats.Ago(Now.AddDays(-3), Now));
        }
        finally { Strings.Current = previous; }
    }

    [Fact]
    public void AppWeekCountsOnlyThisProgramInTheLastSevenDays()
    {
        const string app = @"C:\Apps\Git.exe";
        var entries = new[]
        {
            E(Now.AddDays(-7), app, "1.1.1.1", 443),                         // before the seven days
            E(Now.Date.AddDays(-6), app.ToLowerInvariant(), "2.2.2.2", 443, Verdict.Block), // block events are lower case
            E(Now.AddMinutes(-3), app, "3.3.3.3", 443),
            E(Now.AddMinutes(-1), @"C:\Apps\Other.exe", "4.4.4.4", 443),
        };

        var (days, total, blocked, last) = LogStats.AppWeek(entries, app, Now);
        Assert.Equal(7, days.Count);
        Assert.Equal(2, total);
        Assert.Equal(1, blocked);
        Assert.Equal((0, 1), (days[0].Allowed, days[0].Blocked));
        Assert.Equal(1, days[6].Allowed);
        Assert.Equal("3.3.3.3", last!.RemoteAddress);

        var none = LogStats.AppWeek(entries, @"C:\Apps\None.exe", Now);
        Assert.Equal(0, none.Total);
        Assert.Null(none.Last);
    }

    [Fact]
    public void TodayCountsTodayAndFindsTheNewestBlock()
    {
        var entries = new[]
        {
            E(Now.AddDays(-1), "a", "1.1.1.1", 443, Verdict.Block),
            E(Now.AddHours(-2), "b", "2.2.2.2", 443, Verdict.Block),
            E(Now.AddHours(-1), "c", "3.3.3.3", 443),
            E(Now.AddHours(-3), "d", "4.4.4.4", 443, Verdict.Block), // older, written later
        };

        var (allowed, blocked, last) = LogStats.Today(entries, Now);
        Assert.Equal(1, allowed);
        Assert.Equal(2, blocked);
        Assert.Equal("2.2.2.2", last!.RemoteAddress);
        Assert.Null(LogStats.Today(entries.Where(e => e.Verdict == Verdict.Allow).ToList(), Now).LastBlocked);
    }
}
