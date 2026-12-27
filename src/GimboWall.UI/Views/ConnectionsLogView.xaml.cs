using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Converters;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using WpfClipboard = System.Windows.Clipboard;
using UserControl = System.Windows.Controls.UserControl;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using RadioButton = System.Windows.Controls.RadioButton;

namespace GimboWall.UI.Views;

/// <summary>One row of the connections list; a view of a log entry.</summary>
public class LogItem : INotifyPropertyChanged
{
    public ConnectionLogEntry Entry { get; init; } = new();
    /// <summary>Name of the day group: today, yesterday or the date.</summary>
    public string Day { get; init; } = "";
    public DateTime Time => Entry.Timestamp;
    public string TimeText => Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public Verdict Verdict => Entry.Verdict;
    public Direction Direction => Entry.Direction;
    public string AppPath => Entry.AppPath;
    public string DisplayName => Entry.DisplayName;
    public string RemoteEndpoint => Entry.RemoteEndpoint;
    public string RemoteAddress => Entry.RemoteAddress;
    /// <summary>Read on demand only: the log rebuilds the line on every read.</summary>
    public string RawLine => Entry.RawLine;
    public GeoResult Geo => Entry.Geo;
    public bool HasCountry => Geo.HasCountry;
    public string CountryCode => Geo.HasCountry ? Geo.Iso2 ?? "" : "";
    public string CountryLabel => CountryDisplay.Label(Geo);

    public string ProcessId { get; set; } = "";
    /// <summary>Numeric PID for sorting; the log writes "PID 1234".</summary>
    public int Pid => int.TryParse(ProcessId.AsSpan(ProcessId.LastIndexOf(' ') + 1), out var pid) ? pid : 0;
    public string PidText => Pid > 0 ? Pid.ToString(CultureInfo.InvariantCulture) : "";

    public string DirectionLabel => Strings.T(Direction == Direction.Inbound ? "Inbound" : "Outbound");
    public string DirText => $"{(Direction == Direction.Inbound ? "↓" : "↑")} {(Entry.Protocol.Length > 0 ? Entry.Protocol : DirectionLabel)}";

