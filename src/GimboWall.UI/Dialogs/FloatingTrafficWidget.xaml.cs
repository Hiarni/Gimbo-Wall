using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI.Controls;
using GimboWall.UI.Services;
using MediaColor = System.Windows.Media.Color;
using WPoint = System.Windows.Point;

namespace GimboWall.UI.Dialogs;

/// <summary>Always-on-top window mirroring the Traffic Monitor's live telemetry while the main window sits in the tray.
/// A passive view: it pulls the shared <see cref="NetworkSpeedService"/> history once a second, so sampling stays single-source.</summary>
public partial class FloatingTrafficWidget : Window
{
    private const int WM_DISPLAYCHANGE = 0x007E;

    /// <summary>Gap kept from the work area edge when the widget is placed for the first time.</summary>
    private const double DefaultEdgeMargin = 24;

    private const int HistorySlots = 60;

    private static readonly MediaColor OnlineColor = MediaColor.FromRgb(0x4A, 0xDE, 0x80);
    private static readonly MediaColor WarningColor = MediaColor.FromRgb(0xFB, 0x92, 0x3C);
    private static readonly MediaColor OfflineColor = MediaColor.FromRgb(0xEF, 0x44, 0x44);

    private static readonly SolidColorBrush OnlineDotBrush = FreezeDotBrush(OnlineColor);
    private static readonly SolidColorBrush WarningDotBrush = FreezeDotBrush(WarningColor);
    private static readonly SolidColorBrush OfflineDotBrush = FreezeDotBrush(OfflineColor);

    private bool _live;
    private IntPtr _windowHandle;
    private bool _positionApplied;
    private bool _firewallActive = true;
    private string _shieldTone = "Allow";
    private FirewallMode _firewallMode = FirewallMode.Ask;
    private bool _online = true;
    private bool _compactMode;
    private long _lastCompactToggleTime;
    private double _currentDown;
    private double _currentUp;
    private double _peakDown;
    private double _peakUp;
    private NetworkSpeedSnapshot _snapshot = new(0, 0, 0, 0, string.Empty, false);
    private int _historySampleCount;

    public event Action? CloseRequested;

    /// <summary>Raised when the user toggles always-on-top, from the pin or the context menu.</summary>
    public event Action<bool>? AlwaysOnTopChanged;

    /// <summary>Raised when the widget is moved, with its new screen position.</summary>
    public event Action? PositionChanged;

    public event Action? OpenTrafficMonitorRequested;

    public event Action? ShowMainWindowRequested;

    /// <summary>True once the widget has been placed at a valid on-screen position.</summary>
    public bool PositionApplied => _positionApplied;

