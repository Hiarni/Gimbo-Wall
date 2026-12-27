using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI.Controls;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using WPoint = System.Windows.Point;
using UserControl = System.Windows.Controls.UserControl;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using RadioButton = System.Windows.Controls.RadioButton;
using Brush = System.Windows.Media.Brush;
using WpfClipboard = System.Windows.Clipboard;

namespace GimboWall.UI.Views;

public partial class TrafficMonitorView : UserControl
{
    private static readonly Geometry EthernetGeometry = Geometry.Parse("M 15 20 L 18 17 H 20 C 21.1 17 22 16.1 22 15 V 6 C 22 4.9 21.1 4 20 4 H 4 C 2.9 4 2 4.9 2 6 V 15 C 2 16.1 2.9 17 4 17 H 6 L 9 20 Z M 6 8 V 10 M 10 8 V 10 M 14 8 V 10 M 18 8 V 10");
    private static readonly Geometry WifiGeometry = Geometry.Parse("M 12,19 L 12,19.01 M 8.5,15.5 C 10.5,13.8 13.5,13.8 15.5,15.5 M 5.5,12 C 9.2,8.5 14.8,8.5 18.5,12 M 2.5,8.5 C 8,3.5 16,3.5 21.5,8.5");
    private static readonly Geometry PauseGeometry = Geometry.Parse("M 6 4 H 8 V 16 H 6 Z M 12 4 H 14 V 16 H 12 Z");
    private static readonly Geometry PlayGeometry = Geometry.Parse("M 7 4 L 17 10 L 7 16 Z");

    static TrafficMonitorView()
    {
        EthernetGeometry.Freeze();
        WifiGeometry.Freeze();
        PauseGeometry.Freeze();
        PlayGeometry.Freeze();
    }

    private readonly AppSettings? _overrideSettings;
    private bool _isActive;
    private volatile bool _isViewVisible;
    private int _timeWindowSeconds = 60;
    private bool _isChartPaused;
    private string? _chartAdapterId;
    private Border? _activeRowBorder;
    private string? _activeMenuAppPath;
    private ContextMenu? _activeContextMenu;

    private AppSettings? CurrentSettings => _overrideSettings ?? App.Settings;

    public TrafficMonitorView() : this(null) { }

    internal TrafficMonitorView(AppSettings? settings)
    {
        _overrideSettings = settings;
        InitializeComponent();
        // The menu fills in AdapterSwitchMenu_Opened, which runs for the button and for a right-click.
        MenuToggleHelper.Attach(AdapterSwitchBtn, AdapterSwitchMenu);
        RefreshLanguage();

        // No own timer: SpeedUpdated (1 s, the sampler never stops) drives the refresh; a second one rebuilt the list twice a second.
        Loaded += (_, _) =>
        {
            _isViewVisible = IsVisible;
            RenderStabilityManager.Instance.RenderPausedChanged -= OnRenderPausedChanged;
            RenderStabilityManager.Instance.RenderPausedChanged += OnRenderPausedChanged;
            UpdateAdapterModeBadge();
            if (_isActive && IsVisible && !RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
        };
        IsVisibleChanged += (_, _) =>
        {
            _isViewVisible = IsVisible;
            if (_isActive && IsVisible && !RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
        };
        Unloaded += (_, _) =>
        {
            _isViewVisible = false;
            RenderStabilityManager.Instance.RenderPausedChanged -= OnRenderPausedChanged;
        };
    }

    private void OnRenderPausedChanged(bool paused)
    {
        if (!paused && _isActive && IsVisible) UpdateData();
    }

    public void Activate()
    {
        if (_isActive) return;
        _isActive = true;
        _isViewVisible = IsVisible;
        NetworkSpeedService.Instance.SpeedUpdated += OnSpeedUpdated;
        NetworkSpeedService.Instance.PreferredAdapterChanged += OnPreferredAdapterChanged;
        UpdateAdapterModeBadge();
        // Another adapter picked in the settings meanwhile: a paused chart would go on showing the old one's curve.
        var adapterId = NetworkSpeedService.Instance.PreferredAdapterId;
        if (_chartAdapterId != null && _chartAdapterId != adapterId) LiveTrafficGraph?.Reset(NetworkSpeedService.Instance.CurrentSnapshot);
        _chartAdapterId = adapterId;
        if (!RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
    }

    public void Deactivate()
    {
        if (!_isActive) return;
        _isActive = false;
        NetworkSpeedService.Instance.SpeedUpdated -= OnSpeedUpdated;
        NetworkSpeedService.Instance.PreferredAdapterChanged -= OnPreferredAdapterChanged;
    }

    private void OnPreferredAdapterChanged(string _)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnPreferredAdapterChanged(_));
            return;
        }

        UpdateAdapterModeBadge();
        _chartAdapterId = NetworkSpeedService.Instance.PreferredAdapterId;
        LiveTrafficGraph?.Reset(NetworkSpeedService.Instance.CurrentSnapshot);
        UpdateData();
    }

