using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;
using UserControl = System.Windows.Controls.UserControl;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace GimboWall.UI.Views;

public class StatItem
{
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string SubtitleText => string.IsNullOrEmpty(Subtitle) ? "" : "  ·  " + Subtitle;
    public string IconPath { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public bool HasCountry { get; set; }
    public string CountryLabel { get; set; } = "";
    public int Count { get; set; }
    public double Percentage { get; set; }
    public string PercentageFormatted => Percentage.ToString("F1", LogStats.UiCulture) + "%";
    public string? ValueText { get; set; } // a data volume instead of a count
    public string CountFormatted => ValueText ?? Count.ToString("N0", LogStats.UiCulture);
    public string? TooltipText { get; set; } // null: no tooltip, an empty text showed an empty box
    /// <summary>What the row opens in the connections list; null when it stands for nothing there.</summary>
    public LogScope? Scope { get; set; }
    public bool IsClickable => Scope != null;
    public bool IsProgram => Scope?.App != null;
}

/// <summary>One entry of the program box; without a key it stands for all programs.</summary>
public sealed record ProgramChoice(string Name, string? Key, string? Path);

public partial class StatisticsView : UserControl
{
    private IReadOnlyList<ConnectionLogEntry> _entries = Array.Empty<ConnectionLogEntry>();
    private DateTime _computedHour;
    private bool _isInitializing = true;
    private bool _isActive;
    private StatVerdictFilter _verdictFilter = StatVerdictFilter.All;
    private readonly DispatcherTimer _autoRefreshTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private int _computeVersion;
    private LogSummary? _summary;
    private VolumeSummary _volume = new();
    /// <summary>The page shows only this program.</summary>
    private ProgramChoice? _program;
    private readonly HashSet<object> _expanded = new();
    private const int ShortList = 5;
    // More rows would slow the page down; the connections list has the rest.
    private const int LongList = 100;

    public StatisticsView()
    {
        InitializeComponent();
        GeoCountry.Updated += OnGeoUpdated;
        PopulatePeriods();
        RefreshLanguage();
        _isInitializing = false;

        _autoRefreshTimer.Tick += (_, _) => AutoRefreshTick();
        Timeline.RangeClicked += (from, to) => Main?.ShowConnectionsBetween(from, to, SelectedVerdict, _program?.Path);
        // Back from the tray: the timer skipped the work while hidden.
        IsVisibleChanged += (_, _) => { if (IsVisible && _isActive) AutoRefreshTick(); };
    }

    private Verdict? SelectedVerdict => _verdictFilter switch
    {
        StatVerdictFilter.BlockedOnly => Verdict.Block,
        StatVerdictFilter.AllowedOnly => Verdict.Allow,
        _ => null
    };

    private StatPeriod SelectedPeriod => (PeriodCombo.SelectedItem as ComboBoxItem)?.Tag as StatPeriod? ?? StatPeriod.Last24Hours;

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    private void StatRow_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenRow(sender);

