using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public sealed class StatisticsPageTests
{
    private const string A = @"C:\Apps\A.exe", B = @"C:\Apps\B.exe";
    private static readonly DateTime Now = new(2026, 12, 27, 14, 30, 0);

    private static ConnectionLogEntry E(DateTime t, string app = A, Verdict v = Verdict.Allow, string ip = "192.0.2.1", int port = 443, string? country = null) => new()
    {
        Timestamp = t, AppPath = app, DisplayName = Path.GetFileName(app), RemoteAddress = ip, RemotePort = port, Verdict = v,
        Direction = Direction.Outbound, Geo = country == null ? GeoResult.Unknown : new GeoResult(GeoKind.Country, country), GeoResolved = true
    };

    private static TrafficSlot S(DateTime t, long down, long up = 0, string app = A) => new(t, app, app, down, up);

    // ---- comparison with the period before ----

    [Fact]
    public void APeriodIsComparedWithTheSameLengthBefore()
    {
        Assert.Equal((Now.Date.AddDays(-1), Now.AddDays(-1)), LogStats.Previous(StatPeriod.Today, Now));
        Assert.Equal((new DateTime(2026, 12, 25, 15, 0, 0), Now.AddDays(-1)), LogStats.Previous(StatPeriod.Last24Hours, Now));
        Assert.Equal((new DateTime(2026, 12, 14), Now.AddDays(-7)), LogStats.Previous(StatPeriod.Last7Days, Now));
        Assert.Null(LogStats.Previous(StatPeriod.Last30Days, Now));
        Assert.Null(LogStats.Previous(StatPeriod.AllTime, Now));
    }

    [Fact]
    public void YesterdayCountsOnlyUpToTheSameTimeAndOnlyWhenTheLogReachesBack()
    {
        var yesterday = Now.AddDays(-1);
        ConnectionLogEntry[] log =
        [
            E(yesterday.Date), E(yesterday.AddMinutes(-1), v: Verdict.Block), E(yesterday), E(yesterday.AddHours(3)), // the last two are later in the day
            E(Now.AddMinutes(-5)), E(Now.AddMinutes(-4), B)
        ];
        Assert.Equal((2, 1), LogStats.Compute(log, StatPeriod.Today, StatVerdictFilter.All, Now).Before);
        Assert.Equal((1, 1), LogStats.Compute(log, StatPeriod.Today, StatVerdictFilter.BlockedOnly, Now).Before);
        Assert.Equal((0, 0), LogStats.Compute(log, StatPeriod.Today, StatVerdictFilter.All, Now, program: B).Before);
        // Installed yesterday at noon: half a day is no yardstick.
        Assert.Null(LogStats.Compute(log[1..], StatPeriod.Today, StatVerdictFilter.All, Now).Before);
    }

    [Theory]
    [InlineData(123, 100, "▲ 23 % zu gestern")]
    [InlineData(50, 100, "▼ 50 % zu gestern")]
    [InlineData(100, 100, "± 0 % zu gestern")]
    [InlineData(2400, 100, "▲ 2.300 % zu gestern")]
    [InlineData(5, 0, "")]
    public void TheChangeReadsAsAPercentage(long now, long before, string text)
    {
        var language = Strings.Current;
        try
        {
            Strings.Current = Lang.De;
            Assert.Equal(text, LogStats.ChangeText(now, before, StatPeriod.Today));
        }
        finally { Strings.Current = language; }
    }

    // ---- one program ----

    [Fact]
    public void OneProgramAloneIsCountedAndTheOthersStayInTheChoice()
    {
        ConnectionLogEntry[] log = [E(Now.AddHours(-1)), E(Now.AddHours(-1), B, ip: "192.0.2.2"), E(Now.AddHours(-2), B, Verdict.Block, "192.0.2.3")];
        var s = LogStats.Compute(log, StatPeriod.Today, StatVerdictFilter.All, Now, program: B);
        Assert.Equal((2, 1, 2), (s.Total, s.Blocked, s.UniqueIps));
        Assert.Equal(2, s.Timeline.Sum(b => b.Allowed + b.Blocked));
        Assert.Equal([B, A], s.Programs.Select(p => p.AppPath));
    }

    // ---- data volume ----

    [Fact]
    public void TheVolumeOfAPeriodPerProgramAndHour()
    {
        TrafficSlot[] slots = [S(Now.Date.AddDays(-3), 1000), S(Now.Date.AddHours(9), 10, 1), S(Now.Date.AddHours(14), 20, 2), S(Now.Date.AddHours(14), 100, 5, B)];
        var v = VolumeStats.Compute(slots, StatPeriod.Today, Now, 5);
        Assert.Equal((130L, 8L), (v.Down, v.Up));
        Assert.Equal([(B, 105L), (A, 33L)], v.Apps.Select(a => (a.AppPath, a.Total)));
        Assert.Equal((120L, 7L), (v.Timeline[14].Allowed, v.Timeline[14].Blocked));
        Assert.Null(v.Since);

        Assert.Equal(33, VolumeStats.Compute(slots, StatPeriod.Today, Now, 5, A).Total);
        Assert.Equal(Now.Date.AddDays(-3), VolumeStats.Compute(slots, StatPeriod.Last7Days, Now, 5).Since);
        Assert.Equal(0, VolumeStats.Compute([], StatPeriod.AllTime, Now, 5).Total);
    }

    [Fact]
    public void TheVolumeIsComparedByFullHours()
    {
        TrafficSlot[] slots =
        [
            S(Now.Date.AddDays(-1), 1), S(Now.Date.AddDays(-1).AddHours(13), 10), S(Now.Date.AddDays(-1).AddHours(14), 500),
            S(Now.Date.AddHours(13), 30), S(Now.Date.AddHours(14), 900) // still running
        ];
        Assert.Equal((30L, 11L), VolumeStats.Compute(slots, StatPeriod.Today, Now, 5).Compared);
        Assert.Null(VolumeStats.Compute(slots[1..], StatPeriod.Today, Now, 5).Compared);
        Assert.Null(VolumeStats.Compute(slots, StatPeriod.Last7Days, Now, 5).Compared);
    }

    // ---- the page ----

    private static List<StatItem> Rows(ItemsControl list) => ((IEnumerable<StatItem>)list.ItemsSource).ToList();
    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static LogSummary Summary() => LogStats.Compute(
        Enumerable.Range(1, 8).Select(i => E(Now.AddMinutes(-i), $@"C:\Apps\{i}.exe", Verdict.Block, $"192.0.2.{i}", 440 + i, "AT")).ToList(),
        StatPeriod.Today, StatVerdictFilter.All, Now, 101);

    [Fact]
    public void ListsOpenToAllRowsAndCloseAgain() => PromptStackWindowTests.RunInSta(() =>
    {
        Strings.Current = Lang.De;
        var view = new StatisticsView();
        view.Show(Summary(), new VolumeSummary());
        Assert.Equal(5, Rows(view.TargetsList).Count);
        Assert.Equal("Alle 8 anzeigen", view.TargetsMore.Content);
        Assert.Equal(Visibility.Collapsed, view.TopCountriesMore.Visibility); // one country

        Click(view.TargetsMore);
        Assert.Equal(8, Rows(view.TargetsList).Count);
        Assert.Equal(5, Rows(view.TopAppsList).Count);
        var neighbour = (Border)((FrameworkElement)view.TopCountriesList.Parent).Parent;
        Assert.Equal(VerticalAlignment.Top, neighbour.VerticalAlignment);
        Click(view.TargetsMore);
        Assert.Equal(5, Rows(view.TargetsList).Count);
        Assert.Equal(VerticalAlignment.Stretch, neighbour.VerticalAlignment);
    });

    [Theory]
    [InlineData(Lang.De, "1,50 GB")]
    [InlineData(Lang.En, "1.50 GB")]
    public void VolumesUseTheDecimalSignOfTheChosenLanguage(Lang language, string text)
    {
        var before = Strings.Current;
        try
        {
            Strings.Current = language;
            Assert.Equal(text, NetworkSpeedService.FormatBytes(3L << 29));
        }
        finally { Strings.Current = before; }
    }

    [Fact]
    public void EveryRowOpensItsConnections() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new StatisticsView();
        view.Show(Summary(), new VolumeSummary { Down = 5, Apps = [new VolumeRow(A, 5, 0)] });
        Assert.Equal(new LogScope(Country: "AT"), Rows(view.TopCountriesList)[0].Scope);
        Assert.Equal(new LogScope(Port: 441), Rows(view.ServicesList).Single(r => r.Scope!.Port == 441).Scope);
        Assert.Equal(new LogScope(A), Rows(view.VolumeList)[0].Scope);
        Assert.All(new[] { view.TopAppsList, view.TopCountriesList, view.ServicesList, view.TargetsList, view.MostBlockedList }.SelectMany(Rows), r => Assert.True(r.IsClickable));
        Assert.False(Rows(view.TopCountriesList)[0].IsProgram);
    });

    [Fact]
    public void OneProgramHidesTheListsOfProgramsAndStaysChosenWithoutConnections() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new StatisticsView();
        view.Show(Summary(), new VolumeSummary());
        view.ShowProgram(A, "A.exe");
        view.Show(Summary(), new VolumeSummary());
        Assert.All(new[] { view.TopAppsCard, view.VolumeCard, view.MostBlockedCard, view.NewAppsCard }, c => Assert.Equal(Visibility.Collapsed, c.Visibility));
        Assert.DoesNotContain(Rows(view.TargetsList), r => r.Subtitle.Length > 0);
        Assert.Equal(A, ((ProgramChoice)view.ProgramCombo.SelectedItem).Path);
        Assert.Equal(10, view.ProgramCombo.Items.Count); // all programs, the eight of the period and the chosen one

        view.RefreshLanguage();
        Assert.Equal(A, ((ProgramChoice)view.ProgramCombo.SelectedItem).Path);
        view.ProgramCombo.SelectedIndex = 0;
        view.Show(Summary(), new VolumeSummary());
        Assert.Equal(Visibility.Visible, view.TopAppsCard.Visibility);
    });

    [Fact]
    public void AProgramWithVolumeButNoLogLineCanBeChosen() => PromptStackWindowTests.RunInSta(() =>
    {
        const string vpn = @"C:\Apps\Vpn.exe";
        var view = new StatisticsView();
        var hour = Now.Date.AddHours(9);
        VolumeSummary Volume(params TrafficSlot[] slots) => VolumeStats.Compute([S(hour, 10, 1), .. slots], StatPeriod.Today, Now, 5, LogStats.ProgramKey(A));
        view.ShowProgram(A, "A.exe");
        view.Show(Summary(), Volume());
        view.UpdateVolume(Volume(new TrafficSlot(hour, vpn, vpn, 7, 7))); // the chosen program itself has not moved
        view.RefreshLanguage();
        Assert.Equal("Vpn.exe", Assert.Single(view.ProgramCombo.Items.Cast<ProgramChoice>(), c => c.Path == vpn).Name);
        Assert.Single(view.ProgramCombo.Items.Cast<ProgramChoice>(), c => c.Path == A);
    });

    [Fact]
    public void TheChartSwitchesToTheDataVolumeAndSaysWhenThereIsNone() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new StatisticsView();
        view.Show(Summary(), new VolumeSummary());
        view.ModeVolumeRadio.IsChecked = true;
        Assert.Equal((Visibility.Collapsed, Visibility.Visible), (view.Timeline.Visibility, view.TimelineHint.Visibility));

        view.Show(Summary(), VolumeStats.Compute([S(Now.Date.AddHours(9), 10, 1)], StatPeriod.Today, Now, 5));
        Assert.Equal((Visibility.Visible, true, 10L), (view.Timeline.Visibility, view.Timeline.Volume, view.Timeline.Buckets![9].Allowed));
        view.ModeCountRadio.IsChecked = true;
        Assert.False(view.Timeline.Volume);
        Assert.Equal(8, view.Timeline.Buckets!.Sum(b => b.Blocked));
    });

    [Fact]
    public void DataWithoutANewConnectionIsStillShown() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new StatisticsView();
        var none = LogStats.Compute([], StatPeriod.Today, StatVerdictFilter.All, Now);
        view.Show(none, new VolumeSummary());
        Assert.Equal(Visibility.Visible, view.EmptyState.Visibility);

        view.UpdateVolume(VolumeStats.Compute([S(Now.Date.AddHours(9), 10, 1)], StatPeriod.Today, Now, 5));
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (view.DashboardView.Visibility, view.EmptyState.Visibility));
        var rows = view.VolumeList.ItemsSource;
        Assert.Single(Rows(view.VolumeList));

        view.UpdateVolume(VolumeStats.Compute([S(Now.Date.AddHours(9), 10, 1)], StatPeriod.Today, Now, 5));
        Assert.Same(rows, view.VolumeList.ItemsSource);
        view.UpdateVolume(VolumeStats.Compute([S(Now.Date.AddHours(9), 11, 1)], StatPeriod.Today, Now, 5));
        Assert.NotSame(rows, view.VolumeList.ItemsSource);
    });

    [Fact]
    public void ARowOfDataVolumesOpensAllConnectionsUnderAnyFilter() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new StatisticsView();
        view.FilterBlockedRadio.IsChecked = true;
        view.Show(Summary(), new VolumeSummary { Down = 5, Apps = [new VolumeRow(A, 5, 0)] });
        Assert.Null(view.VerdictOf(Rows(view.VolumeList)[0]));
        Assert.Equal(Verdict.Block, view.VerdictOf(Rows(view.TopAppsList)[0]));
        Assert.Equal(Verdict.Block, view.VerdictOf(Rows(view.MostBlockedList)[0]));
    });

    [Fact]
    public void TheConnectionsAreNarrowedToACountryOrAPort() => PromptStackWindowTests.RunInSta(() =>
    {
        Strings.Current = Lang.De;
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
        var view = new ConnectionsLogView();
        var type = typeof(ConnectionsLogView);
        var items = (List<LogItem>)type.GetField("_allItems", any)!.GetValue(view)!;
        foreach (var e in new[] { E(Now, country: "AT"), E(Now, port: 53, country: "DE"), E(Now, B, port: 53) })
            items.Add(new LogItem { Entry = e, Day = "Heute", ProcessId = "" });
        int Shown(LogScope scope)
        {
            type.GetField("_scope", any)!.SetValue(view, scope);
            type.GetMethod("ApplyFilter", any)!.Invoke(view, null);
            return ((List<LogItem>)type.GetField("_filtered", any)!.GetValue(view)!).Count;
        }
        Assert.Equal(1, Shown(new LogScope(Country: "at")));
        Assert.Equal("Österreich", view.ScopeText.Text);
        Assert.Equal(2, Shown(new LogScope(Port: 53)));
        Assert.Equal("DNS (53)", view.ScopeText.Text);
        Assert.Equal(1, Shown(new LogScope(B, Port: 53)));
        Assert.Equal(3, Shown(new LogScope()));
        Assert.Equal(Visibility.Collapsed, view.ScopeChip.Visibility);
    });

    // ---- programs that were not online for 30 days ----

    [Fact]
    public void OnlyOldPermissionsOfProgramsNotSeenCountAsInactive()
    {
        var now = Now.ToUniversalTime();
        AppRule Rule(string name, Verdict v, int days) => new() { AppPath = $@"C:\Apps\{name}.exe", Verdict = v, CreatedAt = now.AddDays(-days) };
        AppRule[] rules = [Rule("never", Verdict.Allow, 90), Rule("old", Verdict.Allow, 90), Rule("used", Verdict.Allow, 90), Rule("fresh", Verdict.Allow, 5), Rule("blocked", Verdict.Block, 90)];
        DateTime? Last(AppRule r) => Path.GetFileNameWithoutExtension(r.AppPath) switch { "used" => now.AddDays(-2), "old" => now.AddDays(-31), _ => null };

        Assert.Equal([@"C:\Apps\never.exe", @"C:\Apps\old.exe"], LogStats.IdleRules(rules, Last, now.AddDays(-30), now).Order());
        // Ten days of volumes, or none at all, cannot tell.
        Assert.Empty(LogStats.IdleRules(rules, Last, now.AddDays(-10), now));
        // Right after the update the volumes are new: a VPN over UDP would look unused.
        Assert.Empty(LogStats.IdleRules(rules, Last, now.AddHours(-1), now));
        Assert.Empty(LogStats.IdleRules(rules, Last, null, now));
    }

    // ---- large uploads ----

    [Fact]
    public void ALargeUploadIsReportedOnlyWhenSwitchedOnAndOnce()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GimboWallUpload-" + Guid.NewGuid().ToString("N"));
        try
        {
            var notifications = new NotificationStore(Path.Combine(dir, "notifications.json"));
            var history = new TrafficHistory(Path.Combine(dir, "traffic"));
            history.Add(A, 0, 3L << 30, 3L << 30, Now);
            var toasts = new List<string?>();
            void Report(int limit) => AppInfoMonitorService.ReportLargeUploads(notifications, history, limit, Now, (_, path) => toasts.Add(path));
            Report(0);
            Report(5);
            Assert.Empty(notifications.All);
            Report(1);
            Report(1);
            Assert.Equal([A], toasts);
            var n = Assert.Single(notifications.All);
            Assert.Equal((AppNotificationKind.LargeUpload, A), (n.Kind, n.AppPath));
            Assert.Contains("A.exe", GimboWall.UI.Dialogs.NotificationItemVm.From(n, false).Description);
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { } }
    }

    [Fact]
    public void TheUploadLimitIsOffByDefaultSurvivesABackupAndIsKeptInRange()
    {
        var settings = new AppSettings();
        Assert.Equal(0, settings.UploadAlertGb);
        settings.ApplyRestoredPreferences(new AppSettings { UploadAlertGb = 10 });
        Assert.Equal(10, settings.UploadAlertGb);
        settings.ApplyRestoredPreferences(new AppSettings { UploadAlertGb = -4 });
        Assert.Equal(0, settings.UploadAlertGb);
    }
}