    internal void OnSpeedUpdated(NetworkSpeedSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            if (!_isActive || !_isViewVisible || RenderStabilityManager.Instance.IsRenderPaused) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (_isActive && IsVisible && !RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
            });
            return;
        }

        if (!_isActive || !IsVisible || RenderStabilityManager.Instance.IsRenderPaused) return;
        UpdateData();
    }

    public void RefreshLanguage()
    {
        DownTitleLbl.Text = Strings.T("LegendDownload");
        UpTitleLbl.Text = Strings.T("LegendUpload");
        LegendDownText.Text = Strings.T("LegendDownload");
        LegendUpText.Text = Strings.T("LegendUpload");

        Time1mBtn.Content = Strings.T("ChartTime1m");
        Time1mBtn.ToolTip = Strings.T("ChartTime1mTooltip");
        Time5mBtn.Content = Strings.T("ChartTime5m");
        Time5mBtn.ToolTip = Strings.T("ChartTime5mTooltip");
        Time10mBtn.Content = Strings.T("ChartTime10m");
        Time10mBtn.ToolTip = Strings.T("ChartTime10mTooltip");
        ChartPeakPill.ToolTip = Strings.T("ChartScaleTooltip");
        PauseChartBtn.ToolTip = _isChartPaused ? Strings.T("ChartResumeTooltip") : Strings.T("ChartPauseTooltip");

        UpdateWindowLabels();
        var sessionText = Strings.T("StatsSessionData");

        SessionTitleLbl.Text = sessionText;

        AdapterHeaderLbl.Text = Strings.T("TrafficActiveAdapter").Replace(":", "");
        AppsActiveLbl.Text = Strings.T("ActiveTransmittingApps") + ": ";
        ConsumersTitle.Text = Strings.T("TopConsumersHeader");
        ConsumersSubTitle.Text = Strings.T("TopConsumersSubtitle");
        EmptyStateText.Text = Strings.T("BandwidthNoTraffic");

        LiveTrafficGraph?.RefreshLanguage();
        UpdateScaleText();
        UpdateAdapterModeBadge();
    }

    internal static string RangeLabel(int seconds) => seconds switch
    {
        <= 60 => "60s",
        <= 300 => "5 min",
        _ => "10 min"
    };

    /// <summary>Chart title and peak labels name the chosen window, over which peak and average are computed.</summary>
    private void UpdateWindowLabels()
    {
        var rangeLabel = RangeLabel(_timeWindowSeconds);
        ChartTitleText.Text = $"{Strings.T("TrafficTelemetryTitle")} ({rangeLabel})";
        DownPeakLbl.Text = UpPeakLbl.Text = $"{Strings.T("PeakSpeed")} ({rangeLabel}): ";
        AvgLbl.Text = $"{Strings.T("AvgSpeed")} ({rangeLabel}): ";
    }

    private static string Rates(double down, double up) => $"↓ {NetworkSpeedService.FormatSpeed(down)}  ↑ {NetworkSpeedService.FormatSpeed(up)}";

    public void UpdateData()
    {
        var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
        var history = NetworkSpeedService.Instance.GetHistory(_timeWindowSeconds);

        DownCurrentSpeedVal.Text = NetworkSpeedService.FormatSpeed(snapshot.DownloadBps);
        UpCurrentSpeedVal.Text = NetworkSpeedService.FormatSpeed(snapshot.UploadBps);
        DownTotalVal.Text = NetworkSpeedService.FormatBytes(snapshot.TotalBytesReceived);
        UpTotalVal.Text = NetworkSpeedService.FormatBytes(snapshot.TotalBytesSent);
        AdapterValueLbl.Text = string.IsNullOrWhiteSpace(snapshot.AdapterName) ? Strings.T("AdapterNone") : snapshot.AdapterName;

        var adapterName = snapshot.AdapterName ?? string.Empty;
        bool isWifi = adapterName.Contains("wi-fi", StringComparison.OrdinalIgnoreCase) ||
                     adapterName.Contains("wireless", StringComparison.OrdinalIgnoreCase) ||
                     adapterName.Contains("802.11", StringComparison.OrdinalIgnoreCase) ||
                     adapterName.Contains("wlan", StringComparison.OrdinalIgnoreCase);

        AdapterIconPath.Data = isWifi ? WifiGeometry : EthernetGeometry;

        double peakDown = 0;
        double peakUp = 0;
        double sumDown = 0, sumUp = 0;

        if (history.Count > 0)
        {
            foreach (var pt in history)
            {
                if (pt.DownloadBps > peakDown) peakDown = pt.DownloadBps;
                if (pt.UploadBps > peakUp) peakUp = pt.UploadBps;
                sumDown += pt.DownloadBps;
                sumUp += pt.UploadBps;
            }
            DownPeakVal.Text = NetworkSpeedService.FormatSpeed(peakDown);
            UpPeakVal.Text = NetworkSpeedService.FormatSpeed(peakUp);
            AvgVal.Text = Rates(sumDown / history.Count, sumUp / history.Count);
        }
        else
        {
            DownPeakVal.Text = NetworkSpeedService.FormatSpeed(snapshot.DownloadBps);
            UpPeakVal.Text = NetworkSpeedService.FormatSpeed(snapshot.UploadBps);
            AvgVal.Text = Rates(snapshot.DownloadBps, snapshot.UploadBps);
        }

        var top = ProcessBandwidthService.Instance.GetTopConsumers(12);
        var active = ProcessBandwidthService.Instance.ActiveCount;
        AppsActiveCountVal.Text = Strings.T(active == 1 ? "TrafficActiveAppsCountOne" : "TrafficActiveAppsCount", active);

        if (_activeContextMenu != null && _activeContextMenu.IsOpen && !string.IsNullOrEmpty(_activeMenuAppPath))
        {
            // The list stays as it is while its menu is open, a program gone quiet keeps its row at 0: the menu acts on that row.
            TotalThroughputText.Text = $"↓ {NetworkSpeedService.FormatSpeed(snapshot.DownloadBps)}  ↑ {NetworkSpeedService.FormatSpeed(snapshot.UploadBps)}";
            if (!_isChartPaused)
            {
                LiveTrafficGraph?.UpdateData(history, snapshot);
            }
            UpdateScaleText();
            return;
        }

        // Re-sorted every second, but never under the pointer (a row moving there would take the click meant for another
        // program, "Block" asked about the wrong one): there the rows keep their places and only the values move. Not mid-press.
        if (!ConsumersList.IsMouseCaptureWithin)
        {
            ShowRows(top);
            var rows = (IReadOnlyList<ProcessBandwidthUsage>)ConsumersList.ItemsSource;
            bool hasConsumers = rows.Count > 0;
            ConsumersList.Visibility = hasConsumers ? Visibility.Visible : Visibility.Collapsed;
            EmptyStateBorder.Visibility = hasConsumers ? Visibility.Collapsed : Visibility.Visible;
        }
        TotalThroughputText.Text = $"↓ {NetworkSpeedService.FormatSpeed(snapshot.DownloadBps)}  ↑ {NetworkSpeedService.FormatSpeed(snapshot.UploadBps)}";

        if (!_isChartPaused)
        {
            LiveTrafficGraph?.UpdateData(history, snapshot);
        }
        UpdateScaleText();
    }

    internal void ShowRows(IReadOnlyList<ProcessBandwidthUsage> top)
    {
        // Every row is built anew each second: whoever steps through them with the keyboard keeps the button of that program.
        var focused = ConsumersList.IsKeyboardFocusWithin ? (Keyboard.FocusedElement as Button)?.Tag as string : null;
        var held = ConsumersList.IsMouseOver || (focused != null && InputManager.Current.MostRecentInputDevice is KeyboardDevice);
        ConsumersList.ItemsSource = held && ConsumersList.ItemsSource is IReadOnlyList<ProcessBandwidthUsage> shown ? KeepOrder(shown, top) : top;
        if (focused == null) return;
        ConsumersList.UpdateLayout();
        RowButton(ConsumersList, focused)?.Focus();
    }

    private static Button? RowButton(DependencyObject parent, string appPath)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button { Tag: string tag } button && tag.Equals(appPath, StringComparison.OrdinalIgnoreCase)) return button;
            if (RowButton(child, appPath) is { } found) return found;
        }
        return null;
    }

    /// <summary>The fresh values in the order shown: a program that went quiet stays in its row at 0, a new one is added below.</summary>
    internal static IReadOnlyList<ProcessBandwidthUsage> KeepOrder(IReadOnlyList<ProcessBandwidthUsage> shown, IReadOnlyList<ProcessBandwidthUsage> fresh)
    {
        var byPath = fresh.ToDictionary(f => f.AppPath, StringComparer.OrdinalIgnoreCase);
        var kept = shown.Select(s => byPath.Remove(s.AppPath, out var now) ? now : s with { DownloadBps = 0, UploadBps = 0, UsagePercent = 0 }).ToList();
        kept.AddRange(fresh.Where(f => byPath.ContainsKey(f.AppPath)));
        return kept;
    }

    private void UpdateScaleText()
    {
        double scale = LiveTrafficGraph?.CurrentMaxScale ?? 0;
        string formatted = NetworkSpeedService.FormatSpeed(scale);
        ChartPeakRateText.Text = $"▲ {Strings.T("ChartScaleLabel", formatted)}";
    }

    public void TogglePause()
    {
        PauseChartBtn_Click(PauseChartBtn, new RoutedEventArgs());
    }

    private void PauseChartBtn_Click(object sender, RoutedEventArgs e)
    {
        _isChartPaused = !_isChartPaused;
        if (LiveTrafficGraph != null)
        {
            LiveTrafficGraph.IsPaused = _isChartPaused;
        }

        PauseBtnIcon.Data = _isChartPaused ? PlayGeometry : PauseGeometry;
        PauseBtnIcon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, _isChartPaused ? "AccentBrush" : "SubTextBrush");
        PauseChartBtn.ToolTip = _isChartPaused ? Strings.T("ChartResumeTooltip") : Strings.T("ChartPauseTooltip");
    }

    private void TimeWindow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton btn && int.TryParse(btn.Tag?.ToString(), out int seconds))
        {
            _timeWindowSeconds = seconds;
            UpdateWindowLabels();
            var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
            var history = NetworkSpeedService.Instance.GetHistory(_timeWindowSeconds);
            LiveTrafficGraph?.SwitchTimeframe(seconds, history, snapshot);
            UpdateScaleText();
        }
    }

    private void QuickBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string appPath, DataContext: ProcessBandwidthUsage item } && !string.IsNullOrWhiteSpace(appPath))
            ConfirmAndBlock(appPath, item.DisplayName);
    }

    private void ConfirmAndBlock(string appPath, string displayName)
    {
        if (ConfirmBlock(Window.GetWindow(this), appPath, displayName)) SetVerdict(appPath, allow: false);
    }

    /// <summary>Asks before blocking an app; shared with the top-bandwidth flyout.</summary>
    internal static bool ConfirmBlock(Window? owner, string appPath, string? displayName)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? Path.GetFileNameWithoutExtension(appPath) : displayName;
        var dlg = new ConfirmDialog(Strings.T("TrafficBlockConfirmTitle"), Strings.T("TrafficBlockConfirm", name),
            Strings.T("Block"), Strings.T("Cancel"), ConfirmIconType.Warning) { Owner = owner };
        return dlg.ShowDialog() == true;
    }

    private void SetVerdict(string appPath, bool allow)
    {
        (System.Windows.Application.Current.MainWindow as MainWindow)?.SetVerdictFor(appPath, allow);
        UpdateData();
    }

    /// <summary>True when a rule blocks the app in both directions, the state the block button sets.</summary>
    internal static bool IsBlocked(string? appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath) || PromptManager.Instance.Firewall is not { } fw) return false;
        return fw.Store.TryGet(appPath, out var rule)
            && rule.EffectiveInboundVerdict == Verdict.Block
            && rule.EffectiveOutboundVerdict == Verdict.Block;
    }

    private void ContextVerdict_Click(object sender, RoutedEventArgs e)
    {
        if (GetItemFromMenuSender(sender) is not { } item || string.IsNullOrWhiteSpace(item.AppPath)) return;
        if (IsBlocked(item.AppPath))
        {
            // Like every other one-click allow: the row shows only the name the program picked itself.
            if (Window.GetWindow(this) is MainWindow mw && mw.ConfirmAllowProgram(item.DisplayName, item.AppPath))
                SetVerdict(item.AppPath, allow: true);
        }
        else ConfirmAndBlock(item.AppPath, item.DisplayName);
    }

    private void ContextEditRule_Click(object sender, RoutedEventArgs e)
    {
        if (GetItemFromMenuSender(sender) is { } item && !string.IsNullOrWhiteSpace(item.AppPath))
            (System.Windows.Application.Current.MainWindow as MainWindow)?.OpenRuleFor(item.AppPath);
    }

    private void ContextConnections_Click(object sender, RoutedEventArgs e)
    {
        if (GetItemFromMenuSender(sender) is { } item && !string.IsNullOrWhiteSpace(item.AppPath))
            (System.Windows.Application.Current.MainWindow as MainWindow)?.ShowConnectionsFor(item.AppPath);
    }

    private static ProcessBandwidthUsage? GetItemFromMenuSender(object sender)
    {
        if (sender is MenuItem menuItem)
        {
            if (menuItem.DataContext is ProcessBandwidthUsage item) return item;
            if (menuItem.Parent is ContextMenu cm && cm.PlacementTarget is FrameworkElement fe && fe.DataContext is ProcessBandwidthUsage targetItem)
                return targetItem;
        }
        return null;
    }

    private void ContextSearch_Click(object sender, RoutedEventArgs e)
    {
        var item = GetItemFromMenuSender(sender);
        if (item != null && !string.IsNullOrWhiteSpace(item.DisplayName))
        {
            ShellOpen.Url($"https://www.google.com/search?q={Uri.EscapeDataString($"{item.DisplayName} process windows")}");
        }
    }

    private void ContextCopyPath_Click(object sender, RoutedEventArgs e)
    {
        (Window.GetWindow(this) as MainWindow)?.CopyWithFeedback(GetItemFromMenuSender(sender)?.AppPath);
    }

    private void ContextFolder_Click(object sender, RoutedEventArgs e) =>
        ShellFolderHelper.OpenFolderAndSelect(GetItemFromMenuSender(sender)?.AppPath);

    internal void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu cm)
        {
            _activeContextMenu = cm;
            if (cm.Items[0] is MenuItem { Tag: "verdict" } verdictItem && cm.PlacementTarget is FrameworkElement { DataContext: ProcessBandwidthUsage target })
            {
                var blocked = IsBlocked(target.AppPath);
                verdictItem.Header = Strings.T(blocked ? "Allow" : "TrafficMenuBlock");
                // svchost and Defender get no rule for it.
                verdictItem.Visibility = (blocked ? GimboWall.Service.Wfp.RealFirewall.CanAllow(target.AppPath) : GimboWall.Service.Wfp.RealFirewall.CanBlock(target.AppPath))
                    ? Visibility.Visible : Visibility.Collapsed;
                // "System" is no file.
                foreach (var fileItem in cm.Items.OfType<MenuItem>().Where(i => i.Tag is "file"))
                    fileItem.Visibility = target.AppPath == ProcessBandwidthService.SystemName ? Visibility.Collapsed : Visibility.Visible;
            }
            if (cm.PlacementTarget is Border border)
            {
                _activeRowBorder = border;
                if (border.DataContext is ProcessBandwidthUsage item)
                {
                    _activeMenuAppPath = item.AppPath;
                }

                border.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
                border.Background = (System.Windows.Media.Brush)FindResource("CardBrush");
            }
        }
    }

    private void ContextMenu_Closed(object sender, RoutedEventArgs e)
    {
        ClearActiveMenuHighlight();
        _activeContextMenu = null;
        _activeMenuAppPath = null;
        UpdateData();
    }

    private void ClearActiveMenuHighlight()
    {
        if (_activeRowBorder != null)
        {
            _activeRowBorder.ClearValue(Border.BorderBrushProperty);
            _activeRowBorder.ClearValue(Border.BackgroundProperty);
            _activeRowBorder = null;
        }
    }

    internal void UpdateAdapterModeBadge()
    {
        bool isPinned = !string.IsNullOrEmpty(CurrentSettings?.PreferredNetworkAdapterId);
        AdapterModeBadgeText.Text = Strings.T(isPinned ? "NetworkAdapterPinnedShort" : "NetworkAdapterAutoShort");
        AdapterModeBadgeText.SetResourceReference(TextBlock.ForegroundProperty, isPinned ? "AccentBrush" : "SubTextBrush");
        AdapterSwitchBtn.ToolTip = Strings.T("NetworkAdapterSwitchTooltip");
        AutomationProperties.SetName(
            AdapterSwitchBtn,
            $"{Strings.T("TrafficActiveAdapter").Replace(":", "")}: {AdapterModeBadgeText.Text}");
    }

    private void AdapterSwitchBtn_Click(object sender, RoutedEventArgs e)
    {
        MenuToggleHelper.Toggle(AdapterSwitchBtn);
    }

    private void AdapterSwitchMenu_Opened(object sender, RoutedEventArgs e)
    {
        PopulateAdapterSwitchMenu();
    }

    private void PopulateAdapterSwitchMenu()
    {
        NetworkAdapterMenuHelper.Populate(
            this,
            AdapterSwitchMenu.Items,
            CurrentSettings,
            onSelected: () =>
            {
                UpdateAdapterModeBadge();
                if (_overrideSettings == null)
                {
                    LiveTrafficGraph?.Reset(NetworkSpeedService.Instance.CurrentSnapshot);
                }
                UpdateData();
            },
            persistChanges: _overrideSettings == null);
    }
}

/// <summary>Shows an element only for blocked apps (or, with <see cref="Invert"/>, only for the others).</summary>
public sealed class AppBlockedVisibilityConverter : System.Windows.Data.IValueConverter
{
    public bool Invert { get; set; }

    // The inverted form shows the block button: not for svchost or Defender, which get no block rule.
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        TrafficMonitorView.IsBlocked(value as string) != Invert
        && (!Invert || GimboWall.Service.Wfp.RealFirewall.CanBlock(value as string)) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}