    public FloatingTrafficWidget()
    {
        InitializeComponent();
        GimboWallWindowChrome.Apply(this, 12);
        Icon = AppIconHelper.CreateShieldImageSource(64);
        _compactMode = App.Settings.TrafficWidgetCompactMode;
        ApplyAlwaysOnTop(App.Settings.TrafficWidgetAlwaysOnTop);
        ApplySectionVisibility();
        RefreshLanguage();
        MoreButton.ContextMenu = WidgetMenu;
        // The adapter submenu fills in WidgetMenu_Opened, which runs for the button and for a right-click.
        MenuToggleHelper.Attach(MoreButton, WidgetMenu);

        ConnectivityService.Instance.ConnectivityChanged += OnConnectivityChanged;
        // The event only reports changes: opened while offline, it would show "connected".
        _online = ConnectivityService.Instance.IsOnline;
        RenderStabilityManager.Instance.RenderPausedChanged += OnRenderPausedChanged;
        NetworkSpeedService.Instance.PreferredAdapterChanged += OnPreferredAdapterChanged;

        Loaded += (_, _) => ApplyInitialPosition();
        IsVisibleChanged += Widget_IsVisibleChanged;
        Closing += Widget_Closing;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseRequested?.Invoke();
            }
        };
    }

    public void RefreshLanguage()
    {
        HeaderText.Text = "Gimbo Wall";
        DownLabel.Text = Strings.T("LegendDownload");
        UpLabel.Text = Strings.T("LegendUpload");
        GraphTitleText.Text = Strings.T("WidgetGraphTitle");
        GraphLegendDownText.Text = Strings.T("LegendDownload");
        GraphLegendUpText.Text = Strings.T("LegendUpload");
        MoreButton.ToolTip = Strings.T("WidgetMore");
        AutomationProperties.SetName(MoreButton, Strings.T("WidgetMore"));
        CloseButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("WidgetClose"), KeyboardShortcuts.Close);
        AutomationProperties.SetName(CloseButton, Strings.T("WidgetClose"));
        AutomationProperties.SetName(PinButton, Strings.T("WidgetAlwaysOnTop"));
        UpdatePinToolTip();

        WidgetPinItem.Header = Strings.T("WidgetAlwaysOnTop");
        WidgetCompactItem.Header = Strings.T("WidgetCompactMode");
        WidgetShowItem.Header = Strings.T("WidgetShowMainWindow");
        WidgetTrafficItem.Header = Strings.T("NavTraffic");
        WidgetCloseItem.Header = Strings.T("WidgetClose");
        WidgetGraphItem.Header = Strings.T("WidgetShowGraph");
        WidgetSessionItem.Header = Strings.T("WidgetShowSession");
        WidgetAdapterMenu.Header = Strings.T("NetworkAdapterMenu");
        WidgetTrafficGraph.RefreshLanguage();
        MoreButton.ContextMenu = WidgetMenu;
    }

    public void ApplyAlwaysOnTop(bool onTop)
    {
        Topmost = onTop;
        PinButton.IsChecked = onTop;
        WidgetPinItem.IsChecked = onTop;
        PinIcon.SetResourceReference(Shape.StrokeProperty, onTop ? "AccentBrush" : "SubTextBrush");
        UpdatePinToolTip();
    }

    /// <summary>Pushes the firewall state so the widget can mute readings during a killswitch lockdown and show whether traffic is filtered.</summary>
    public void SetFirewallState(bool active, FirewallMode mode)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetFirewallState(active, mode));
            return;
        }

        _firewallActive = active;
        _firewallMode = mode;
        RefreshData();
    }

    /// <summary>The main window's shield tone (Allow, Warn, Block), so starting or simulated is not shown as green.</summary>
    public void SetShieldTone(string tone)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetShieldTone(tone));
            return;
        }

        _shieldTone = tone;
        RefreshData();
    }

    private void ApplySectionVisibility()
    {
        HeaderDivider.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;
        DownRow.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;
        RowDivider.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;
        UpRow.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;

        // In compact mode, the live graph is the focal element and is always visible
        GraphSection.Visibility = (_compactMode || App.Settings.TrafficWidgetShowGraph) ? Visibility.Visible : Visibility.Collapsed;
        GraphSection.Margin = _compactMode ? new Thickness(0, 4, 0, 0) : new Thickness(0, 10, 0, 0);

        SessionDivider.Visibility = (!_compactMode && App.Settings.TrafficWidgetShowSession) ? Visibility.Visible : Visibility.Collapsed;
        SessionSection.Visibility = (!_compactMode && App.Settings.TrafficWidgetShowSession) ? Visibility.Visible : Visibility.Collapsed;

        WidgetCompactItem.IsChecked = _compactMode;
        WidgetGraphItem.IsChecked = App.Settings.TrafficWidgetShowGraph;
        WidgetSessionItem.IsChecked = App.Settings.TrafficWidgetShowSession;

        WidgetGraphItem.IsEnabled = !_compactMode;
        WidgetSessionItem.IsEnabled = !_compactMode;
    }

    public void ToggleCompactMode()
    {
        long now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(_lastCompactToggleTime, now).TotalMilliseconds < 250) return;
        _lastCompactToggleTime = now;

        SetCompactMode(!_compactMode);
        // Again, as saving can take longer than the pause: the second event of the same double click would switch back.
        _lastCompactToggleTime = Stopwatch.GetTimestamp();
    }

    public void SetCompactMode(bool compact)
    {
        _compactMode = compact;
        App.Settings.TrafficWidgetCompactMode = compact;
        App.Settings.Save();
        ApplySectionVisibility();
        // RefreshData keeps the muted history empty, so a toggle cannot reveal real traffic;
        // a hidden widget refreshes once it is shown again.
        if (IsVisible) RefreshData();
    }

    private void UpdatePinToolTip() => PinButton.ToolTip = Strings.T("WidgetAlwaysOnTop");

    #region Data refresh

    private void RefreshData()
    {
        if (RenderStabilityManager.Instance.IsRenderPaused) return;

        var service = NetworkSpeedService.Instance;
        // The shared sampler runs for the whole session; Start() is a no-op while it already runs.
        service.Start();
        _snapshot = service.CurrentSnapshot;

        // Muted readings show zero, so history and peaks must not reveal the real counters either.
        IReadOnlyList<TrafficHistoryPoint> history = IsMuted ? [] : service.GetHistory(HistorySlots);
        _historySampleCount = Math.Min(history.Count, HistorySlots);
        _peakDown = 0;
        _peakUp = 0;
        foreach (var pt in history)
        {
            if (pt.DownloadBps > _peakDown) _peakDown = pt.DownloadBps;
            if (pt.UploadBps > _peakUp) _peakUp = pt.UploadBps;
        }

        UpdateValues();

        var effectiveSnapshot = IsMuted
            ? new NetworkSpeedSnapshot(0, 0, _snapshot.TotalBytesReceived, _snapshot.TotalBytesSent, _snapshot.AdapterName, _snapshot.IsConnected)
            : _snapshot;

        if (!_compactMode)
        {
            DownGraph.UpdateData(history, effectiveSnapshot);
            UpGraph.UpdateData(history, effectiveSnapshot);
        }

        if (GraphSection.Visibility == Visibility.Visible)
        {
            WidgetTrafficGraph.UpdateData(history, effectiveSnapshot);
        }
    }

    /// <summary>True while readings must display zero: offline adapter, no connectivity or killswitch lockdown.</summary>
    private bool IsMuted =>
        !_snapshot.IsConnected ||
        !_online ||
        (_firewallActive && _firewallMode == FirewallMode.Killswitch);

    private void UpdateValues()
    {
        _currentDown = IsMuted ? 0 : _snapshot.DownloadBps;
        _currentUp = IsMuted ? 0 : _snapshot.UploadBps;

        DownValueText.Text = NetworkSpeedService.FormatSpeed(_currentDown);
        UpValueText.Text = NetworkSpeedService.FormatSpeed(_currentUp);
        SessionDownVal.Text = NetworkSpeedService.FormatBytes(_snapshot.TotalBytesReceived);
        SessionUpVal.Text = NetworkSpeedService.FormatBytes(_snapshot.TotalBytesSent);
        AdapterVal.Text = string.IsNullOrWhiteSpace(_snapshot.AdapterName) ? "-" : _snapshot.AdapterName;
        AdapterVal.ToolTip = AdapterVal.Text;
        // Red while readings are muted, otherwise the main window's shield: amber while protection is off,
        // starting or simulated, green only while it really filters.
        StatusDot.Fill = IsMuted || _shieldTone == "Block" ? OfflineDotBrush
            : !_firewallActive || _shieldTone == "Warn" ? WarningDotBrush : OnlineDotBrush;
    }

    private static SolidColorBrush FreezeDotBrush(MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    #endregion

    #region Tooltips

    private void DownRow_ToolTipOpening(object? sender, ToolTipEventArgs e) =>
        DownRow.ToolTip = BuildMetricTip(Strings.T("LegendDownload"), _currentDown, _peakDown, Strings.T("TrafficSessionIn"), _snapshot.TotalBytesReceived);

    private void UpRow_ToolTipOpening(object? sender, ToolTipEventArgs e) =>
        UpRow.ToolTip = BuildMetricTip(Strings.T("LegendUpload"), _currentUp, _peakUp, Strings.T("TrafficSessionOut"), _snapshot.TotalBytesSent);

    private void GraphSection_ToolTipOpening(object? sender, ToolTipEventArgs e)
    {
        double peak = Math.Max(_peakDown, _peakUp);
        ((FrameworkElement)sender!).ToolTip = string.Join("\n",
            Strings.T("WidgetGraphTitle"),
            $"{Strings.T("WidgetTipPeak")}: {NetworkSpeedService.FormatSpeed(peak)}",
            $"{Strings.T("TrafficHistorySubtitle")} · {_historySampleCount}/60",
            Strings.T("WidgetCompactHint"));
    }

    private static string BuildMetricTip(string title, double current, double peak, string sessionLabel, long sessionBytes) =>
        string.Join("\n",
            title,
            $"{Strings.T("WidgetTipCurrent")}: {NetworkSpeedService.FormatSpeed(current)}",
            $"{Strings.T("WidgetTipPeak")}: {NetworkSpeedService.FormatSpeed(peak)}",
            $"{sessionLabel} {NetworkSpeedService.FormatBytes(sessionBytes)}",
            Strings.T("WidgetHistoryHint"),
            Strings.T("WidgetCompactHint"));

    #endregion

    #region Placement

    /// <summary>First placement, once the size is known: with <c>SizeToContent</c> the height is NaN before the first layout pass.</summary>
    private void ApplyInitialPosition()
    {
        if (_positionApplied) return;
        _positionApplied = true;

        if (App.Settings.TrafficWidgetBoundsSaved)
        {
            // Windows opens the window on the primary monitor: moved there first (in pixels, which need no scaling of the
            // wrong monitor), the clamp takes the saved monitor's work area, or the nearest one's when it was removed.
            var hwnd = new WindowInteropHelper(this).Handle;
            if (App.Settings.TrafficWidgetInPixels && hwnd != IntPtr.Zero)
            {
                PopupWindowHelper.MoveWindowPhysical(hwnd, (int)App.Settings.TrafficWidgetLeft, (int)App.Settings.TrafficWidgetTop);
                UpdateLayout();
            }
            else
            {
                // Saved by an older version, in DIPs of its monitor.
                Left = App.Settings.TrafficWidgetLeft;
                Top = App.Settings.TrafficWidgetTop;
            }
            MoveOnScreen(Left, Top);
            return;
        }

        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        MoveOnScreen(area.Right - Extent(ActualWidth, Width) - DefaultEdgeMargin, area.Bottom - Extent(ActualHeight, Height) - DefaultEdgeMargin);
    }

    /// <summary>The rendered size, else the requested one; <c>SizeToContent</c> leaves the requested height NaN.</summary>
    internal static double Extent(double actual, double requested) =>
        actual > 0 ? actual : double.IsNaN(requested) ? 0 : requested;

    /// <summary>Moves the widget, clamped into the work area of the nearest monitor, so a position saved on a removed monitor lands on screen.</summary>
    private void MoveOnScreen(double left, double top)
    {
        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - Extent(ActualWidth, Width)));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - Extent(ActualHeight, Height)));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            _windowHandle = source.Handle;
            source.AddHook(WindowMessageHook);
            RenderStabilityManager.Instance.RegisterWindow(_windowHandle);
        }
    }

    /// <summary>Refreshes on each sample, like the Traffic page: an own 1 s timer drifted against the sampler, read one sample
    /// twice every few minutes and made the curve stand still, then jump two slots.</summary>
    private void StartLive()
    {
        if (_live) return;
        _live = true;
        NetworkSpeedService.Instance.SpeedUpdated += OnSpeedUpdated;
    }

    private void StopLive()
    {
        if (!_live) return;
        _live = false;
        NetworkSpeedService.Instance.SpeedUpdated -= OnSpeedUpdated;
    }

    private void OnSpeedUpdated(NetworkSpeedSnapshot _) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (_live) RefreshData(); });

    private void Widget_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            // Coming back from a hidden period, the display layout may have changed meanwhile.
            if (_positionApplied) MoveOnScreen(Left, Top);
            if (!RenderStabilityManager.Instance.IsRenderPaused)
            {
                RefreshData();
                StartLive();
            }
        }
        else
        {
            StopLive();
        }
    }

    private void OnRenderPausedChanged(bool paused)
    {
        if (paused)
        {
            StopLive();
            return;
        }

        if (IsVisible)
        {
            if (_positionApplied) MoveOnScreen(Left, Top);
            RefreshData();
            StartLive();
        }
    }

    private void OnConnectivityChanged(bool online)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnConnectivityChanged(online));
            return;
        }

        _online = online;
        if (!RenderStabilityManager.Instance.IsRenderPaused) RefreshData();
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        RenderStabilityManager.Instance.HandleWindowMessage(msg, wParam);

        if (msg == WM_DISPLAYCHANGE)
        {
            // A monitor was added, removed or rearranged while the widget is on screen.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_positionApplied) MoveOnScreen(Left, Top);
            }));
        }

        return IntPtr.Zero;
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // With SizeToContent, taller content (longer translation, other DPI) could push the widget past the bottom edge: re-clamp.
        if (_positionApplied && e.HeightChanged) MoveOnScreen(Left, Top);
    }

    private void Widget_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        StopLive();
        ConnectivityService.Instance.ConnectivityChanged -= OnConnectivityChanged;
        RenderStabilityManager.Instance.RenderPausedChanged -= OnRenderPausedChanged;
        NetworkSpeedService.Instance.PreferredAdapterChanged -= OnPreferredAdapterChanged;
        RenderStabilityManager.Instance.UnregisterWindow(_windowHandle);
        _windowHandle = IntPtr.Zero;
        if (!_positionApplied) return;

        // The widget only closes at application shutdown; persist its last position.
        StorePosition();
        App.Settings.Save();
    }

    /// <summary>Puts the position into the settings (not saved): in screen pixels when the handle is there, with the flag that
    /// says so. Left and top in DIPs under a stale pixel flag put the widget elsewhere on a scaled screen at the next start.</summary>
    internal void StorePosition()
    {
        var inPixels = PopupWindowHelper.TryGetWindowOrigin(new WindowInteropHelper(this).Handle, out var leftPx, out var topPx);
        App.Settings.TrafficWidgetLeft = inPixels ? leftPx : Left;
        App.Settings.TrafficWidgetTop = inPixels ? topPx : Top;
        App.Settings.TrafficWidgetInPixels = inPixels;
        App.Settings.TrafficWidgetBoundsSaved = true;
    }

    // Not before the first placement: Windows' default spot would overwrite the saved position before it is read.
    private void Window_LocationChanged(object sender, EventArgs e)
    {
        if (_positionApplied) PositionChanged?.Invoke();
    }

    #endregion

    #region Interaction

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;

        // Pressing a button (pin, close, more) must toggle it instead of starting a window drag,
        // otherwise the drag loop swallows the click.
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;

        if (e.ClickCount == 2)
        {
            ToggleCompactMode();
            e.Handled = true;
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove throws when the button was released between the event and the call.
        }
    }

    private void Window_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && !IsInsideButton(e.OriginalSource as DependencyObject))
        {
            ToggleCompactMode();
        }
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase) return true;
            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void WidgetMenu_Opened(object sender, RoutedEventArgs e)
    {
        PopulateAdapterMenu();
    }

    private void PopulateAdapterMenu()
    {
        NetworkAdapterMenuHelper.Populate(
            this,
            WidgetAdapterMenu.Items,
            App.Settings,
            onSelected: ResetGraphsAndRefresh);
    }

    private void OnPreferredAdapterChanged(string _)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnPreferredAdapterChanged(_));
            return;
        }

        ResetGraphsAndRefresh();
    }

    private void ResetGraphsAndRefresh()
    {
        var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
        var effectiveSnapshot = IsMuted
            ? new NetworkSpeedSnapshot(0, 0, snapshot.TotalBytesReceived, snapshot.TotalBytesSent, snapshot.AdapterName, snapshot.IsConnected)
            : snapshot;
        DownGraph.Reset(effectiveSnapshot);
        UpGraph.Reset(effectiveSnapshot);
        WidgetTrafficGraph.Reset(effectiveSnapshot);
        RefreshData();
    }

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        MenuToggleHelper.Toggle(MoreButton);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        var onTop = PinButton.IsChecked == true;
        ApplyAlwaysOnTop(onTop);
        AlwaysOnTopChanged?.Invoke(onTop);
    }

    private void WidgetPinItem_Click(object sender, RoutedEventArgs e)
    {
        var onTop = WidgetPinItem.IsChecked;
        ApplyAlwaysOnTop(onTop);
        AlwaysOnTopChanged?.Invoke(onTop);
    }

    private void WidgetCompactItem_Click(object sender, RoutedEventArgs e)
    {
        SetCompactMode(WidgetCompactItem.IsChecked == true);
    }

    private void WidgetShowItem_Click(object sender, RoutedEventArgs e) => ShowMainWindowRequested?.Invoke();

    private void WidgetTrafficItem_Click(object sender, RoutedEventArgs e) => OpenTrafficMonitorRequested?.Invoke();

    private void WidgetGraphItem_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.TrafficWidgetShowGraph = WidgetGraphItem.IsChecked == true;
        App.Settings.Save();
        ApplySectionVisibility();
        RefreshData();
    }

    private void WidgetSessionItem_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.TrafficWidgetShowSession = WidgetSessionItem.IsChecked == true;
        App.Settings.Save();
        ApplySectionVisibility();
    }

    #endregion
}