    private string? _host;
    /// <summary>Reverse-DNS name, once known.</summary>
    public string? Host
    {
        get => _host;
        set { _host = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Target))); }
    }
    public string Target => RemoteAddress.Length > 0 ? HostNames.Label(_host, RemoteAddress) : RemoteEndpoint;
    public string ServiceText => LogStats.ServicePort(Entry) is > 0 and var port ? "  ·  " + ServiceNames.Label(port) : "";

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class ConnectionsLogView : UserControl
{
    private readonly List<LogItem> _allItems = new();
    private List<LogItem> _shown = new();
    // The filter result newest first: every sort starts from it, so equal values stay newest first whatever was sorted before.
    private List<LogItem> _filtered = new();
    // Equal to _sortVersion once the list on screen belongs to the current filter and sort.
    private int _shownVersion;
    private IReadOnlyList<ConnectionLogEntry> _entries = Array.Empty<ConnectionLogEntry>();
    private bool _isInitializing = true;
    private bool _isActive;
    private LogScope _scope = new();
    private (DateTime From, DateTime To)? _range;
    private bool _selectNewest;
    private DataGridLength[] _columnWidths = Array.Empty<DataGridLength>();
    private LogItem? _detail;
    private bool _detailAllow;
    private int _detailVersion;
    private bool _suppressFilter;
    private int _loadVersion;
    private DateTime _loadedDay;
    // A forced load superseded by a newer plain one must still rebuild the rows.
    private bool _rebuildPending;
    private readonly System.Windows.Threading.DispatcherTimer _searchDebounce = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public ConnectionsLogView()
    {
        _isInitializing = true;
        InitializeComponent();
        _isInitializing = false;
        RefreshLanguage();
        GeoCountry.Updated += OnGeoUpdated;
        _columnWidths = LogGrid.Columns.Select(c => c.Width).ToArray();
        _searchDebounce.Tick += (_, _) => { _searchDebounce.Stop(); ApplyFilter(); };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) return;
            Dispatcher.BeginInvoke(RestoreColumnWidths, System.Windows.Threading.DispatcherPriority.Loaded);
            // Shown again from the tray on a later day: "Today" and "Yesterday" would name the wrong days.
            if (_isActive && DateTime.Today != _loadedDay) LoadLogs();
        };
    }

    private MainWindow? Main => Window.GetWindow(this) as MainWindow;

    public void Activate()
    {
        if (_isActive) return;
        _isActive = true;
        LoadLogs();
    }

    public void Deactivate()
    {
        _isActive = false;
    }

    /// <summary>Shows only the connections within the scope, optionally in a period and of one verdict, and selects the newest one.</summary>
    public void ShowFor(LogScope scope, StatPeriod period = StatPeriod.AllTime, Verdict? verdict = null)
    {
        ResetFilters(period, verdict);
        _scope = scope with { App = string.IsNullOrWhiteSpace(scope.App) ? null : scope.App, Address = string.IsNullOrWhiteSpace(scope.Address) ? null : scope.Address };
        _selectNewest = true;
        LoadLogs();
    }

    /// <summary>Shows only the connections from <paramref name="from"/> (inclusive) to <paramref name="to"/> (exclusive), optionally of one verdict and one program.</summary>
    public void ShowRange(DateTime from, DateTime to, Verdict? verdict, string? appPath = null)
    {
        ResetFilters(StatPeriod.AllTime, verdict);
        _scope = new LogScope(appPath);
        // The window replaces the period pills; clicking one of them drops it again.
        AllPeriodRadio.IsChecked = false;
        _range = (from, to);
        _selectNewest = true;
        LoadLogs();
    }

    public static bool InRange(DateTime time, DateTime from, DateTime to) => time >= from && time < to;

    private RadioButton AllPeriodRadio => (RadioButton)PeriodPills.Children[^1];

    /// <summary>Back to all entries (or the given period and verdict); the caller filters once afterwards.</summary>
    private void ResetFilters(StatPeriod period = StatPeriod.AllTime, Verdict? verdict = null)
    {
        _suppressFilter = true;
        SearchBox.Text = string.Empty;
        _searchDebounce.Stop();
        (verdict == Verdict.Block ? FilterBlockedRadio : verdict == Verdict.Allow ? FilterAllowedRadio : FilterAllRadio).IsChecked = true;
        DirAllRadio.IsChecked = true;
        PeriodPills.Children.OfType<RadioButton>().First(r => r.Tag is StatPeriod p && p == period).IsChecked = true;
        _scope = new();
        _range = null;
        _suppressFilter = false;
    }

    /// <summary>"Sun 12/13 14:00–15:00" for an hour, "Sun 12/13" for a day.</summary>
    private static string RangeText((DateTime From, DateTime To) r)
    {
        var day = r.From.ToString(Strings.Current == Lang.De ? "ddd d.M." : "ddd M/d", LogStats.UiCulture);
        return r.To - r.From >= TimeSpan.FromDays(1) ? day : $"{day} {r.From:HH:mm}–{r.To:HH:mm}";
    }

    private void OnGeoUpdated()
    {
        if (!_isActive) return;
        Dispatcher.BeginInvoke(async () =>
        {
            // Up to 130k entries: off the UI thread, as in LoadLogs.
            var entries = _entries;
            try { await Task.Run(() => ConnectionLogGeo.Resolve(entries, force: true)); }
            catch (Exception ex)
            {
                Debug.WriteLine($"ConnectionsLogView: {ex.Message}");
                return;
            }
            ApplyFilter();
        });
    }

    public void RefreshLanguage()
    {
        SearchPlaceholder.Text = Strings.T("SearchLog");
        RefreshBtnText.Text = Strings.T("Refresh");
        CopyBtnText.Text = Strings.T("CopyAll");
        ClearBtnText.Text = Strings.T("ClearLog");
        OpenFileBtnText.Text = Strings.T("OpenFile");
        EmptyHint.Text = Strings.T("NoLogsHint");
        ResetFilterBtn.Content = Strings.T("LogResetFilter");
        PathInfoText.Text = BlockedLog.LogPath;
        ColTime.Header = Strings.T("LogTime");
        ColAction.Header = Strings.T("Action");
        ColDir.Header = Strings.T("Direction");
        ColProg.Header = Strings.T("Program");
        ColCountry.Header = Strings.T("Country");
        ColDest.Header = Strings.T("Destination");

        FilterAllRadio.Content = Strings.T("All");
        FilterBlockedRadio.Content = Strings.T("Block");
        FilterAllowedRadio.Content = Strings.T("Allow");
        DirAllRadio.ToolTip = Strings.T("LogBothDirections");
        DirOutRadio.ToolTip = Strings.T("Outbound");
        DirInRadio.ToolTip = Strings.T("Inbound");
        foreach (var r in new[] { DirAllRadio, DirOutRadio, DirInRadio })
            System.Windows.Automation.AutomationProperties.SetName(r, (string)r.ToolTip);
        var periodKeys = new[] { "StatsPeriodToday", "LogPeriod24h", "LogPeriod7d", "LogPeriod30d", "All" };
        for (int i = 0; i < periodKeys.Length; i++)
            ((RadioButton)PeriodPills.Children[i]).Content = Strings.T(periodKeys[i]);

        DecidedLbl.Text = Strings.T("LogDecidedBy");
        TargetLbl.Text = Strings.T("Destination");
        FromLbl.Text = Strings.T("LogFrom");
        ProgramLbl.Text = Strings.T("Program");
        SignatureLbl.Text = Strings.T("LogSignature");
        TodayLbl.Text = Strings.T("LogToday");
        DetailRuleBtn.Content = Strings.T("LogOpenRule");
        DetailCloseBtn.ToolTip = Strings.T("LogCloseDetails");
        System.Windows.Automation.AutomationProperties.SetName(DetailCloseBtn, Strings.T("LogCloseDetails"));
        ScopeClearBtn.ToolTip = Strings.T("LogShowAll");
        System.Windows.Automation.AutomationProperties.SetName(ScopeClearBtn, Strings.T("LogShowAll"));

        SearchClearBtn.ToolTip = Strings.T("CloseSearchTooltip");
        System.Windows.Automation.AutomationProperties.SetName(SearchClearBtn, Strings.T("CloseSearchTooltip"));

        if (!_isInitializing)
        {
            // Day names are part of the rows, so they are rebuilt in the new language.
            if (_isActive) LoadLogs(force: true);
            else
            {
                _rebuildPending = true; // Activate's load rebuilds them
                ApplyFilter();
            }
        }
    }

    /// <summary>Reads the log off the UI thread; the rows are rebuilt only when the log changed, the day changed or force is set.</summary>
    public async void LoadLogs(bool force = false)
    {
        var version = ++_loadVersion;
        _rebuildPending |= force;
        IReadOnlyList<ConnectionLogEntry> entries;
        try
        {
            entries = await Task.Run(() =>
            {
                var read = ConnectionLogReader.Refresh();
                ConnectionLogGeo.Resolve(read);
                return read;
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ConnectionsLogView: {ex.Message}");
            return;
        }
        // A newer load (for example Activate followed by ShowFor) supersedes this one.
        if (version != _loadVersion) return;

        var now = DateTime.Now;
        if (!_rebuildPending && ReferenceEquals(entries, _entries) && now.Date == _loadedDay)
        {
            ApplyFilter();
            return;
        }
        _rebuildPending = false;
        _entries = entries;
        _loadedDay = now.Date;
        _allItems.Clear();
        string? lastDayLabel = null;
        var lastDay = DateTime.MinValue;
        for (int i = _entries.Count - 1; i >= 0; i--) // Most recent first
        {
            var entry = _entries[i];
            var day = entry.Timestamp.Date;
            if (lastDayLabel == null || day != lastDay)
            {
                lastDay = day;
                lastDayLabel = LogStats.DayLabel(day, now);
            }
            _allItems.Add(new LogItem
            {
                Entry = entry,
                Day = lastDayLabel,
                ProcessId = entry.ProcessId,
                Host = HostNames.Known(entry.RemoteAddress),
            });
        }

        ApplyFilter();
        _ = ResolveRecentHostsAsync();
    }

    /// <summary>Looks up the names of the addresses at the top of the list; the rows update when they arrive.</summary>
    private async Task ResolveRecentHostsAsync()
    {
        var lookups = _allItems.Take(150).Select(x => x.RemoteAddress).Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Where(a => HostNames.Known(a) == null)
            .Select(HostNames.ResolveAsync).ToList();
        if (lookups.Count == 0) return;
        await Task.WhenAll(lookups);
        foreach (var item in _allItems)
            if (item.Host == null && HostNames.Known(item.RemoteAddress) is { } host) item.Host = host;
    }

    private RadioButton? SelectedPeriodRadio => PeriodPills.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true);

    private StatPeriod SelectedPeriod => SelectedPeriodRadio?.Tag as StatPeriod? ?? StatPeriod.AllTime;

    /// <summary>Groups by day without reflection: about a fifth of the time of a PropertyGroupDescription (200,000 rows: 115 ms instead of 530 ms).</summary>
    private sealed class DayGroupDescription : GroupDescription
    {
        public override object GroupNameFromItem(object item, int level, CultureInfo culture) => ((LogItem)item).Day;
    }

    private static readonly DayGroupDescription DayGroups = new();

    private (string Member, ListSortDirection Direction)? _sort;
    private int _sortVersion;

    /// <summary>The built-in sort compares by reflection on the UI thread (200,000 rows: up to 2 s); this one sorts in the background and survives a filter change.</summary>
    private void LogGrid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        if (string.IsNullOrEmpty(e.Column.SortMemberPath)) return;
        var direction = e.Column.SortDirection == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        _sort = (e.Column.SortMemberPath, direction);
        ShowSorted(LogGrid.SelectedItem as LogItem, scroll: false);
    }

    /// <summary>The list on screen stays until the sorted one is ready, so a filter change never shows it unsorted under the arrow.</summary>
    private async void ShowSorted(LogItem? select, bool scroll)
    {
        if (_sort is not { } sort) return;
        var version = ++_sortVersion;
        var items = _filtered;
        List<LogItem> sorted;
        try { sorted = await Task.Run(() => Sorted(items, sort.Member, sort.Direction)); }
        catch (Exception ex) { App.LogError("LogSort", ex); return; }
        // A newer sort or filter replaced the list meanwhile.
        if (version != _sortVersion || !ReferenceEquals(items, _filtered)) return;
        _shown = sorted;
        _shownVersion = version;
        ShowList();
        ShowSelection(select, scroll);
    }

    private void ShowSelection(LogItem? select, bool scroll)
    {
        LogGrid.SelectedItem = select;
        if (scroll && select != null) LogGrid.ScrollIntoView(select);
        // A new list can drop the selection without SelectionChanged (hidden in the tray), so the panel follows the selection here too.
        SyncDetails();
    }

    /// <summary>Stable, so rows with the same value stay newest first; text compares like the built-in sort (current culture).</summary>
    internal static List<LogItem> Sorted(IEnumerable<LogItem> items, string member, ListSortDirection direction)
    {
        Func<LogItem, object> key = member switch
        {
            nameof(LogItem.Time) => x => x.Time,
            nameof(LogItem.Verdict) => x => x.Verdict,
            nameof(LogItem.Pid) => x => x.Pid,
            nameof(LogItem.DirText) => x => x.DirText,
            nameof(LogItem.DisplayName) => x => x.DisplayName,
            nameof(LogItem.CountryLabel) => x => x.CountryLabel,
            nameof(LogItem.Target) => x => x.Target,
            _ => throw new ArgumentOutOfRangeException(nameof(member), member, null),
        };
        return (direction == ListSortDirection.Ascending ? items.OrderBy(key, Comparer<object>.Default) : items.OrderByDescending(key, Comparer<object>.Default)).ToList();
    }

    private void ShowList()
    {
        var view = new ListCollectionView(_shown);
        view.GroupDescriptions.Add(DayGroups);
        LogGrid.ItemsSource = view;
        // A new list clears the arrows; they show the sort that ShowSorted applies.
        foreach (var column in LogGrid.Columns)
            column.SortDirection = _sort is { } s && column.SortMemberPath == s.Member ? s.Direction : null;
        // A grouped list laid out before the columns got their width squeezes them all to the minimum for good.
        Dispatcher.BeginInvoke(RestoreColumnWidths, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void ApplyFilter()
    {
        if (_isInitializing || _suppressFilter || LogGrid == null) return;
        var filter = SearchBox.Text.Trim();
        var cutoff = LogStats.Cutoff(SelectedPeriod, DateTime.Now);
        IEnumerable<LogItem> q = _allItems.Where(x => x.Time >= cutoff);

        if (FilterBlockedRadio.IsChecked == true) q = q.Where(x => x.Verdict == Verdict.Block);
        else if (FilterAllowedRadio.IsChecked == true) q = q.Where(x => x.Verdict == Verdict.Allow);
        if (DirOutRadio.IsChecked == true) q = q.Where(x => x.Direction != Direction.Inbound);
        else if (DirInRadio.IsChecked == true) q = q.Where(x => x.Direction == Direction.Inbound);
        var scope = _scope;
        if (scope.App is { } scopeApp)
        {
            // Once, not per row: for a Store app it parses the package name.
            var scopeKey = LogStats.ProgramKey(scopeApp);
            q = q.Where(x => x.AppPath.Equals(scopeApp, StringComparison.OrdinalIgnoreCase)
                || LogStats.ProgramKey(x.AppPath).Equals(scopeKey, StringComparison.OrdinalIgnoreCase));
        }
        if (scope.Address != null) q = q.Where(x => x.RemoteAddress.Equals(scope.Address, StringComparison.OrdinalIgnoreCase));
        // As the statistics count them: the country of the address, and for inbound the port the service runs on here.
        if (scope.Country != null) q = q.Where(x => x.Entry.Geo.HasCountry && string.Equals(x.Entry.Geo.Iso2, scope.Country, StringComparison.OrdinalIgnoreCase));
        if (scope.Port > 0) q = q.Where(x => LogStats.ServicePort(x.Entry) == scope.Port);
        if (_range is { } range) q = q.Where(x => InRange(x.Time, range.From, range.To));

        if (!string.IsNullOrEmpty(filter))
        {
            q = q.Where(x =>
                x.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.AppPath.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.RemoteEndpoint.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.Target.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.ServiceText.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.DirText.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.ProcessId.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.CountryLabel.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                x.CountryCode.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        var previous = LogGrid.SelectedItem as LogItem;
        _filtered = q.ToList();
        CountBadge.Text = Strings.T(_filtered.Count == 1 ? "EntriesCountOne" : "EntriesCount", _filtered.Count);
        EmptyState.Visibility = _filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        // An empty log explains itself; an empty result offers the way back.
        var logEmpty = _allItems.Count == 0;
        EmptyMsg.Text = Strings.T(logEmpty ? "NoLogs" : "LogNoMatch");
        EmptyHint.Visibility = logEmpty ? Visibility.Visible : Visibility.Collapsed;
        ResetFilterBtn.Visibility = logEmpty ? Visibility.Collapsed : Visibility.Visible;

        ScopeText.Text = string.Join("  ·  ", new[]
        {
            scope.App != null ? Path.GetFileName(scope.App) : null,
            scope.Address,
            scope.Country != null ? CountryDisplay.Label(new GeoResult(GeoKind.Country, scope.Country)) : null,
            scope.Port > 0 ? ServiceNames.Get(scope.Port) is { } service ? $"{service} ({scope.Port})" : $"Port {scope.Port}" : null,
            _range is { } r ? RangeText(r) : null
        }.Where(s => s != null));
        ScopeChip.Visibility = ScopeText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ScopeChip.ToolTip = scope.App ?? ScopeText.Text;

        // The newest entry is first; otherwise the clicked one stays selected when it is still shown.
        // By its entry: a grown log builds new rows for the same entries.
        var select = _selectNewest ? _filtered.FirstOrDefault()
            : previous == null ? null : _filtered.FirstOrDefault(x => ReferenceEquals(x.Entry, previous.Entry));
        _selectNewest = false;
        if (_sort != null)
        {
            ShowSorted(select, scroll: true);
            return;
        }
        // A sort still running for the previous filter must not replace this list.
        _shownVersion = ++_sortVersion;
        _shown = _filtered;
        ShowList();
        ShowSelection(select, scroll: true);
    }

    private void RestoreColumnWidths()
    {
        if (LogGrid.Columns.All(c => c.ActualWidth > c.MinWidth)) return;
        for (int i = 0; i < _columnWidths.Length; i++) LogGrid.Columns[i].Width = _columnWidths[i];
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        var hasText = !string.IsNullOrEmpty(SearchBox?.Text);
        if (SearchPlaceholder != null)
            SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        if (SearchClearBtn != null)
            SearchClearBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        // Filtering the whole log on every key press stalls typing; filter once the typing pauses.
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    private void SearchClearBtn_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus();
    }

    private void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(SearchBox.Text))
        {
            SearchBox.Text = string.Empty;
            e.Handled = true;
        }
    }

    private void Filter_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (sender is RadioButton { Parent: StackPanel panel } && panel == PeriodPills) _range = null;
        ApplyFilter();
    }

    private void ScopeClear_Click(object sender, RoutedEventArgs e)
    {
        _scope = new();
        _range = null;
        // Back to a checked period pill when the time window had replaced them; checking it filters.
        if (SelectedPeriodRadio == null) AllPeriodRadio.IsChecked = true;
        else ApplyFilter();
    }

    private void ResetFilter_Click(object sender, RoutedEventArgs e)
    {
        ResetFilters();
        ApplyFilter();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadLogs();

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        // While a sort runs the screen still shows the previous filter: copy the rows of the current one, newest first.
        var rows = _shownVersion == _sortVersion ? _shown : _filtered;
        if (rows.Count == 0) return;
        try { WpfClipboard.SetText(string.Join(Environment.NewLine, rows.Select(x => x.RawLine))); }
        catch { return; } // held by another program
        Main?.ShowCopyFeedback($"{Strings.T("CopiedPrefix")}: {Strings.T(rows.Count == 1 ? "EntriesCountOne" : "EntriesCount", rows.Count)}");
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (ConfirmAndClearLog(Window.GetWindow(this))) LoadLogs(force: true);
    }

    /// <summary>Asks, then empties the connection log; shared with Settings › Clean up.</summary>
    internal static bool ConfirmAndClearLog(Window? owner)
    {
        if (!ConfirmDialog.Show(owner, Strings.T("ClearLog"), Strings.T("ClearLogConfirm"), Strings.T("ClearLog"), Strings.T("Cancel"), ConfirmIconType.Trash))
            return false;
        if (!BlockedLog.Clear())
        {
            ConfirmDialog.Show(owner, Strings.T("ClearLog"), Strings.T("ClearLogFailed"), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
            return false;
        }
        ConnectionLogReader.Reset();
        if (!TrafficHistory.Instance.Clear())
        {
            ConfirmDialog.Show(owner, Strings.T("ClearLog"), Strings.T("ClearVolumesFailed"), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
        }
        return true;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var path = BlockedLog.LogPath;
        if (!File.Exists(path)) return;
        try
        {
            // The editor runs without admin rights and the data folder is for admins only: it gets a copy.
            string copy;
            using (var target = ShellOpen.CreateUserCopy("blocked.log", out copy))
            using (var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                source.CopyTo(target);
            ShellOpen.Explorer($"\"{copy}\"");
        }
        catch (Exception ex)
        {
            App.LogError("OpenLog", ex);
            ConfirmDialog.Show(Window.GetWindow(this), "Gimbo Wall", Strings.T("LogOpenFailed", ex.Message), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
        }
    }

    /// <summary>Ctrl+C: the grid's own copy left out every column but time and process ID, and threw when the clipboard was in use.</summary>
    private void LogGrid_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control || LogGrid.SelectedItem is not LogItem item) return;
        e.Handled = true;
        Copy(item.RawLine);
    }

    private void LogGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) => SyncDetails();

    internal void SyncDetails()
    {
        if (LogGrid.SelectedItem is LogItem item)
        {
            if (!ReferenceEquals(item, _detail) || DetailPanel.Visibility != Visibility.Visible) ShowDetails(item);
        }
        else
        {
            _detail = null;
            _detailVersion++; // a host name still being looked up would open the panel again
            DetailPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void DetailClose_Click(object sender, RoutedEventArgs e)
    {
        LogGrid.SelectedItem = null;
        SyncDetails();
    }

    /// <summary>The current rule's verdict for the direction of this connection.</summary>
    private bool IsAllowedNow(LogItem item) => Main?.RuleFor(item.AppPath)?.GetVerdictFor(item.Direction) == Verdict.Allow;

    /// <summary>Allow only opens outbound (see MainWindow.SetVerdictFor), so a blocked inbound entry offers "open rule" only.
    /// svchost and Defender get no rule for the change, so it is not offered (it would only look applied).</summary>
    private bool CanToggleVerdict(LogItem item)
    {
        var allowed = IsAllowedNow(item);
        return (item.Direction != Direction.Inbound || allowed)
            && (allowed ? GimboWall.Service.Wfp.RealFirewall.CanBlock(item.AppPath) : GimboWall.Service.Wfp.RealFirewall.CanAllow(item.AppPath));
    }

    private void ShowDetails(LogItem item)
    {
        _detail = item;
        var version = ++_detailVersion;
        DetailPanel.DataContext = item;
        DetailPanel.Visibility = Visibility.Visible;
        var app = AppIdentity.ResolveName(item.AppPath);
        DetailTitle.Text = Strings.T(item.Direction == Direction.Inbound ? "LogDetailTitleIn" : "LogDetailTitleOut", app, item.Target);

        // Decided by, and how the rule stands now.
        var rule = Main?.RuleFor(item.AppPath);
        var ruleText = rule == null
            ? Strings.T("LogNoRule")
            : Strings.T("LogRuleState",
                Strings.T(rule.GetVerdictFor(item.Direction) == Verdict.Allow ? "LogAllowedWord" : "LogBlockedWord"),
                new DirectionDisplayConverter().Convert(rule, typeof(string), null!, CultureInfo.CurrentCulture),
                rule.CreatedAt.ToLocalTime().ToString("d", LogStats.UiCulture));
        var decision = DecisionText(item.Entry.Decision);
        DecidedVal.Text = decision == null ? ruleText : $"{decision}  ·  {ruleText}";

        var port = item.Entry.RemotePort;
        var inbound = item.Direction == Direction.Inbound;
        var service = ServiceNames.Get(inbound ? item.Entry.LocalPort : port);
        var named = service != null ? $" ({service})" : "";
        var endpoint = port > 0 ? $"{item.RemoteAddress} : {port}{(inbound ? "" : named)}" : item.RemoteEndpoint;
        // Inbound: the remote side is the caller, the local port is the service it called.
        TargetLbl.Text = Strings.T(inbound ? "LogRemote" : "Destination");
        FromLbl.Text = Strings.T(inbound ? "LogTo" : "LogFrom");
        TargetVal.Text = Join(item.Host, endpoint, item.HasCountry ? item.CountryLabel : null);
        FromVal.Text = Join(item.Entry.LocalPort > 0 ? $"Port {item.Entry.LocalPort}{(inbound ? named : "")}" : null,
            item.Entry.Protocol.Length > 0 ? item.Entry.Protocol : null, item.DirectionLabel);
        ProgramVal.Text = Join(item.AppPath, item.Pid > 0 ? $"PID {item.Pid}" : null);

        // Today for this program, counted over the whole log, not only the filtered rows; by program like "Only this program",
        // so a Store app's versions before and after an update count together.
        var today = DateTime.Today;
        var key = LogStats.ProgramKey(item.AppPath);
        // An ordinary program is its path: the key per line (twice per selection, on the UI thread) only for versioned ones.
        var byKey = !key.Equals(item.AppPath, StringComparison.OrdinalIgnoreCase);
        int count = 0, blocked = 0;
        var last = DateTime.MinValue;
        foreach (var e in _entries)
        {
            if (!e.AppPath.Equals(item.AppPath, StringComparison.OrdinalIgnoreCase)
                && !(byKey && LogStats.ProgramKey(e.AppPath).Equals(key, StringComparison.OrdinalIgnoreCase))) continue;
            if (e.Timestamp > last) last = e.Timestamp;
            if (e.Timestamp.Date != today) continue;
            count++;
            if (e.Verdict == Verdict.Block) blocked++;
        }
        TodayVal.Text = Strings.T("LogTodaySummary", count, blocked, LogStats.Ago(last, DateTime.Now));

        // The click does what the label says, even when a prompt or the rule list changed the program meanwhile.
        _detailAllow = !IsAllowedNow(item);
        DetailVerdictBtn.Content = Strings.T(_detailAllow ? "Allow" : "Block");
        DetailVerdictBtn.Visibility = CanToggleVerdict(item) ? Visibility.Visible : Visibility.Collapsed;

        SignatureVal.Text = Strings.T("PromptCheckingSignature");
        _ = ShowSignatureAsync(item.AppPath, version);
        if (item.Host == null && item.RemoteAddress.Length > 0) _ = ShowHostAsync(item, version);
    }

    private static string Join(params string?[] parts) => string.Join("  ·  ", parts.Where(p => !string.IsNullOrEmpty(p)));

    private static string? DecisionText(LogDecision decision) => decision switch
    {
        LogDecision.Rule => Strings.T("LogDecisionRule"),
        LogDecision.Prompt => Strings.T("LogDecisionPrompt"),
        LogDecision.Timeout => Strings.T("LogDecisionTimeout"),
        LogDecision.Mode => Strings.T("LogDecisionMode"),
        LogDecision.Killswitch => Strings.T("ModeKillswitchShort"),
        LogDecision.Temporary => Strings.T("LogDecisionTemporary"),
        _ => null
    };

    private async Task ShowSignatureAsync(string appPath, int version)
    {
        // Resolve never throws; a file it cannot read comes back unsigned.
        var identity = await Task.Run(() => AppIdentity.Resolve(appPath));
        if (version != _detailVersion) return;
        SignatureVal.Text = identity.IsSigned && !string.IsNullOrEmpty(identity.Publisher) ? Strings.T("SignedBy", identity.Publisher!)
            : identity.IsSigned ? Strings.T("Signed")
            : Strings.T("NoValidSignature");
    }

    private async Task ShowHostAsync(LogItem item, int version)
    {
        var host = await HostNames.ResolveAsync(item.RemoteAddress);
        if (host == null) return;
        item.Host = host;
        if (version == _detailVersion) ShowDetails(item);
    }

    private void DetailRule_Click(object sender, RoutedEventArgs e)
    {
        if (_detail != null) Main?.OpenRuleFor(_detail.AppPath);
    }

    private void DetailVerdict_Click(object sender, RoutedEventArgs e)
    {
        if (_detail != null) SetVerdict(_detail, _detailAllow);
    }

    private void SetVerdict(LogItem item, bool allow)
    {
        if (Main is not { } main) return;
        // The name in the log is chosen by the program itself: same check as "Allow anyway" on the start page.
        if (allow && !main.ConfirmAllowProgram(MainWindow.BlockedName(item.Entry), item.AppPath)) return;
        main.SetVerdictFor(item.AppPath, allow);
        // After the main window has applied the change.
        Dispatcher.BeginInvoke(() => { if (_detail != null) ShowDetails(_detail); }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void LogRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // The menu acts on the row under the mouse, so that row becomes the selection.
        if (sender is DataGridRow row) row.IsSelected = true;
    }

    /// <summary>The row the menu was opened on: a sort or filter landing while it is open hands the recycled row (and so the
    /// menu's DataContext) to another program, and "Block app" would block that one.</summary>
    private LogItem? _menuItem;

    internal LogItem? ItemOf(object sender) =>
        sender is MenuItem ? _menuItem : (sender as FrameworkElement)?.DataContext as LogItem;

    internal void LogRowMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu || menu.DataContext is not LogItem item) return;
        _menuItem = item;
        var items = menu.Items.OfType<MenuItem>().ToList();
        // Kept on the item: the click does what the header says, even when the rule changed while the menu was open.
        var allow = !IsAllowedNow(item);
        if (items.Count > 1) items[1].Tag = allow;
        var keys = new[]
        {
            "LogOpenRule", allow ? "LogAllowApp" : "LogBlockApp", "LogOnlyThisApp", "LogOnlyThisAddress",
            "LogCopyAddress", "LogCopyPath", "LogShowInFolder", "LogLookupAddress"
        };
        for (int i = 0; i < items.Count && i < keys.Length; i++) items[i].Header = Strings.T(keys[i]);
        var hasAddress = item.RemoteAddress.Length > 0;
        items[3].IsEnabled = items[4].IsEnabled = items[7].IsEnabled = hasAddress;
        items[1].Visibility = CanToggleVerdict(item) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void MenuOpenRule_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Main?.OpenRuleFor(item.AppPath);
    }

    private void MenuVerdict_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item && sender is MenuItem { Tag: bool allow }) SetVerdict(item, allow);
    }

    private void MenuOnlyApp_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) ShowFor(new LogScope(item.AppPath));
    }

    private void MenuOnlyAddress_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) ShowFor(new LogScope(Address: item.RemoteAddress));
    }

    private void Copy(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { WpfClipboard.SetText(text); } catch { return; }
        var shown = text.Length > 45 ? text[..20] + "…" + text[^22..] : text;
        Main?.ShowCopyFeedback($"{Strings.T("CopiedPrefix")}: {shown}");
    }

    private void MenuCopyAddress_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Copy(item.RemoteAddress);
    }

    private void MenuCopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) Copy(item.AppPath);
    }

    private void MenuFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { } item) ShellFolderHelper.OpenFolderAndSelect(item.AppPath);
    }

    private void MenuLookup_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is { RemoteAddress.Length: > 0 } item)
            ShellOpen.Url($"https://ipinfo.io/{Uri.EscapeDataString(item.RemoteAddress)}");
    }
}
