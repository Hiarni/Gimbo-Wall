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
    public string CountFormatted => Count.ToString("N0", LogStats.UiCulture);
    public string? TooltipText { get; set; } // null: no tooltip, an empty text showed an empty box
    /// <summary>Program or address the row opens in the connections list; empty for countries and services.</summary>
    public string AppPath { get; set; } = "";
    public string Address { get; set; } = "";
    public bool IsClickable => AppPath.Length > 0 || Address.Length > 0;
}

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

    public StatisticsView()
    {
        InitializeComponent();
        GeoCountry.Updated += OnGeoUpdated;
        PopulatePeriods();
        RefreshLanguage();
        _isInitializing = false;

        _autoRefreshTimer.Tick += (_, _) => AutoRefreshTick();
        Timeline.RangeClicked += (from, to) => Main?.ShowConnectionsBetween(from, to, SelectedVerdict);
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
        if ((sender as FrameworkElement)?.DataContext is not StatItem item) return;
        // The list shows what the dashboard counted: its period and verdict, blocked only for "most blocked".
        var verdict = MostBlockedList.ItemsSource is IEnumerable<StatItem> blocked && blocked.Contains(item) ? Verdict.Block : SelectedVerdict;
        if (item.AppPath.Length > 0) Main?.ShowConnectionsFor(item.AppPath, SelectedPeriod, verdict);
        else if (item.Address.Length > 0) Main?.ShowConnectionsTo(item.Address, SelectedPeriod, verdict);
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
        UpdateSessionVolume();
        // New rows would take the keyboard focus away from the one being read.
        if (System.Windows.Input.Keyboard.FocusedElement is FrameworkElement { DataContext: StatItem }) return;
        try
        {
            // The reader returns the same snapshot when nothing was appended, so the
            // dashboard is only recomputed when there is something new.
            var entries = await Task.Run(ConnectionLogReader.Refresh);
            // Periods are counted back from now: a new hour moves them even when nothing was logged (protection off overnight).
            var hour = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
            if (ReferenceEquals(entries, _entries) && hour == _computedHour) return;
            _entries = entries;
            ComputeDashboard();
        }
        catch (Exception ex) { Debug.WriteLine($"StatisticsView: {ex.Message}"); }
    }

    private void UpdateSessionVolume()
    {
        try
        {
            var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
            DataVolumeVal.Text = $"↓ {NetworkSpeedService.FormatBytes(snapshot.TotalBytesReceived)}";
            DataVolumeDesc.Text = $"↑ {NetworkSpeedService.FormatBytes(snapshot.TotalBytesSent)} · {Strings.T("StatsSessionData")}";
        }
        catch { }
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
        LegendAllowed.Text = Strings.T("StatsAllowed");
        LegendBlocked.Text = Strings.T("StatsBlocked");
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

        UpdateSessionVolume();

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
        UpdateSessionVolume();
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
        var version = ++_computeVersion;
        _computedHour = DateTime.Now.Date.AddHours(DateTime.Now.Hour);
        LogSummary summary;
        try
        {
            summary = await Task.Run(() =>
            {
                ConnectionLogGeo.Resolve(entries, forceGeo);
                return LogStats.Compute(entries, period, filter, DateTime.Now, rules: rules);
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StatisticsView: {ex.Message}");
            return;
        }
        if (version != _computeVersion) return;
        _summary = summary;
        Apply(summary);
        _ = ResolveTargetNamesAsync(summary);
    }

    private static string Plural(int n, string one, string many) => Strings.T(n == 1 ? one : many, n);

    private static double Share(int count, int total) => total == 0 ? 0 : count * 100.0 / total;

    private static StatItem AppItem(RankRow r, int total, string subtitle) => new()
    {
        Name = string.IsNullOrWhiteSpace(r.Name) ? Strings.T("UnknownApp") : r.Name,
        Subtitle = subtitle,
        IconPath = r.AppPath,
        AppPath = r.AppPath,
        Count = r.Count,
        Percentage = Share(r.Count, total),
        TooltipText = r.AppPath
    };

    private void Apply(LogSummary s)
    {
        var total = s.Total;
        if (total == 0)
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

        ScopeVal.Text = Plural(s.UniqueCountries, "StatsCountryOne", "StatsCountriesCount");
        CardScopeDesc.Text = Strings.T("StatsScopeDetail", s.UniqueApps, s.UniqueIps);

        int inbound = total - s.Outbound;
        double outPct = Share(s.Outbound, total), inPct = Share(inbound, total);
        OutboundCountVal.Text = s.Outbound.ToString("N0", culture);
        OutboundPctVal.Text = $" ({outPct:F0}%)";
        InboundCountVal.Text = inbound.ToString("N0", culture);
        InboundPctVal.Text = $" ({inPct:F0}%)";
        ColOutboundBar.Width = new GridLength(Math.Max(1, outPct), GridUnitType.Star);
        ColInboundBar.Width = new GridLength(Math.Max(1, inPct), GridUnitType.Star);

        Timeline.Buckets = s.Timeline;
        Timeline.Hourly = s.Hourly;

        TopAppsList.ItemsSource = s.Apps.Select(r => AppItem(r, total, "")).ToList();
        TopCountriesList.ItemsSource = s.Countries.Select(c => new StatItem
        {
            Name = CountryDisplay.Label(c.Geo),
            CountryCode = c.Geo.Iso2 ?? "",
            HasCountry = true,
            CountryLabel = CountryDisplay.Label(c.Geo),
            Count = c.Count,
            Percentage = Share(c.Count, total)
        }).ToList();
        ServicesList.ItemsSource = s.Services.Select(r =>
        {
            var port = int.Parse(r.Key, CultureInfo.InvariantCulture);
            var name = ServiceNames.Get(port);
            var programs = Plural(r.Distinct, "StatsProgramsOne", "StatsProgramsMany");
            return new StatItem
            {
                Name = name ?? $"Port {port}",
                Subtitle = name != null ? $"Port {port}  ·  {programs}" : programs,
                Count = r.Count,
                Percentage = Share(r.Count, total)
            };
        }).ToList();
        ApplyTargets(s);
        MostBlockedList.ItemsSource = s.MostBlocked
            .Select(r => AppItem(r, s.Blocked, Plural(r.Distinct, "StatsTargetsOne", "StatsTargetsMany"))).ToList();
        // Shares among the new programs; against all events they would all read 0 %.
        var newTotal = s.NewApps.Sum(r => r.Count);
        NewAppsList.ItemsSource = s.NewApps
            .Select(r => AppItem(r, newTotal, Strings.T("StatsFirstSeen", r.First.ToString("g", LogStats.UiCulture)))).ToList();
    }

    private void ApplyTargets(LogSummary s)
    {
        TargetsList.ItemsSource = s.Targets.Select(r =>
        {
            var geo = GeoCountry.Lookup(r.Key);
            var host = HostNames.Known(r.Key);
            return new StatItem
            {
                Name = HostNames.Label(host, r.Key),
                Subtitle = Plural(r.Distinct, "StatsProgramsOne", "StatsProgramsMany"),
                CountryCode = geo.HasCountry ? geo.Iso2 ?? "" : "",
                HasCountry = geo.HasCountry,
                CountryLabel = CountryDisplay.Label(geo),
                Count = r.Count,
                Percentage = Share(r.Count, s.Total),
                TooltipText = host != null ? $"{host} ({r.Key})" : r.Key,
                Address = r.Key
            };
        }).ToList();
    }

    /// <summary>Looks up the names of the top targets once and shows them when they arrive.</summary>
    private async Task ResolveTargetNamesAsync(LogSummary s)
    {
        var missing = s.Targets.Where(r => HostNames.Known(r.Key) == null).Select(r => HostNames.ResolveAsync(r.Key)).ToList();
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