    private void StatRow_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is not (System.Windows.Input.Key.Space or System.Windows.Input.Key.Enter)) return;
        e.Handled = true;
        OpenRow(sender);
    }

    private void OpenRow(object sender)
    {
        if ((sender as FrameworkElement)?.DataContext is not StatItem { Scope: { } scope } item) return;
        // The list shows what the dashboard counted: its period and verdict, blocked only for "most blocked".
        Main?.ShowConnections(scope with { App = scope.App ?? _program?.Path }, SelectedPeriod, VerdictOf(item));
    }

    /// <summary>Data volumes know no verdict: their rows open all connections of the program.</summary>
    internal Verdict? VerdictOf(StatItem item)
    {
        bool In(ItemsControl list) => list.ItemsSource is IEnumerable<StatItem> rows && rows.Contains(item);
        return In(MostBlockedList) ? Verdict.Block : In(VolumeList) ? null : SelectedVerdict;
    }

    private void ProgramRowMenu_Opened(object sender, RoutedEventArgs e) =>
        ((sender as ContextMenu)?.Items[0] as MenuItem)!.Header = Strings.T("LogOnlyThisApp");

    private void MenuOnlyProgram_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is StatItem { Scope.App: { } path } item) ShowProgram(path, item.Name);
    }

    /// <summary>Narrows the whole page to one program.</summary>
    internal void ShowProgram(string path, string name)
    {
        _program = new ProgramChoice(name, LogStats.ProgramKey(path), path);
        FillPrograms();
        ComputeDashboard();
    }

    /// <summary>All programs of the period by name; the chosen one stays in the list when the period has none of it.</summary>
    private void FillPrograms()
    {
        var all = new ProgramChoice(Strings.T("StatsAllPrograms"), null, null);
        // A connection that stays open, or UDP, has volume without a line in the log.
        var rows = (_summary?.Programs ?? new()).Where(r => r.AppPath.Length > 0).Select(r => (r.Key, r.Name, r.AppPath))
            .Concat(_volume.Programs.Select(p => (Key: LogStats.ProgramKey(p), Name: VolumeName(p), AppPath: p)))
            .DistinctBy(r => r.Key, StringComparer.OrdinalIgnoreCase).ToList();
        var names = rows.CountBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(StringComparer.OrdinalIgnoreCase);
        // Two programs of the same name (update.exe) are told apart by their folder.
        var choices = rows.Select(r => new ProgramChoice(
            names[r.Name] > 1 ? $"{r.Name} ({System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(r.AppPath))})" : r.Name, r.Key, r.AppPath)).ToList();
        var chosen = _program == null ? all : choices.FirstOrDefault(c => string.Equals(c.Key, _program.Key, StringComparison.OrdinalIgnoreCase));
        if (chosen == null) choices.Add(chosen = _program!);
        var wasInitializing = _isInitializing;
        _isInitializing = true;
        ProgramCombo.ItemsSource = choices.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).Prepend(all).ToList();
        ProgramCombo.SelectedItem = chosen;
        _isInitializing = wasInitializing;
    }

    private void ProgramCombo_DropDownOpened(object sender, EventArgs e) => FillPrograms();

    private void ProgramCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || ProgramCombo.SelectedItem is not ProgramChoice choice) return;
        _program = choice.Key == null ? null : choice;
        ComputeDashboard();
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        var list = ((FrameworkElement)sender).Tag;
        if (!_expanded.Remove(list)) _expanded.Add(list);
        if (_summary == null) return;
        Apply(_summary);
        if (list == TargetsList) _ = ResolveTargetNamesAsync(_summary);
    }

    private void ModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (!_isInitializing && _summary != null) ApplyTimeline(_summary);
    }

    public void Activate()
    {
        if (_isActive) return;
        _isActive = true;
        _autoRefreshTimer.Start();
        LoadAndComputeStats();
    }

    public void Deactivate()
    {
        _isActive = false;
        _autoRefreshTimer.Stop();
    }

    private async void AutoRefreshTick()
    {
        // Hidden in the tray the tab stays active; recounting the whole log nobody sees is wasted work.
        if (!_isActive || !IsVisible) return;
        // New rows would take the keyboard focus away from the one being read.
        if (System.Windows.Input.Keyboard.FocusedElement is FrameworkElement { DataContext: StatItem }) return;
        try
        {
            // The reader returns the same snapshot when nothing was appended, so the
            // dashboard is only recomputed when there is something new.
            var entries = await Task.Run(ConnectionLogReader.Refresh);
            // Periods are counted back from now: a new hour moves them even when nothing was logged (protection off overnight).
            var hour = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
            if (ReferenceEquals(entries, _entries) && hour == _computedHour)
            {
                await RefreshVolumeAsync(); // grows without a new connection
                return;
            }
            _entries = entries;
            ComputeDashboard();
        }
        catch (Exception ex) { Debug.WriteLine($"StatisticsView: {ex.Message}"); }
    }

    private async Task RefreshVolumeAsync()
    {
        var version = _computeVersion;
        var (period, program) = (SelectedPeriod, _program?.Key);
        var volume = await Task.Run(() => VolumeStats.Compute(TrafficHistory.Instance.Snapshot(), period, DateTime.Now, LongList + 1, program));
        if (version == _computeVersion) UpdateVolume(volume);
    }

    internal void UpdateVolume(VolumeSummary volume)
    {
        if (_summary == null) return;
        // Same numbers: the rows stay, or an open tooltip would close every few seconds.
        if (volume.SameAs(_volume))
        {
            _volume = volume; // the list of programs may have grown
            if (_volume.Total == 0 && !IsEmpty(_summary)) ApplyVolumeCard(); // shows the running session
            return;
        }
        var wasEmpty = IsEmpty(_summary);
        _volume = volume;
        if (wasEmpty != IsEmpty(_summary)) { Apply(_summary); return; }
        if (wasEmpty) return;
        ApplyVolume();
        if (ModeVolumeRadio.IsChecked == true) ApplyTimeline(_summary);
    }

    /// <summary>A connection that stays open is logged once, so there can be data without a connection in the period.</summary>
    private bool IsEmpty(LogSummary s) => s.Total == 0 && (_volume.Total == 0 || SelectedVerdict == Verdict.Block);

    /// <summary>The recorded bytes of the period; until there are any, what the adapter carried since the start.</summary>
    private void ApplyVolumeCard()
    {
        if (_volume.Total > 0 || _program != null)
        {
            DataVolumeVal.Text = $"↓ {NetworkSpeedService.FormatBytes(_volume.Down)}";
            DataVolumeDesc.Text = $"↑ {NetworkSpeedService.FormatBytes(_volume.Up)}"
                + (_volume.Since is { } since ? " · " + Strings.T("StatsVolumeSince", since.ToString("g", LogStats.UiCulture)) : "");
            ShowChange(VolumeChange, _volume.Compared is { } c ? (c.Now, c.Before) : null, NetworkSpeedService.FormatBytes);
            return;
        }
        ShowChange(VolumeChange, null, NetworkSpeedService.FormatBytes);
        try
        {
            var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
            DataVolumeVal.Text = $"↓ {NetworkSpeedService.FormatBytes(snapshot.TotalBytesReceived)}";
            DataVolumeDesc.Text = $"↑ {NetworkSpeedService.FormatBytes(snapshot.TotalBytesSent)} · {Strings.T("StatsSessionData")}";
        }
        catch { }
    }

    private void ShowChange(TextBlock text, (long Now, long Before)? change, Func<long, string> format)
    {
        text.Text = change is { } c ? LogStats.ChangeText(c.Now, c.Before, SelectedPeriod) : "";
        text.ToolTip = change is { } d ? Strings.T("StatsVsTip", format(d.Before)) : null;
        text.Visibility = text.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PopulatePeriods()
    {
        PeriodCombo.Items.Clear();
        PeriodCombo.Items.Add(new ComboBoxItem { Content = Strings.T("StatsPeriodToday"), Tag = StatPeriod.Today });
        PeriodCombo.Items.Add(new ComboBoxItem { Content = Strings.T("StatsPeriod24h"), Tag = StatPeriod.Last24Hours });
        PeriodCombo.Items.Add(new ComboBoxItem { Content = Strings.T("StatsPeriod7d"), Tag = StatPeriod.Last7Days });
        PeriodCombo.Items.Add(new ComboBoxItem { Content = Strings.T("StatsPeriod30d"), Tag = StatPeriod.Last30Days });
        PeriodCombo.Items.Add(new ComboBoxItem { Content = Strings.T("StatsPeriodAll"), Tag = StatPeriod.AllTime });

        PeriodCombo.SelectedIndex = 1; // Default to Last 24 Hours
    }

    public void RefreshLanguage()
    {
        PeriodLabel.Text = Strings.T("StatsPeriodLabel");
        ProgramLabel.Text = Strings.T("Program") + ":";
        System.Windows.Automation.AutomationProperties.SetName(ProgramCombo, Strings.T("Program"));
        FillPrograms();
        RefreshBtnText.Text = Strings.T("Refresh");
        RefreshBtn.ToolTip = Strings.T("StatsRefreshTooltip");

        FilterAllRadio.Content = Strings.T("StatsFilterAll");
        FilterBlockedRadio.Content = Strings.T("StatsFilterBlocked");
        FilterAllowedRadio.Content = Strings.T("StatsFilterAllowed");

        CardTotalTitle.Text = Strings.T("StatsTotalEvents");
        CardTotalDesc.Text = Strings.T("StatsEventsProcessed");
        CardBlockedTitle.Text = Strings.T("StatsBlocked");
        CardBlockedDesc.Text = Strings.T("StatsBlockedDesc");
        CardAllowedTitle.Text = Strings.T("StatsAllowed");
        CardAllowedDesc.Text = Strings.T("StatsAllowedDesc");
        CardVolumeTitle.Text = Strings.T("StatsDataVolume");
        CardScopeTitle.Text = Strings.T("StatsGlobalScope");

        TimelineTitle.Text = Strings.T("StatsTimeline");
        ModeCountRadio.Content = Strings.T("NavConnections");
        ModeVolumeRadio.Content = Strings.T("StatsDataVolume");
        TimelineHint.Text = Strings.T("StatsVolumeNone");
        VolumeTitle.Text = Strings.T("StatsTopVolume");
        VolumeList.Tag = Strings.T("StatsVolumeNone");
        TopAppsTitle.Text = Strings.T("StatsTopApps");
        TopCountriesTitle.Text = Strings.T("StatsTopCountries");
        ServicesTitle.Text = Strings.T("StatsTopServices");
        TargetsTitle.Text = Strings.T("StatsTopTargets");
        MostBlockedTitle.Text = Strings.T("StatsMostBlocked");
        NewAppsTitle.Text = Strings.T("StatsNewApps");
        foreach (var list in new[] { TopAppsList, TopCountriesList, ServicesList, TargetsList, MostBlockedList, NewAppsList })
            list.Tag = Strings.T("StatsNothing");
        TrafficDirTitle.Text = Strings.T("StatsTrafficDirection");
        OutboundLbl.Text = Strings.T("StatsOutbound");
        InboundLbl.Text = Strings.T("StatsInbound");
        EmptyHint.Text = Strings.T("NoLogsHint");

        ApplyVolumeCard();

        // Refilling the list keeps the period; without the flag each selection change recounts the whole log.
        var curIdx = PeriodCombo.SelectedIndex;
        var wasInitializing = _isInitializing;
        _isInitializing = true;
        PopulatePeriods();
        PeriodCombo.SelectedIndex = curIdx >= 0 ? curIdx : 1;
        _isInitializing = wasInitializing;
        if (_summary != null) Apply(_summary);
    }

    private void OnGeoUpdated()
    {
        if (!_isActive) return;
        Dispatcher.BeginInvoke(() => ComputeDashboard(forceGeo: true));
    }

    private async void LoadAndComputeStats()
    {
        if (_isInitializing) return;
        try
        {
            _entries = await Task.Run(ConnectionLogReader.Refresh);
            ComputeDashboard();
        }
        catch (Exception ex) { Debug.WriteLine($"StatisticsView: {ex.Message}"); }
    }

    /// <summary>Counts off the UI thread; a newer request makes an older result obsolete.</summary>
    private async void ComputeDashboard(bool forceGeo = false)
    {
        // A closed tab is recounted by Activate when it opens again.
        if (!_isActive) return;
        var entries = _entries;
        var period = SelectedPeriod;
        var filter = _verdictFilter;
        var rules = Main?.RulesSnapshot;
        var program = _program?.Key;
        var version = ++_computeVersion;
        _computedHour = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
        LogSummary summary;
        VolumeSummary volume;
        try
        {
            (summary, volume) = await Task.Run(() =>
            {
                ConnectionLogGeo.Resolve(entries, forceGeo);
                var now = DateTime.Now;
                return (LogStats.Compute(entries, period, filter, now, LongList + 1, rules, program),
                    VolumeStats.Compute(TrafficHistory.Instance.Snapshot(), period, now, LongList + 1, program));
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StatisticsView: {ex.Message}");
            return;
        }
        if (version != _computeVersion) return;
        Show(summary, volume);
        _ = ResolveTargetNamesAsync(summary);
    }

    internal void Show(LogSummary summary, VolumeSummary volume)
    {
        _summary = summary;
        _volume = volume;
        Apply(summary);
    }

    private static string Plural(int n, string one, string many) => Strings.T(n == 1 ? one : many, n);

    private static double Share(int count, int total) => total == 0 ? 0 : count * 100.0 / total;

    private static StatItem AppItem(RankRow r, int total, string subtitle) => new()
    {
        Name = string.IsNullOrWhiteSpace(r.Name) ? Strings.T("UnknownApp") : r.Name,
        Subtitle = subtitle,
        IconPath = r.AppPath,
        Scope = r.AppPath.Length > 0 ? new LogScope(r.AppPath) : null,
        Count = r.Count,
        Percentage = Share(r.Count, total),
        TooltipText = r.AppPath
    };

    /// <summary>The first rows of a list, or all of them once expanded, with the button that switches.</summary>
    private void Fill<T>(ItemsControl list, System.Windows.Controls.Button more, List<T> rows, Func<T, StatItem> item)
    {
        var expanded = _expanded.Contains(list);
        list.ItemsSource = rows.Take(expanded ? LongList : ShortList).Select(item).ToList();
        more.Visibility = rows.Count > ShortList ? Visibility.Visible : Visibility.Collapsed;
        more.Content = expanded ? Strings.T("ChangelogShowLess")
            : rows.Count > LongList ? Strings.T("StatsShowTop", LongList) : Strings.T("StatsShowAll", rows.Count);
        // Next to an open list the other card keeps its own height instead of growing with it.
        var card = CardOf(list);
        var row = ((Grid)card.Parent).Children.OfType<Border>().Where(c => Grid.GetRow(c) == Grid.GetRow(card)).ToList();
        var open = _expanded.Any(l => row.Contains(CardOf((ItemsControl)l)));
        foreach (var c in row) c.VerticalAlignment = open ? VerticalAlignment.Top : VerticalAlignment.Stretch;
    }

    private static Border CardOf(ItemsControl list) => (Border)((FrameworkElement)list.Parent).Parent;

    private static string VolumeName(string path) => path == ProcessBandwidthService.SystemName ? path : AppIdentity.DisplayFileName(path);

    private void ApplyVolume()
    {
        ApplyVolumeCard();
        Fill(VolumeList, VolumeMore, _volume.Apps, r => new StatItem
        {
            Name = VolumeName(r.AppPath),
            Subtitle = $"↓ {NetworkSpeedService.FormatBytes(r.Down)}  ·  ↑ {NetworkSpeedService.FormatBytes(r.Up)}",
            IconPath = r.AppPath,
            Scope = new LogScope(r.AppPath),
            ValueText = NetworkSpeedService.FormatBytes(r.Total),
            Percentage = _volume.Total == 0 ? 0 : r.Total * 100.0 / _volume.Total,
            TooltipText = r.AppPath == ProcessBandwidthService.SystemName ? Strings.T("TrafficSystemNote") : AppIdentity.ShowPath(r.AppPath)
        });
    }

    private static readonly System.Windows.Media.Brush DownBrush = Frozen(0x00, 0xE5, 0xFF), UpBrush = Frozen(0x22, 0xC5, 0x5E); // as on Traffic

    private static System.Windows.Media.Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void ApplyTimeline(LogSummary s)
    {
        var volume = ModeVolumeRadio.IsChecked == true;
        void Color(DependencyObject target, DependencyProperty property, System.Windows.Media.Brush bytes, string counts)
        {
            if (volume) target.SetValue(property, bytes);
            else ((FrameworkElement)target).SetResourceReference(property, counts);
        }
        Color(Timeline, TimelineChart.AllowedBrushProperty, DownBrush, "BadgeAllowFgBrush");
        Color(Timeline, TimelineChart.BlockedBrushProperty, UpBrush, "BadgeBlockFgBrush");
        Color(LegendAllowedDot, System.Windows.Shapes.Shape.FillProperty, DownBrush, "BadgeAllowFgBrush");
        Color(LegendBlockedDot, System.Windows.Shapes.Shape.FillProperty, UpBrush, "BadgeBlockFgBrush");
        LegendAllowed.Text = Strings.T(volume ? "LegendDownload" : "StatsAllowed");
        LegendBlocked.Text = Strings.T(volume ? "LegendUpload" : "StatsBlocked");
        Timeline.Volume = volume;
        Timeline.Hourly = s.Hourly;
        Timeline.Buckets = volume ? _volume.Timeline : s.Timeline;
        var empty = volume && _volume.Total == 0;
        Timeline.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        TimelineHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Apply(LogSummary s)
    {
        var total = s.Total;
        if (IsEmpty(s))
        {
            DashboardView.Visibility = Visibility.Collapsed;
            EmptyState.Visibility = Visibility.Visible;
            // An empty log explains what will appear; otherwise only this period is empty.
            var logEmpty = _entries.Count == 0;
            EmptyMsg.Text = Strings.T(logEmpty ? "NoLogs" : "StatsNoDataPeriod");
            EmptyHint.Visibility = logEmpty ? Visibility.Visible : Visibility.Collapsed;
            TotalEventsVal.Text = "0";
            BlockedEventsVal.Text = "0";
            AllowedEventsVal.Text = "0";
            return;
        }

        DashboardView.Visibility = Visibility.Visible;
        EmptyState.Visibility = Visibility.Collapsed;

        var culture = LogStats.UiCulture;
        int allowed = total - s.Blocked;
        TotalEventsVal.Text = total.ToString("N0", culture);
        BlockedEventsVal.Text = s.Blocked.ToString("N0", culture);
        BlockedPctVal.Text = $" ({Share(s.Blocked, total):F0}%)";
        AllowedEventsVal.Text = allowed.ToString("N0", culture);
        AllowedPctVal.Text = $" ({Share(allowed, total):F0}%)";

        ShowChange(TotalChange, s.Before is { } b ? (total, b.Total) : null, n => n.ToString("N0", culture));
        ShowChange(BlockedChange, s.Before is { } bb ? (s.Blocked, bb.Blocked) : null, n => n.ToString("N0", culture));
        ShowChange(AllowedChange, s.Before is { } ba ? (allowed, ba.Total - ba.Blocked) : null, n => n.ToString("N0", culture));

        ScopeVal.Text = Plural(s.UniqueCountries, "StatsCountryOne", "StatsCountriesCount");
        CardScopeDesc.Text = _program == null ? Strings.T("StatsScopeDetail", s.UniqueApps, s.UniqueIps) : Plural(s.UniqueIps, "StatsTargetsOne", "StatsTargetsMany");
        // Lists of programs say nothing about a single one.
        foreach (var card in new[] { TopAppsCard, VolumeCard, MostBlockedCard, NewAppsCard })
            card.Visibility = _program == null ? Visibility.Visible : Visibility.Collapsed;

        int inbound = total - s.Outbound;
        double outPct = Share(s.Outbound, total), inPct = Share(inbound, total);
        OutboundCountVal.Text = s.Outbound.ToString("N0", culture);
        OutboundPctVal.Text = $" ({outPct:F0}%)";
        InboundCountVal.Text = inbound.ToString("N0", culture);
        InboundPctVal.Text = $" ({inPct:F0}%)";
        ColOutboundBar.Width = new GridLength(Math.Max(1, outPct), GridUnitType.Star);
        ColInboundBar.Width = new GridLength(Math.Max(1, inPct), GridUnitType.Star);

        ApplyTimeline(s);
        ApplyVolume();

        Fill(TopAppsList, TopAppsMore, s.Apps, r => AppItem(r, total, ""));
        Fill(TopCountriesList, TopCountriesMore, s.Countries, c => new StatItem
        {
            Name = CountryDisplay.Label(c.Geo),
            CountryCode = c.Geo.Iso2 ?? "",
            HasCountry = true,
            CountryLabel = CountryDisplay.Label(c.Geo),
            Count = c.Count,
            Percentage = Share(c.Count, total),
            Scope = new LogScope(Country: c.Geo.Iso2)
        });
        Fill(ServicesList, ServicesMore, s.Services, r =>
        {
            var port = int.Parse(r.Key, CultureInfo.InvariantCulture);
            var name = ServiceNames.Get(port);
            var programs = Programs(r);
            return new StatItem
            {
                Name = name ?? $"Port {port}",
                Subtitle = string.Join("  ·  ", new[] { name != null ? $"Port {port}" : "", programs }.Where(t => t.Length > 0)),
                Count = r.Count,
                Percentage = Share(r.Count, total),
                Scope = new LogScope(Port: port)
            };
        });
        ApplyTargets(s);
        Fill(MostBlockedList, MostBlockedMore, s.MostBlocked, r => AppItem(r, s.Blocked, Plural(r.Distinct, "StatsTargetsOne", "StatsTargetsMany")));
        // Shares among the new programs; against all events they would all read 0 %.
        var newTotal = s.NewApps.Sum(r => r.Count);
        Fill(NewAppsList, NewAppsMore, s.NewApps, r => AppItem(r, newTotal, Strings.T("StatsFirstSeen", r.First.ToString("g", LogStats.UiCulture))));
    }

    /// <summary>How many programs were involved; with one chosen it would read "1 program" on every row.</summary>
    private string Programs(RankRow r) => _program == null ? Plural(r.Distinct, "StatsProgramsOne", "StatsProgramsMany") : "";

    private void ApplyTargets(LogSummary s)
    {
        Fill(TargetsList, TargetsMore, s.Targets, r =>
        {
            var geo = GeoCountry.Lookup(r.Key);
            var host = HostNames.Known(r.Key);
            return new StatItem
            {
                Name = HostNames.Label(host, r.Key),
                Subtitle = Programs(r),
                CountryCode = geo.HasCountry ? geo.Iso2 ?? "" : "",
                HasCountry = geo.HasCountry,
                CountryLabel = CountryDisplay.Label(geo),
                Count = r.Count,
                Percentage = Share(r.Count, s.Total),
                TooltipText = host != null ? $"{host} ({r.Key})" : r.Key,
                Scope = new LogScope(Address: r.Key)
            };
        });
    }

    /// <summary>Looks up the names of the shown targets once and shows them when they arrive.</summary>
    private async Task ResolveTargetNamesAsync(LogSummary s)
    {
        var missing = s.Targets.Take(_expanded.Contains(TargetsList) ? LongList : ShortList).Where(r => HostNames.Known(r.Key) == null).Select(r => HostNames.ResolveAsync(r.Key)).ToList();
        if (missing.Count == 0) return;
        var names = await Task.WhenAll(missing);
        if (names.Any(n => n != null) && ReferenceEquals(s, _summary)) ApplyTargets(s);
    }

    private void PeriodCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing)
            ComputeDashboard();
    }

    private void FilterRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || FilterBlockedRadio == null || FilterAllowedRadio == null) return;

        if (FilterBlockedRadio.IsChecked == true)
            _verdictFilter = StatVerdictFilter.BlockedOnly;
        else if (FilterAllowedRadio.IsChecked == true)
            _verdictFilter = StatVerdictFilter.AllowedOnly;
        else
            _verdictFilter = StatVerdictFilter.All;

        ComputeDashboard();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        LoadAndComputeStats();
    }
}
