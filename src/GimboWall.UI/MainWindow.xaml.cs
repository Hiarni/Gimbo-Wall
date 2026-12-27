using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GimboWall.Common;
using GimboWall.Common.Backups;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.UI.Controls;
using GimboWall.UI.Converters;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;
using GimboWall.UI.Views;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using RadioButton = System.Windows.Controls.RadioButton;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace GimboWall.UI;

public enum MainTab
{
    Firewall,
    TrafficMonitor,
    ConnectionsLog,
    Statistics,
    Settings,
    About,
    Notifications
}

public partial class MainWindow : Window
{
    public MainTab CurrentTab { get; private set; } = MainTab.Firewall;

    // Mirror UI-thread visibility/tab state into volatile fields so background telemetry callbacks
    // never touch WPF DependencyProperties (IsVisible / WindowState) off the UI thread.
    private volatile bool _isWindowForeground;
    private volatile int _currentTabOrdinal = (int)MainTab.Firewall;

    private void RefreshUiVisibilityFlags()
    {
        _isWindowForeground = IsVisible && WindowState != WindowState.Minimized;
    }

    public void SelectTab(MainTab tab)
    {
        CurrentTab = tab;
        _currentTabOrdinal = (int)tab;

        TabFirewallBtn.IsChecked = tab == MainTab.Firewall;
        TabTrafficBtn.IsChecked = tab == MainTab.TrafficMonitor;
        TabConnectionsBtn.IsChecked = tab == MainTab.ConnectionsLog;
        TabStatsBtn.IsChecked = tab == MainTab.Statistics;

        FirewallTabContent.Visibility = tab == MainTab.Firewall ? Visibility.Visible : Visibility.Collapsed;
        TrafficMonitorTabContent.Visibility = tab == MainTab.TrafficMonitor ? Visibility.Visible : Visibility.Collapsed;
        ConnectionsLogTabContent.Visibility = tab == MainTab.ConnectionsLog ? Visibility.Visible : Visibility.Collapsed;
        StatisticsTabContent.Visibility = tab == MainTab.Statistics ? Visibility.Visible : Visibility.Collapsed;
        SettingsTabContent.Visibility = tab == MainTab.Settings ? Visibility.Visible : Visibility.Collapsed;
        AboutTabContent.Visibility = tab == MainTab.About ? Visibility.Visible : Visibility.Collapsed;
        NotificationsTabContent.Visibility = tab == MainTab.Notifications ? Visibility.Visible : Visibility.Collapsed;

        var accentBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var subTextBrush = (System.Windows.Media.Brush)FindResource("SubTextBrush");

        TabFirewallIcon.Stroke = tab == MainTab.Firewall ? accentBrush : subTextBrush;
        TabTrafficIcon.Stroke = tab == MainTab.TrafficMonitor ? accentBrush : subTextBrush;
        TabConnectionsIcon.Stroke = tab == MainTab.ConnectionsLog ? accentBrush : subTextBrush;
        TabStatsIcon.Stroke = tab == MainTab.Statistics ? accentBrush : subTextBrush;

        if (SettingsBtn != null)
            SettingsBtn.Tag = tab == MainTab.Settings ? "Active" : null;

        if (NotifBtn != null)
            NotifBtn.Tag = tab == MainTab.Notifications ? "Active" : null;

        if (tab != MainTab.Settings && tab != MainTab.About && tab != MainTab.Notifications)
            _previousTab = tab;

        if (tab == MainTab.Firewall)
        {
            UpdateFirewallTelemetry();
            OnActivityUpdated();
            UpdateTodayStrip();
        }

        if (tab == MainTab.TrafficMonitor)
            TrafficMonitorTabContent.Activate();
        else
            TrafficMonitorTabContent.Deactivate();

        if (tab == MainTab.ConnectionsLog)
            ConnectionsLogTabContent.Activate();
        else
            ConnectionsLogTabContent.Deactivate();

        if (tab == MainTab.Statistics)
            StatisticsTabContent.Activate();
        else
            StatisticsTabContent.Deactivate();

        if (tab == MainTab.Settings)
            SettingsTabContent.Activate();
        else
            SettingsTabContent.Deactivate();

        if (tab == MainTab.About)
            AboutTabContent.Activate();
        else
            AboutTabContent.Deactivate();

        if (tab == MainTab.Notifications)
        {
            NotificationsTabContent.Activate();
            UpdateNotifBadge();
        }
        else
        {
            NotificationsTabContent.Deactivate();
        }
    }

    public void Tab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.Tag is string tag)
        {
            switch (tag)
            {
                case "Firewall":
                    SelectTab(MainTab.Firewall);
                    break;
                case "Traffic":
                    SelectTab(MainTab.TrafficMonitor);
                    break;
                case "Connections":
                    SelectTab(MainTab.ConnectionsLog);
                    break;
                case "Stats":
                    SelectTab(MainTab.Statistics);
                    break;
                case "Settings":
                    SelectTab(MainTab.Settings);
                    break;
            }
        }
    }
    private readonly FirewallService _svc = new();
    private readonly NotificationStore _notifications = new();
    private List<AppRule> _all = new();
    private bool _loading;
    private volatile bool _isEnabling;
    /// <summary>An ownership-retry enable is running; it does not show as enabling in the window.</summary>
    private volatile bool _retryEnabling;
    /// <summary>Read before IsMasterOn: both flags drop only after the engine is on, so the pair cannot miss a finishing enable.</summary>
    private bool EnableRunning => _isEnabling || _retryEnabling;
    private bool _updatingStatus;
    private bool _layoutRestored;
    private readonly Dictionary<string, string> _lastRemoteByApp = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _recentCountriesByApp = new(StringComparer.OrdinalIgnoreCase);
    private TrayService? _tray;
    private Dialogs.FloatingTrafficWidget? _trafficWidget;
    private readonly GlobalHotkeyService _hotkeys = new();
    private IntPtr _windowHandle;

    private static readonly Geometry PauseGeometry = Geometry.Parse("M 6 4 H 8 V 16 H 6 Z M 12 4 H 14 V 16 H 12 Z");
    private static readonly Geometry PlayGeometry = Geometry.Parse("M 7 4 L 17 10 L 7 16 Z");

    private int _firewallTimeWindowSeconds = 60;
    private bool _isFirewallChartPaused;
    private bool _rulesColumnSyncQueued;
    private DispatcherTimer? _alertsPauseExpiryTimer;
    private readonly BackupCoordinator _backupCoordinator;
    private volatile bool _closed;

    static MainWindow()
    {
        PauseGeometry.Freeze();
        PlayGeometry.Freeze();
    }

    public MainWindow()
    {
        InitializeComponent();
        AboutTabContent.CheckForUpdates = CheckForUpdateFromAboutAsync;
        SettingsTabContent.CheckForUpdates = CheckForUpdateFromAboutAsync;
        SettingsTabContent.OpenPendingUpdate = TryOpenPendingUpdate;
        AboutTabContent.BackRequested += (_, _) => SelectTab(_previousTab);
        NotificationsTabContent.BackRequested += (_, _) => SelectTab(_previousTab);
        SettingsTabContent.HotkeyChangeRequested += ApplyHotkeyChange;

        // Register here instead of OnSourceInitialized: when the app starts minimized the
        // window is never shown, so the shortcuts have to create the handle on their own.
        // A combination another app already owns stays unregistered; Settings reports it.
        _hotkeys.HotkeyPressed += OnGlobalHotkeyPressed;
        _hotkeys.RegisterBoth(this, App.Settings.GlobalHotkey, App.Settings.WidgetHotkey);
        NotificationsTabContent.Initialize(
            _notifications,
            async (path, inbound) =>
            {
                await Task.Run(() => _svc.DecideLater(path, inbound, allow: true));
                RefreshRules(SearchBox.Text);
            },
            async (path, inbound) =>
            {
                await Task.Run(() => _svc.DecideLater(path, inbound, allow: false));
                RefreshRules(SearchBox.Text);
            },
            () =>
            {
                if (MasterToggle.IsChecked != true)
                    MasterToggle.IsChecked = true;
                else
                    _notifications.PurgeObsoleteProtectionOffNotifications();
            },
            OpenUpdateFromNotification,
            onBeforeActivate: CleanPendingDecisionNotifications,
            isProtectionOn: () => _svc.IsMasterOn,
            isOnline: () => ConnectivityService.Instance.IsOnline);
        GimboWallWindowChrome.Apply(this, 12);
        Icon = AppIconHelper.CreateShieldImageSource(64);
        _loading = true;
        PromptManager.Instance.Initialize(_svc, this);
        App.RestorePolicyOnCrash = ReleaseEngine;
        _svc.OnAskConnection += OnAskConnection;
        _svc.OnUnknownBlocked += OnUnknownBlocked;
        _svc.OnBlockedActivity += OnBlockedActivity;
        _svc.OnAllowedActivity += OnAllowedActivity;
        _svc.OnSelfCheckNotice += n => _notifications.Add(n.Kind, n.AppPath, n.AppName, n.Detail);
        _svc.OnProtectionStateChanged += RefreshProtectionState;
        _svc.OnRulesReloaded += () => Dispatcher.BeginInvoke(() => { if (!_closed) RefreshRules(SearchBox.Text); });
        _notifications.Changed += () => Dispatcher.BeginInvoke(UpdateNotifBadge);
        AllowedExpander.IsExpanded = App.Settings.AllowedRulesExpanded;
        BlockedExpander.IsExpanded = App.Settings.BlockedRulesExpanded;
        UpdateExpanderRowHeights();
        RefreshRules();
        RefreshLanguage();
        if (App.Settings.LoadFailed)
            _ = Dispatcher.InvokeAsync(() => ConfirmDialog.Show(IsVisible ? this : null, Strings.T("SettingsUnreadableTitle"),
                Strings.T("SettingsUnreadable"), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning), DispatcherPriority.ApplicationIdle);
        if (App.Settings.FirewallEnabled)
        {
            EnableInBackground(App.Settings.FirewallMode, ok =>
            {
                // Also after a failed takeover: the last redraw was still "starting", and the retry only redraws once it succeeds.
                UpdateStatus();
                if (!ok && _svc.OwnedByAnotherHost) StartOwnershipRetry();
            });
        }
        // Protection is off: a heartbeat left by a crash during an enable would keep the recovery task waiting for this app.
        else GimboWall.Service.Wfp.PolicyRecovery.ClearHeartbeat();
        UpdateStatus();
        var isAdmin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        if (!isAdmin) StatusText.Text += "  ⚠️ " + (Strings.Current == Lang.De ? "Als Administrator starten, damit wirklich gefiltert wird" : "Run as Admin for kernel filtering");
        Closing += (_, _) =>
        {
            if (AllowedExpander != null && BlockedExpander != null)
            {
                App.Settings.AllowedRulesExpanded = AllowedExpander.IsExpanded;
                App.Settings.BlockedRulesExpanded = BlockedExpander.IsExpanded;
            }
            // Before the save: Closed saves again only while this app owns the engine (not beside the service).
            WindowLayoutPersistence.Save(this, App.Settings);
            App.Settings.Save();
        };
        _tray = new TrayService(this, _svc);
        System.Windows.Application.Current.SessionEnding += (_, _) => _sessionEnding = true;
        _backupCoordinator = new BackupCoordinator(_svc, App.Settings);
        _backupCoordinator.BackupCompleted += _ => SettingsTabContent?.NotifyBackupStatusChanged();
        // Started here, not in Loaded: a start minimized to the tray never loads the window.
        var cleanupTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        cleanupTimer.Tick += (_, _) => RunAutoCleanupIfDue();
        cleanupTimer.Start();
        GeoCountry.Updated += OnGeoUpdated;
        GeoCountry.Warm();
        // Before anything starts the speed service (the tracker does, through the bandwidth service): its first sample,
        // off the UI thread, then already uses the pinned adapter.
        NetworkSpeedService.Instance.SetPreferredAdapter(App.Settings.PreferredNetworkAdapterId, App.Settings.PreferredNetworkAdapterName, sampleNow: false);
        ProcessTrafficTracker.Instance.ActivityUpdated += OnActivityUpdated;
        ProcessTrafficTracker.Instance.Start();
        NetworkSpeedService.Instance.SpeedUpdated += OnNetworkSpeedUpdated;
        NetworkSpeedService.Instance.PreferredAdapterChanged += OnPreferredAdapterChanged;
        NetworkSpeedService.Instance.Start();
        RenderStabilityManager.Instance.RenderPausedChanged += OnRenderPausedChanged;
        RenderStabilityManager.Instance.SoftwareFallbackActivated += OnSoftwareFallbackActivated;
        ConnectivityService.Instance.Start(_notifications);
        AppInfoMonitorService.Instance.Start(_notifications, _svc);
        PathToIconConverter.IconChanged += OnAppIconChanged;
        FloatingAlertsController.PauseStateChanged += OnFloatingAlertsPauseStateChanged;
        ThemeManager.Applied += UpdateTaskbarBadge;
        UpdateAvailableButtonState();
        UpdateNotifPauseIndicator();
        MenuToggleHelper.Attach(MoreBtn, MoreOptionsMenu);
        if (SearchIconBtn != null && RecentSearchesMenu != null)
            MenuToggleHelper.Attach(SearchIconBtn, RecentSearchesMenu, beforeOpen: () => PopulateRecentSearchesMenu(RecentSearchesMenu));
        Closed += (_, _) =>
        {
            // Not while Windows ends or the setup replaces this version.
            if (!_sessionEnding && !UpdateService.InstallerStarted) App.ReopenWhenAskedWhileClosing();
            // A safety backup still running ends after the engine is released: nothing destructive may follow it.
            _closed = true;
            // A rule rewrite cut off by the exit leaves old Windows allow rules behind; the work never needs the UI thread.
            Task.WaitAny(_ruleWork);
            _backupCoordinator.Dispose();
            _alertsPauseExpiryTimer?.Stop();
            FloatingAlertsController.PauseStateChanged -= OnFloatingAlertsPauseStateChanged;
            ThemeManager.Applied -= UpdateTaskbarBadge;
            TopBandwidthFlyout.Close();
            CloseUpdateFlow();
            PathToIconConverter.IconChanged -= OnAppIconChanged;
            AppInfoMonitorService.Instance.Stop();
            ConnectivityService.Instance.Stop();
            _hotkeys.HotkeyPressed -= OnGlobalHotkeyPressed;
            _hotkeys.Dispose();
            ProcessTrafficTracker.Instance.ActivityUpdated -= OnActivityUpdated;
            ProcessTrafficTracker.Instance.Stop();
            NetworkSpeedService.Instance.SpeedUpdated -= OnNetworkSpeedUpdated;
            NetworkSpeedService.Instance.PreferredAdapterChanged -= OnPreferredAdapterChanged;
            RenderStabilityManager.Instance.RenderPausedChanged -= OnRenderPausedChanged;
            RenderStabilityManager.Instance.SoftwareFallbackActivated -= OnSoftwareFallbackActivated;
            RenderStabilityManager.Instance.UnregisterWindow(_windowHandle);
            _windowHandle = IntPtr.Zero;
            GeoCountry.Updated -= OnGeoUpdated;
            _svc.OnAllowedActivity -= OnAllowedActivity;
            if (!_svc.OwnedByAnotherHost)
            {
                // Only the owner of the engine persists the protection state. The Windows
                // service keeps enforcing the last state the user chose.
                // The mode is not taken from the engine: it stays Ask until an enable has
                // run, the setting is the source of truth (the mode selector saves it).
                // An enable still running (it can wait minutes for a recovery run) counts as on: off would start the next run unprotected.
                App.Settings.FirewallEnabled = EnableRunning || _svc.IsMasterOn;
                App.Settings.Save();
            }
            if (!ReleaseEngine())
            {
                // The firewall policy could not be restored while closing. The next start
                // tells the user how to recover, because the host may be left without
                // outbound connectivity.
                App.Settings.PolicyRestoreFailed = true;
                App.Settings.Save();
            }
            _svc.Dispose();
            // Refreshed unread notifications are only kept in memory until now.
            _notifications.Flush();
        };
        StateChanged += (_, _) =>
        {
            RefreshUiVisibilityFlags();
            Dispatcher.InvokeAsync(UpdateMaximizeButtonIcon);
            UpdateStatusDotState();
        };
        IsVisibleChanged += (_, _) =>
        {
            RefreshUiVisibilityFlags();
            UpdateStatusDotState();
        };
        UpdateMaximizeButtonIcon();
        Loaded += (_, _) =>
        {
            RefreshUiVisibilityFlags();
            if (!_layoutRestored)
            {
                WindowLayoutPersistence.Restore(this, App.Settings);
                _layoutRestored = true;
            }
            // After the restored fill (queued at Loaded priority): a filled window stays WindowState.Normal, no state change sets it.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, UpdateMaximizeButtonIcon);
            UpdateFirewallTelemetry();
            // Cheap when the log did not grow: the reader hands back the same snapshot.
            var todayTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
            todayTimer.Tick += (_, _) => UpdateTodayStrip();
            todayTimer.Start();
            UpdateTodayStrip();
            TopBandwidthFlyout.QuickBlockRequested += appPath => SetVerdictFor(appPath, false);
            TopBandwidthFlyout.ShowHistoryRequested += () =>
            {
                SelectTab(MainTab.TrafficMonitor);
            };
            UpdateNotifBadge();
            CheckForUpdatesOnStartup();
            WarnAboutFailedPolicyRestore();
            if (App.Settings.TrafficWidgetVisible) SetTrafficWidgetVisible(true);
            else UpdateWidgetButtonState(false);
        };
        PreviewMouseDown += (_, _) => NotifyActiveModalAttention();
        _loading = false;
    }

    /// <summary>On exit and on a fatal crash: false when the firewall policy could not be restored.</summary>
    private bool ReleaseEngine()
    {
        if ((EnableRunning || _svc.IsMasterOn) && IsServiceRunning())
        {
            // Keep the default-deny and rules for the service's next poll instead of opening the machine for up to 5 s.
            // A running enable counts as on: HandOver waits for it.
            _svc.HandOver();
            return true;
        }
        return _svc.Disable();
    }

    /// <summary>Only a running service takes the engine over; a stopping one would leave the default-deny without an owner.</summary>
    private static bool IsServiceRunning()
    {
        try
        {
            using var service = new System.ServiceProcess.ServiceController("GimboWall");
            return service.Status == System.ServiceProcess.ServiceControllerStatus.Running;
        }
        catch
        {
            return false; // not installed
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = PresentationSource.FromVisual(this) as HwndSource;
        if (source != null)
        {
            _windowHandle = source.Handle;
            source.AddHook(WndProc);
            RenderStabilityManager.Instance.RegisterWindow(_windowHandle);
        }

        if (!_layoutRestored)
        {
            WindowLayoutPersistence.Restore(this, App.Settings);
            _layoutRestored = true;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        RenderStabilityManager.Instance.HandleWindowMessage(msg, wParam);
        const int WM_DPICHANGED = 0x02E0;
        const int WM_MOUSEACTIVATE = 0x0021;
        const int WM_SETCURSOR = 0x0020;
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_NCLBUTTONDOWN = 0x00A1;
        const int WM_RBUTTONDOWN = 0x0204;
        const int WM_NCRBUTTONDOWN = 0x00A4;

        const int WM_DISPLAYCHANGE = 0x007E;
        const int WM_SETTINGCHANGE = 0x001A;
        const int SPI_SETWORKAREA = 0x002F;

        // Resolution, monitor or taskbar changes can leave the window off-screen just like a DPI change.
        if (msg == WM_DPICHANGED || msg == WM_DISPLAYCHANGE || (msg == WM_SETTINGCHANGE && wParam == SPI_SETWORKAREA))
        {
            // WPF applies the suggested DPI rectangle first. Then fit the restored
            // window to the target monitor's working area in its new DPI context.
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                // A minimized window reports its parked position, clamping it would move the restore spot.
                if (WindowState == WindowState.Minimized) return;
                if (WorkAreaMaximize.IsFilled(this))
                    WorkAreaMaximize.Fill(this);
                else
                    WindowLayoutPersistence.KeepOnCurrentWorkArea(this);
            }));
        }

        if (App.WM_SHOW_MAIN_WINDOW != 0 && msg == App.WM_SHOW_MAIN_WINDOW)
        {
            Dispatcher.BeginInvoke(() =>
            {
                Show();
                if (WindowState == WindowState.Minimized)
                    WindowState = WindowState.Normal;
                Activate();
                Focus();
            });
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_MOUSEACTIVATE)
        {
            NotifyActiveModalAttention();
        }
        else if (msg == WM_SETCURSOR)
        {
            int mouseMsg = (int)((long)lParam >> 16) & 0xFFFF;
            if (mouseMsg is WM_LBUTTONDOWN or WM_NCLBUTTONDOWN or WM_RBUTTONDOWN or WM_NCRBUTTONDOWN)
            {
                NotifyActiveModalAttention();
            }
        }

        return IntPtr.Zero;
    }

    private void NotifyActiveModalAttention()
    {
        try
        {
            foreach (Window owned in OwnedWindows)
            {
                if (owned.IsVisible)
                {
                    if (owned is EditRuleDialog dialog)
                    {
                        dialog.TriggerAttention();
                    }
                }
            }
        }
        catch { }
    }

    public void RefreshLanguage()
    {
        bool isLanguageSwitch = !_loading;
        Title = "Gimbo Wall";
        TitleText.Text = "Gimbo Wall";
        if (BrandingPanel != null)
        {
            BrandingPanel.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("WindowAbout"), KeyboardShortcuts.About);
            AutomationProperties.SetName(BrandingPanel, Strings.T("WindowAbout"));
            AutomationProperties.SetAcceleratorKey(BrandingPanel, KeyboardShortcuts.About);
        }
        UpdateNotifPauseIndicator();
        AutomationProperties.SetName(NotifBtn, Strings.T("Notifications"));
        AutomationProperties.SetAcceleratorKey(NotifBtn, KeyboardShortcuts.Notifications);
        if (WidgetBtn != null)
        {
            WidgetBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("FloatingWidgetTooltip"), KeyboardShortcuts.Widget);
            AutomationProperties.SetName(WidgetBtn, Strings.T("NetworkWidgetMenu"));
            AutomationProperties.SetAcceleratorKey(WidgetBtn, KeyboardShortcuts.Widget);
        }
        SettingsBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavSettingsTooltip"), KeyboardShortcuts.Settings);
        AutomationProperties.SetName(SettingsBtn, Strings.T("Settings"));
        AutomationProperties.SetAcceleratorKey(SettingsBtn, KeyboardShortcuts.Settings);
        MoreBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("MoreOptions"), KeyboardShortcuts.More);
        AutomationProperties.SetName(MoreBtn, Strings.T("MoreOptions"));
        AutomationProperties.SetAcceleratorKey(MoreBtn, KeyboardShortcuts.More);
        if (MoreOptionsMenu != null)
        {
            MoreHelpItem.Header = Strings.T("Help");
            MoreDocsItem.Header = Strings.T("DocumentationWiki");
            MoreChangelogItem.Header = Strings.T("Changelog");
            MoreCheckUpdatesItem.Header = Strings.T("CheckForUpdates");
            MoreAboutItem.Header = Strings.T("WindowAbout");
            MoreAboutItem.InputGestureText = KeyboardShortcuts.About;
            MoreExitItem.Header = Strings.T("ExitApp");
        }
        TabFirewallText.Text = Strings.T("NavFirewall");
        AutomationProperties.SetName(TabFirewallBtn, TabFirewallText.Text);
        AutomationProperties.SetAcceleratorKey(TabFirewallBtn, KeyboardShortcuts.Firewall);
        TabFirewallBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavFirewallTooltip"), KeyboardShortcuts.Firewall);
        TabTrafficText.Text = Strings.T("NavTraffic");
        AutomationProperties.SetName(TabTrafficBtn, TabTrafficText.Text);
        AutomationProperties.SetAcceleratorKey(TabTrafficBtn, KeyboardShortcuts.TrafficMonitor);
        TabTrafficBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavTrafficTooltip"), KeyboardShortcuts.TrafficMonitor);
        TabConnectionsText.Text = Strings.T("NavConnections");
        AutomationProperties.SetName(TabConnectionsBtn, TabConnectionsText.Text);
        AutomationProperties.SetAcceleratorKey(TabConnectionsBtn, KeyboardShortcuts.ConnectionsLog);
        TabConnectionsBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavConnectionsTooltip"), KeyboardShortcuts.ConnectionsLog);
        TabStatsText.Text = Strings.T("NavStats");
        AutomationProperties.SetName(TabStatsBtn, TabStatsText.Text);
        AutomationProperties.SetAcceleratorKey(TabStatsBtn, KeyboardShortcuts.Statistics);
        TabStatsBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavStatsTooltip"), KeyboardShortcuts.Statistics);

        TrafficMonitorTabContent?.RefreshLanguage();
        ConnectionsLogTabContent?.RefreshLanguage();
        StatisticsTabContent?.RefreshLanguage();
        SettingsTabContent?.RefreshLanguage();
        AboutTabContent?.RefreshLanguage();
        NotificationsTabContent?.RefreshLanguage();
        ModeLbl.Text = Strings.T("Mode");
        UpdateWinUpdateToggle();
        SearchPlaceholder.Text = Strings.T("SearchPlaceholder");
        FirewallChartTitleText.Text = $"{Strings.T("TrafficTelemetryTitle")} ({TrafficMonitorView.RangeLabel(_firewallTimeWindowSeconds)})";
        FirewallTime1mBtn.Content = Strings.T("ChartTime1m");
        FirewallTime1mBtn.ToolTip = Strings.T("ChartTime1mTooltip");
        FirewallTime5mBtn.Content = Strings.T("ChartTime5m");
        FirewallTime5mBtn.ToolTip = Strings.T("ChartTime5mTooltip");
        FirewallTime10mBtn.Content = Strings.T("ChartTime10m");
        FirewallTime10mBtn.ToolTip = Strings.T("ChartTime10mTooltip");
        FirewallPeakPill.ToolTip = Strings.T("ChartScaleTooltip");
        FirewallPauseChartBtn.ToolTip = _isFirewallChartPaused ? Strings.T("ChartResumeTooltip") : Strings.T("ChartPauseTooltip");
        FirewallThroughputPill.ToolTip = Strings.T("TopConsumersHeader");
        FirewallTrafficGraph?.RefreshLanguage();
        UpdateFirewallScaleText();
        TopBandwidthFlyout.RefreshLanguage();
        _trafficWidget?.RefreshLanguage();
        _tray?.RefreshLanguage();
        _updateNotice?.RefreshLocalization();
        UpdateAvailableButtonState();
        if (RulesLoadingTitle != null) RulesLoadingTitle.Text = Strings.T("RulesLoadingTitle");
        if (RulesLoadingSub != null) RulesLoadingSub.Text = Strings.T("RulesLoadingSub");

        UpdateColumnHeaders();

        if (CountryFilterChip != null && !string.IsNullOrEmpty(_countryFilter))
        {
            CountryFilterChip.ToolTip = string.Format(Strings.T("CountryFilterActive"), _countryFilter.ToUpperInvariant()) + " · " + Strings.T("ClearCountryFilterHint");
        }

        InvalidateAllTooltips();
        OnActivityUpdated();
        if (isLanguageSwitch)
        {
            RefreshRules();
        }
        TodayAllowBtn.Content = Strings.T("HomeAllowAnyway");
        _todayEntries = null; // recount, so the strip speaks the new language
        UpdateTodayStrip();

        UpdateExpanderHeaders();
        var m = IndexFromMode(App.Settings.FirewallMode);
        _loading = true;
        ModeBox.Items.Clear();
        ModeBox.Items.Add(new ComboBoxItem { Content = Strings.T("ModeAsk"), Tag = Strings.T("ModeAskShort") });
        ModeBox.Items.Add(new ComboBoxItem { Content = Strings.T("ModeBlockAll"), Tag = Strings.T("ModeBlockAllShort") });
        ModeBox.Items.Add(new ComboBoxItem { Content = Strings.T("ModeKillswitch"), Tag = Strings.T("ModeKillswitchShort") });
        ModeBox.SelectedIndex = m;
        _loading = false;
        UpdateMaximizeButtonIcon();
        UpdateCloseButtonTooltip();
        UpdateStatus();
    }

    public void UpdateCloseButtonTooltip()
    {
        if (CloseBtn == null) return;
        bool toTray = App.Settings.MinimizeToTrayOnClose;
        var closeLabel = Strings.T(toTray ? "CloseToTray" : "CloseApp");
        // The X and Alt+F4 share one action (see ExecuteTitleBarShortcut), so the
        // chip stays visible in both tray modes instead of leaving the button bare.
        CloseBtn.ToolTip = HotkeyToolTipContent.WithShortcut(closeLabel, KeyboardShortcuts.Close);
        AutomationProperties.SetName(CloseBtn, closeLabel);
        AutomationProperties.SetAcceleratorKey(CloseBtn, KeyboardShortcuts.Close);

        if (MinimizeBtn != null)
        {
            var minLabel = Strings.T("Minimize");
            // With the window maximized Win+Down restores it, so the minimize
            // button no longer advertises that gesture.
            MinimizeBtn.ToolTip = IsWindowMaximized
                ? minLabel
                : HotkeyToolTipContent.WithShortcut(minLabel, KeyboardShortcuts.Minimize);
            AutomationProperties.SetName(MinimizeBtn, minLabel);
            AutomationProperties.SetAcceleratorKey(MinimizeBtn, KeyboardShortcuts.Minimize);
        }
    }

    private bool IsWindowMaximized => WorkAreaMaximize.IsFilled(this) || WindowState == WindowState.Maximized;

    private void UpdateMaximizeButtonIcon()
    {
        if (MaximizeBtn == null || MaximizeIconPath == null) return;
        bool isMaximized = IsWindowMaximized;
        if (MinimizeBtn != null)
        {
            MinimizeBtn.ToolTip = isMaximized
                ? Strings.T("Minimize")
                : HotkeyToolTipContent.WithShortcut(Strings.T("Minimize"), KeyboardShortcuts.Minimize);
        }
        var label = Strings.T(isMaximized ? "Restore" : "Maximize");
        MaximizeBtn.ToolTip = HotkeyToolTipContent.WithShortcut(label, isMaximized ? KeyboardShortcuts.Restore : KeyboardShortcuts.Maximize);
        AutomationProperties.SetName(MaximizeBtn, label);
        AutomationProperties.SetAcceleratorKey(MaximizeBtn, KeyboardShortcuts.Maximize);
        MaximizeIconPath.Data = Geometry.Parse(isMaximized
            ? "M 6 2 L 6 6 L 2 6 M 6 6 L 2.5 2.5 M 8 12 L 8 8 L 12 8 M 8 8 L 11.5 11.5"
            : "M 3 7 L 3 3 L 7 3 M 3 3 L 6.5 6.5 M 11 7 L 11 11 L 7 11 M 11 11 L 7.5 7.5");
    }

    public async Task ClearAllRulesFromSettingsAsync()
    {
        if (!await TryCreateSafetyBackupAsync(BackupReason.PreClear)) return;
        await RunRuleWorkAsync("ClearAllRules", _svc.ClearAllRules);
        RefreshRules(SearchBox.Text);
    }

    private int _ruleJobs;
    private bool _rulesBusy => _ruleJobs > 0;
    private Task _ruleWork = Task.CompletedTask;

    /// <summary>
    /// Work that rewrites every firewall rule (one COM call each) runs off the UI thread, like the enable;
    /// the switch and the mode box wait meanwhile. Jobs run one after another, and closing waits for the last.
    /// False when the work threw (the error is logged).
    /// </summary>
    private async Task<bool> RunRuleWorkAsync(string source, Action work)
    {
        if (_closed) return false;
        _ruleJobs++;
        UpdateStatus();
        try
        {
            // Runs after the previous job whether it failed or not; that one logged its own error.
            await (_ruleWork = _ruleWork.ContinueWith(_ => work(), TaskScheduler.Default));
            return true;
        }
        catch (Exception ex)
        {
            App.LogError(source, ex);
            return false;
        }
        finally
        {
            _ruleJobs--;
            UpdateStatus();
        }
    }

    /// <summary>
    /// Snapshots the live state before a destructive change. Without that snapshot the
    /// change could not be undone, so the caller aborts and the user is told why.
    /// </summary>
    private async Task<bool> TryCreateSafetyBackupAsync(BackupReason reason)
    {
        // Off the UI thread: a backup folder on a sleeping NAS would freeze the window for the network timeout.
        var result = await Task.Run(() => _backupCoordinator.CreateSafetyBackup(reason));
        if (_closed) return false;
        if (result.Success) return true;

        ConfirmDialog.Show(
            this,
            "Gimbo Wall",
            Strings.T("SafetyBackupFailed", result.ErrorMessage ?? ""),
            Strings.T("Ok"),
            string.Empty,
            ConfirmIconType.Warning);
        return false;
    }

    public Task<BackupCreateResult> CreateManualBackupFromSettingsAsync()
    {
        return Task.Run(_backupCoordinator.CreateManualBackup);
    }

    public void TriggerAutoBackupSoon()
    {
        _backupCoordinator.TriggerAutoCheckSoon();
    }

    /// <returns>True when restored, null when applied but the settings could not be saved, false when nothing was restored.</returns>
    public Task<bool?> RestoreFromBackupAsync(BackupDocument doc, bool restoreRules, bool restoreSettings) =>
        doc == null ? Task.FromResult<bool?>(false) : RestoreAfterBackupAsync(() => doc, restoreRules, restoreSettings);

    private bool _restoring;

    /// <param name="takeDocument">Read once the safety backup is done: a reset keeps what the user changed while it ran.</param>
    private async Task<bool?> RestoreAfterBackupAsync(Func<BackupDocument> takeDocument, bool restoreRules, bool restoreSettings)
    {
        // A reset during a restore (or the other way round): whichever finished last would decide the settings.
        if (_restoring) return false;
        _restoring = true;
        try { return await RestoreCoreAsync(takeDocument, restoreRules, restoreSettings); }
        finally { _restoring = false; }
    }

    private async Task<bool?> RestoreCoreAsync(Func<BackupDocument> takeDocument, bool restoreRules, bool restoreSettings)
    {
        if (!await TryCreateSafetyBackupAsync(BackupReason.PreRestore)) return false;
        var doc = takeDocument();

        var rulesRestored = !(restoreRules && doc.Payload.Rules is { } rules)
            || await RunRuleWorkAsync("Restore", () => _svc.ReplaceAllRules(rules));
        // Closed meanwhile: the hotkeys, the engine and the window are gone; applying on would save empty shortcuts.
        if (_closed) return false;
        if (!rulesRestored)
        {
            ConfirmDialog.Show(this, "Gimbo Wall", Strings.T("RestoreRulesFailed"), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
            RefreshRules(SearchBox.Text); // some rules may already be replaced
            return false;
        }

        var saved = true;
        if (restoreSettings && doc.Payload.Settings != null)
        {
            // Off the UI thread: another folder's permissions are read up its whole path, on a network drive until the timeout.
            var restoredFolder = doc.Payload.Settings.BackupDirectory?.Trim() ?? "";
            var folderProtected = restoredFolder.Length > 0 && !AppSettings.IsUntrustedPath(restoredFolder)
                && !string.Equals(restoredFolder, App.Settings.BackupDirectory?.Trim(), StringComparison.OrdinalIgnoreCase)
                && await Task.Run(() => BackupService.IsProtectedFolder(restoredFolder));
            if (_closed) return false;
            App.Settings.ApplyRestoredPreferences(doc.Payload.Settings, _ => folderProtected);
            // The values are live already: applied on, so the page, theme and shortcuts show what is in effect.
            saved = App.Settings.TrySave();
            if (!saved)
            {
                ConfirmDialog.Show(this, "Gimbo Wall", Strings.T("RestoreSettingsNotSaved"), Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
                // The dialog runs its own message loop: an exit from the tray or a logoff may have closed the window meanwhile.
                if (_closed) return false;
            }
            UiScale.Set(App.Settings.UiScale);
            if (_trafficWidget != null)
            {
                // An open widget only reads its options when it is created.
                _trafficWidget.ApplyAlwaysOnTop(App.Settings.TrafficWidgetAlwaysOnTop);
                _trafficWidget.SetCompactMode(App.Settings.TrafficWidgetCompactMode);
            }
            NetworkSpeedService.Instance.SetPreferredAdapter(App.Settings.PreferredNetworkAdapterId, App.Settings.PreferredNetworkAdapterName);

            // The restored shortcuts differ from the registered ones; swap them in place instead of asking the user
            // to restart. One another program owns keeps the working one, and settings show that one.
            _hotkeys.RegisterBoth(this, App.Settings.GlobalHotkey, App.Settings.WidgetHotkey);
            App.Settings.GlobalHotkey = _hotkeys.RegisteredFor(GlobalHotkeyService.MainHotkeyId);
            App.Settings.WidgetHotkey = _hotkeys.RegisteredFor(GlobalHotkeyService.WidgetHotkeyId);
            App.Settings.TrySave();

            Strings.Current = App.Settings.Language;
            ThemeManager.Apply(App.Settings.Theme);
            await StartupHelper.SetStartupEnabledAsync(App.Settings.RunAtStartup, App.Settings.StartMinimized);
            if (_closed) return false;
            SetWindowsServiceAccess(); // the restored switches need their firewall rules
            // Both read first: setting one saves the state of both.
            var (allowedOpen, blockedOpen) = (App.Settings.AllowedRulesExpanded, App.Settings.BlockedRulesExpanded);
            AllowedExpander.IsExpanded = allowedOpen;
            BlockedExpander.IsExpanded = blockedOpen;
            UpdateExpanderRowHeights();

            // While protection is starting or stopping, FirewallEnabled is not set yet: reconciling now would undo that switch.
            if (!_svc.OwnedByAnotherHost && !_isEnabling && !_disabling)
            {
                if (App.Settings.FirewallEnabled)
                {
                    if (!_svc.IsMasterOn)
                    {
                        if (!_isEnabling) EnableInBackground(App.Settings.FirewallMode, _ => UpdateStatus());
                    }
                    else if (_svc.Mode != App.Settings.FirewallMode)
                    {
                        var mode = App.Settings.FirewallMode;
                        await RunRuleWorkAsync("SetMode", () => _svc.SetMode(mode));
                    }
                }
                else if (_svc.IsMasterOn)
                {
                    await DisableInBackgroundAsync();
                }
            }
        }

        if (_closed) return false;
        RefreshRules(SearchBox.Text);
        RefreshLanguage();
        UpdateStatus();
        UpdateCloseButtonTooltip();
        UpdateNotifPauseIndicator();
        return saved ? true : null;
    }

    /// <summary>Re-reads the protection state; UpdateStatus also refreshes the tray icon and an open tray menu.</summary>
    public void RefreshProtectionState()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(RefreshProtectionState);
            return;
        }
        UpdateStatus();
        UpdateCloseButtonTooltip();
    }

    /// <summary>Without a running service, exiting lifts the protection: asked first, except while Windows shuts down.</summary>
    internal bool ConfirmExit() =>
        _sessionEnding || (!EnableRunning && !_svc.IsMasterOn) || IsServiceRunning()
        || ConfirmDialog.Show(IsVisible ? this : null, Strings.T("ExitUnprotectedTitle"), Strings.T("ExitUnprotectedDesc"),
            Strings.T("ExitUnprotectedOk"), Strings.T("Cancel"), ConfirmIconType.Warning);

    /// <param name="confirm">From a menu; an update install exits without asking.</param>
    public void ExitApplication(bool confirm = false)
    {
        if (confirm && !ConfirmExit()) return;
        _tray?.RequestExit();
    }

    private bool _sessionEnding;
    private bool _isBrandingPressed;
    private System.Windows.Point _brandingDownPos;

    private void BrandingPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        _brandingDownPos = e.GetPosition(this);
        _isBrandingPressed = true;
        BrandingPanel.CaptureMouse();
        e.Handled = true;
    }

    private void BrandingPanel_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isBrandingPressed) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _isBrandingPressed = false;
            if (BrandingPanel.IsMouseCaptured) BrandingPanel.ReleaseMouseCapture();
            return;
        }

        var current = e.GetPosition(this);
        if (IsDrag(_brandingDownPos, current))
        {
            _isBrandingPressed = false;
            if (BrandingPanel.IsMouseCaptured) BrandingPanel.ReleaseMouseCapture();
            DragWindow(current);
        }
    }

    private static bool IsDrag(System.Windows.Point from, System.Windows.Point to) =>
        Math.Abs(to.X - from.X) >= SystemParameters.MinimumHorizontalDragDistance ||
        Math.Abs(to.Y - from.Y) >= SystemParameters.MinimumVerticalDragDistance;

    private void DragWindow(System.Windows.Point pointer)
    {
        if (WorkAreaMaximize.IsFilled(this))
        {
            WorkAreaMaximize.RestoreForDrag(this, pointer);
            UpdateMaximizeButtonIcon();
        }
        DragMove();
    }

    private void BrandingPanel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isBrandingPressed) return;
        _isBrandingPressed = false;
        var inside = new Rect(0, 0, BrandingPanel.ActualWidth, BrandingPanel.ActualHeight)
            .Contains(e.GetPosition(BrandingPanel));
        if (BrandingPanel.IsMouseCaptured) BrandingPanel.ReleaseMouseCapture();
        e.Handled = true;

        if (inside)
        {
            if (CurrentTab == MainTab.About)
                SelectTab(_previousTab);
            else
                SelectTab(MainTab.About);
        }
    }

    private void BrandingPanel_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isBrandingPressed = false;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WorkAreaMaximize.Toggle(this);
            UpdateMaximizeButtonIcon();
            return;
        }
        if (e.ButtonState != MouseButtonState.Pressed) return;
        if (!WorkAreaMaximize.IsFilled(this))
        {
            DragMove();
            return;
        }
        // Filled, only a real drag restores the window: on the press alone a click shrank it, and a double click filled it again.
        _titleBarDownPos = e.GetPosition(this);
        ((UIElement)sender).CaptureMouse();
    }

    private System.Windows.Point? _titleBarDownPos;

    private void TitleBar_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_titleBarDownPos is not { } down) return;
        var current = e.GetPosition(this);
        var pressed = e.LeftButton == MouseButtonState.Pressed;
        if (pressed && !IsDrag(down, current)) return;
        _titleBarDownPos = null;
        ((UIElement)sender).ReleaseMouseCapture();
        if (pressed) DragWindow(current);
    }

    private void TitleBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_titleBarDownPos == null) return;
        _titleBarDownPos = null;
        ((UIElement)sender).ReleaseMouseCapture();
    }

    private void TitleBar_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e) => _titleBarDownPos = null;

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WorkAreaMaximize.Toggle(this);
        UpdateMaximizeButtonIcon();
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OnAskConnection(ConnectionEvent ev)
    {
        // Raised on the monitor thread: the remote maps are only touched on the UI thread.
        Dispatcher.BeginInvoke(() => RememberLastRemote(ev, isBlocked: false));
        AppInfoMonitorService.Instance.CheckApp(ev.AppPath);
        PromptManager.Instance.Enqueue(ev);
    }

    private void OnUnknownBlocked(ConnectionEvent ev)
    {
        // File and signature checks stay on the raising thread, like OnAskConnection.
        AppInfoMonitorService.Instance.CheckApp(ev.AppPath);
        Dispatcher.BeginInvoke(() =>
        {
            RememberLastRemote(ev, isBlocked: true);
            _notifications.Add(AppNotificationKind.SilentBlock, ev.AppPath, ev.DisplayName,
                string.IsNullOrEmpty(ev.RemoteAddress) ? null : NetworkEndpoint.Join(ev.RemoteAddress, ev.RemotePort), ev.Direction == Direction.Inbound);
        });
    }

    private void OnBlockedActivity(ConnectionEvent ev)
    {
        AppInfoMonitorService.Instance.CheckApp(ev.AppPath);
        Dispatcher.BeginInvoke(() => RememberLastRemote(ev, isBlocked: true));
    }

    private void OnAllowedActivity(ConnectionEvent ev)
    {
        Dispatcher.BeginInvoke(() =>
        {
            RememberLastRemote(ev, isBlocked: false);
        });
    }

    internal void RecordAutoBlock(ConnectionEvent ev, bool alsoInbound = false)
    {
        RememberLastRemote(ev, isBlocked: true);
        _notifications.Add(AppNotificationKind.AutoBlocked, ev.AppPath, ev.DisplayName,
            string.IsNullOrEmpty(ev.RemoteAddress) ? null : NetworkEndpoint.Join(ev.RemoteAddress, ev.RemotePort), ev.Direction == Direction.Inbound);
        // One notice, the card, as the switch says; no Windows balloon beside it: a burst of timeouts turned each into a
        // notification of its own. The bell lists every one either way.
        if (App.Settings.ToastAutoBlockEnabled)
        {
            AutoBlockToast.ShowToast(ev, () =>
            {
                // An inbound event, or a ticked "reachable from outside", opens it to other computers: said before the click.
                var note = ev.Direction == Direction.Inbound ? Strings.T("InboundWarning") : alsoInbound ? Strings.T("AllowAlsoInboundNote") : null;
                if (!ConfirmAllowProgram(ev.DisplayName, ev.AppPath, note)) return;
                _svc.AllowRequest(ev, alsoInbound, permanent: true);
                _notifications.MarkRelatedRead(AppNotificationKind.AutoBlocked, ev.AppPath);
                RefreshRules(SearchBox.Text);
            });
        }
    }

    /// <summary>
    /// Records an app that was left undecided. It gets no rule and stays pending;
    /// the notification lets the user allow or block it later from the panel.
    /// </summary>
    internal void RecordPendingDecision(ConnectionEvent ev)
    {
        _notifications.Add(AppNotificationKind.PendingDecision, ev.AppPath, ev.DisplayName,
            string.IsNullOrEmpty(ev.RemoteAddress) ? null : NetworkEndpoint.Join(ev.RemoteAddress, ev.RemotePort), ev.Direction == Direction.Inbound);
    }

    private void OnFloatingAlertsPauseStateChanged()
    {
        Dispatcher.BeginInvoke(() =>
        {
            UpdateNotifPauseIndicator();
            ShowHeldUpdateNotice();
        });
    }

    private void UpdateNotifPauseIndicator()
    {
        var pauseLabel = FloatingAlertsController.GetPausedStatusLabel(App.Settings);
        bool isPaused = !string.IsNullOrEmpty(pauseLabel);

        if (NotifPausedDot != null)
            NotifPausedDot.Visibility = isPaused ? Visibility.Visible : Visibility.Collapsed;

        if (NotifBtn != null)
        {
            var baseLabel = Strings.T("Notifications");
            var tipText = isPaused ? $"{baseLabel} ({pauseLabel})" : baseLabel;
            NotifBtn.ToolTip = HotkeyToolTipContent.WithShortcut(tipText, KeyboardShortcuts.Notifications);
        }

        if (isPaused && !App.Settings.FloatingAlertsPausedPermanent)
        {
            if (_alertsPauseExpiryTimer == null)
            {
                _alertsPauseExpiryTimer = new DispatcherTimer(DispatcherPriority.Background)
                {
                    Interval = TimeSpan.FromSeconds(15)
                };
                _alertsPauseExpiryTimer.Tick += (_, _) =>
                {
                    if (!App.Settings.IsFloatingAlertsPaused())
                    {
                        _alertsPauseExpiryTimer.Stop();
                        FloatingAlertsController.Resume();
                    }
                    else
                    {
                        UpdateNotifPauseIndicator();
                    }
                };
            }
            if (!_alertsPauseExpiryTimer.IsEnabled)
                _alertsPauseExpiryTimer.Start();
        }
        else
        {
            _alertsPauseExpiryTimer?.Stop();
        }
    }

    private int _lastNotifCount;
    private void UpdateNotifBadge()
    {
        UpdateAvailableButtonState();
        if (NotifBadge == null || NotifBadgeText == null) return;
        var count = _notifications.UnreadCount;
        if (count <= 0)
        {
            NotifBadge.Visibility = Visibility.Collapsed;
            _lastNotifCount = 0;
            return;
        }
        NotifBadgeText.Text = count > 99 ? "99+" : count.ToString();
        NotifBadge.Visibility = Visibility.Visible;
        if (count > _lastNotifCount)
        {
            TriggerNotifPulse();
        }
        _lastNotifCount = count;
    }

    private void TriggerNotifPulse()
    {
        if (NotifBadge != null)
        {
            var scale = new ScaleTransform(1.0, 1.0);
            NotifBadge.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            NotifBadge.RenderTransform = scale;

            var anim = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(650),
                KeyFrames = new DoubleKeyFrameCollection
                {
                    new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                    new EasingDoubleKeyFrame(1.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                    new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }),
                    new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(650)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                }
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        if (NotifBellPath != null)
        {
            var rotate = new RotateTransform(0);
            NotifBellPath.RenderTransformOrigin = new System.Windows.Point(0.5, 0.15);
            NotifBellPath.RenderTransform = rotate;

            var swingAnim = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(650),
                KeyFrames = new DoubleKeyFrameCollection
                {
                    new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                    new EasingDoubleKeyFrame(-12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                    new EasingDoubleKeyFrame(10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }),
                    new EasingDoubleKeyFrame(-6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(390)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }),
                    new EasingDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(510)), new QuadraticEase { EasingMode = EasingMode.EaseInOut }),
                    new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(650)), new QuadraticEase { EasingMode = EasingMode.EaseOut }),
                }
            };
            rotate.BeginAnimation(RotateTransform.AngleProperty, swingAnim);
        }
    }

    internal void CleanPendingDecisionNotifications()
    {
        // Pending items are only meaningful while their direction still has no verdict.
        // Collected first and removed in one go: one save of the file, not one per entry.
        var settled = _notifications.All
            .Where(n => n.Kind == AppNotificationKind.PendingDecision && !string.IsNullOrWhiteSpace(n.AppPath)
                && _svc.IsDecided(n.AppPath!, n.Inbound ? Direction.Inbound : Direction.Outbound))
            .Select(n => n.Id)
            .ToHashSet();
        if (settled.Count > 0) _notifications.RemoveAll(n => settled.Contains(n.Id));
    }

    public void ShowNotifications()
    {
        ShowMainWindow();
        SelectTab(MainTab.Notifications);
    }

    private void Notifications_Click(object sender, RoutedEventArgs e)
    {
        if (sender == NotifBtn && CurrentTab == MainTab.Notifications)
        {
            SelectTab(_previousTab);
            return;
        }
        ShowNotifications();
    }

    private void UpdateAvailableButtonState()
    {
        bool hasUpdate = _activeUpdateResult is { IsUpdateAvailable: true } ||
                         _notifications.All.Any(n => n.Kind == AppNotificationKind.UpdateAvailable);

        if (UpdateAvailableBtn != null)
        {
            UpdateAvailableBtn.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
        }

        if (hasUpdate && UpdateBtnText != null && UpdateAvailableBtn != null)
        {
            UpdateBtnText.Text = Strings.T("Update");
            var versionLabel = _activeUpdateResult?.LatestVersionLabel;
            if (string.IsNullOrEmpty(versionLabel))
            {
                var n = _notifications.All.FirstOrDefault(x => x.Kind == AppNotificationKind.UpdateAvailable);
                versionLabel = n?.Detail;
            }
            var announcement = !string.IsNullOrEmpty(versionLabel)
                ? Strings.T("UpdateAvailable", versionLabel)
                : Strings.T("UpdateActionTooltip");
            UpdateAvailableBtn.ToolTip = HotkeyToolTipContent.WithShortcut(announcement, KeyboardShortcuts.Update);
            AutomationProperties.SetName(UpdateAvailableBtn, announcement);
            AutomationProperties.SetAcceleratorKey(UpdateAvailableBtn, KeyboardShortcuts.Update);
        }
    }

    private void UpdateAvailableBtn_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (UpdateBtnBorder == null || UpdateTextWrapper == null || UpdateBtnText == null) return;

        UpdateBtnBorder.SetResourceReference(Border.BackgroundProperty, "SelectionBgBrush");
        UpdateBtnBorder.SetResourceReference(Border.BorderBrushProperty, "BorderLightBrush");

        UpdateBtnText.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        double targetWidth = Math.Ceiling(UpdateBtnText.DesiredSize.Width) + 17;

        var widthAnim = new DoubleAnimation(targetWidth, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        UpdateTextWrapper.BeginAnimation(FrameworkElement.WidthProperty, widthAnim);

        var opacityAnim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        UpdateTextWrapper.BeginAnimation(UIElement.OpacityProperty, opacityAnim);
    }

    private void UpdateAvailableBtn_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (UpdateBtnBorder == null || UpdateTextWrapper == null) return;

        UpdateBtnBorder.SetResourceReference(Border.BackgroundProperty, "CardSecondaryBrush");
        UpdateBtnBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

        var widthAnim = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        UpdateTextWrapper.BeginAnimation(FrameworkElement.WidthProperty, widthAnim);

        var opacityAnim = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        UpdateTextWrapper.BeginAnimation(UIElement.OpacityProperty, opacityAnim);
    }

    private void UpdateAvailableBtn_Click(object sender, RoutedEventArgs e) => OpenUpdateFromNotification();

    private string _sortBy = "DisplayName";
    private bool _sortAsc = true;

    private void OnGeoUpdated() => Task.Run(() =>
    {
        ConnectionLogGeo.Resolve(ConnectionLogReader.Refresh(), force: true);
        Dispatcher.BeginInvoke(() => RefreshRules(SearchBox?.Text));
    });

    private int _refreshGeneration;
    private DispatcherTimer? _refreshRulesDebounceTimer;
    private string? _pendingFilter;
    private string? _countryFilter;
    private bool _missingFilter;
    private bool _newFilter;
    private bool _idleFilter;
    private static readonly TimeSpan NewRuleSpan = TimeSpan.FromDays(7);

    internal void RefreshRules(string? filter = null)
    {
        _pendingFilter = filter ?? SearchBox?.Text;
        if (_refreshRulesDebounceTimer == null)
        {
            _refreshRulesDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _refreshRulesDebounceTimer.Tick += (_, _) =>
            {
                _refreshRulesDebounceTimer.Stop();
                _ = ExecuteRefreshRulesAsync(_pendingFilter);
            };
        }
        _refreshRulesDebounceTimer.Stop();
        _refreshRulesDebounceTimer.Start();
    }

    private async Task ExecuteRefreshRulesAsync(string? filter = null)
    {
        // "chrome " found nothing while the empty state named "chrome": the ranking and that text use the trimmed search.
        filter = filter?.Trim();
        // One character does not filter while typing either (SearchBox_TextChanged).
        if (filter is { Length: 1 }) filter = null;
        int gen = Interlocked.Increment(ref _refreshGeneration);

        bool isInitialLoad = (BlockedGrid.ItemsSource == null && AllowedGrid.ItemsSource == null);
        if (isInitialLoad)
        {
            if (RulesLoadingOverlay != null) RulesLoadingOverlay.Visibility = Visibility.Visible;
            if (AllowedSectionBorder != null) AllowedSectionBorder.Visibility = Visibility.Collapsed;
            if (BlockedSectionBorder != null) BlockedSectionBorder.Visibility = Visibility.Collapsed;
        }

        if (RulesLoadingBar != null)
        {
            RulesLoadingBar.Visibility = Visibility.Visible;
        }

        try
        {
            var storeRules = _svc.Store.All.ToList();
            _all = storeRules;

            var sortBy = _sortBy;
            var sortAsc = _sortAsc;
            var countryFilter = _countryFilter;
            var missingFilter = _missingFilter;
            var newFilter = _newFilter;
            var idleFilter = _idleFilter;
            var newSince = DateTime.UtcNow - NewRuleSpan;
            var lastRemoteDict = new Dictionary<string, string>(_lastRemoteByApp, StringComparer.OrdinalIgnoreCase);
            var recentCountriesDict = new Dictionary<string, List<string>>(_recentCountriesByApp.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in _recentCountriesByApp)
            {
                recentCountriesDict[kvp.Key] = new List<string>(kvp.Value);
            }

            var (blockedRows, allowedRows, missing, newCount, idle) = await Task.Run(() =>
            {
                // Once per rebuild: one file lookup per rule, the rows only carry the result.
                var missing = RuleCleanup.Scan(storeRules).Missing.Select(r => r.AppPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var lastSeen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                var last = LastRemoteByApp(lastSeen);
                var idle = IdleRules(storeRules, lastSeen);
                foreach (var entry in lastRemoteDict)
                {
                    var program = LogStats.ProgramKey(entry.Key);
                    if (last.TryGetValue(program, out var existingIp))
                    {
                        var existingGeo = GeoCountry.Lookup(existingIp);
                        var newGeo = GeoCountry.Lookup(entry.Value);
                        if (existingGeo.HasCountry && !newGeo.HasCountry)
                            continue;
                    }
                    last[program] = entry.Value;
                }

                var q = string.IsNullOrWhiteSpace(filter)
                    ? storeRules
                    : storeRules.Where(r => r.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                            r.AppPath.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

                if (!string.IsNullOrEmpty(countryFilter))
                {
                    q = q.Where(r => MatchesCountryFilter(r, countryFilter, last, recentCountriesDict)).ToList();
                }

                if (missingFilter)
                {
                    q = q.Where(r => missing.Contains(r.AppPath)).ToList();
                }

                var newCount = storeRules.Count(r => r.CreatedAt >= newSince);
                if (newFilter)
                {
                    q = q.Where(r => r.CreatedAt >= newSince).ToList();
                }

                if (idleFilter)
                {
                    q = q.Where(r => idle.Contains(r.AppPath)).ToList();
                }

                static bool MatchesCountryFilter(AppRule r, string targetIso, Dictionary<string, string> lastIps, Dictionary<string, List<string>> recents)
                {
                    if (recents.TryGetValue(CountryKey(r.AppPath), out var rList) && rList.Any(c => string.Equals(c, targetIso, StringComparison.OrdinalIgnoreCase)))
                        return true;

                    lastIps.TryGetValue(LogStats.ProgramKey(r.AppPath), out var ip);
                    var geo = GeoCountry.Lookup(ip);
                    if (geo.HasCountry && string.Equals(geo.Iso2, targetIso, StringComparison.OrdinalIgnoreCase))
                        return true;

                    var activity = ProcessTrafficTracker.Instance.GetActivity(r.AppPath, r.Verdict);
                    var ep = activity.LastEndpoint ?? activity.LastBlockedEndpoint;
                    if (!string.IsNullOrEmpty(ep))
                    {
                        var liveIp = NetworkEndpoint.ExtractAddress(ep);
                        var liveGeo = GeoCountry.Lookup(liveIp);
                        if (liveGeo.HasCountry && string.Equals(liveGeo.Iso2, targetIso, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }

                    return false;
                }

                // Prewarm icon cache in background thread so UI binding never blocks on disk/shell I/O
                PathToIconConverter.Prewarm(q.Select(r => r.AppPath));

                static int GetSearchRank(AppRule r, string searchTerm)
                {
                    var name = r.DisplayName;
                    var exeName = Path.GetFileName(r.AppPath);

                    if (string.Equals(name, searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 0; // Exact match on DisplayName
                    if (!string.IsNullOrEmpty(exeName) && string.Equals(exeName, searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 1; // Exact match on executable filename
                    if (name.StartsWith(searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 2; // DisplayName starts with search term
                    if (!string.IsNullOrEmpty(exeName) && exeName.StartsWith(searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 3; // Executable filename starts with search term
                    if (name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 4; // DisplayName contains search term
                    if (!string.IsNullOrEmpty(exeName) && exeName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                        return 5; // Executable filename contains search term

                    return 6; // Path / folder match only
                }

                var searchFilter = filter?.Trim();
                var hasSearchFilter = !string.IsNullOrEmpty(searchFilter);

                Func<AppRule, object> key = sortBy switch
                {
                    "Direction" => r => (int)r.EffectiveInboundVerdict * 2 + (int)r.EffectiveOutboundVerdict,
                    "Country" => r =>
                    {
                        // Keyed like the list above: a Store app by its package, whatever version the rule names.
                        last.TryGetValue(LogStats.ProgramKey(r.AppPath), out var ip);
                        var geo = GeoCountry.Lookup(ip);
                        if (!geo.HasCountry)
                        {
                            var activity = ProcessTrafficTracker.Instance.GetActivity(r.AppPath, r.Verdict);
                            var ep = activity.LastEndpoint ?? activity.LastBlockedEndpoint;
                            if (!string.IsNullOrEmpty(ep))
                            {
                                var liveIp = NetworkEndpoint.ExtractAddress(ep);
                                var liveGeo = GeoCountry.Lookup(liveIp);
                                if (liveGeo.HasCountry) geo = liveGeo;
                            }
                        }
                        return CountryDisplay.Label(geo);
                    },
                    // Negated so the first (ascending) click puts what was online last on top; never seen sorts last.
                    "LastActive" => r => -(AppRuleRow.LastActiveUtc(ProcessTrafficTracker.Instance.GetActivity(r.AppPath, r.Verdict),
                        lastSeen.TryGetValue(LogStats.ProgramKey(r.AppPath), out var seen) ? seen : null)?.Ticks ?? 0),
                    _ => r => r.DisplayName
                };

                IEnumerable<AppRule> SortRules(IEnumerable<AppRule> items)
                {
                    if (newFilter) return items.OrderByDescending(r => r.CreatedAt);
                    if (hasSearchFilter)
                    {
                        var ranked = items.OrderBy(r => GetSearchRank(r, searchFilter!));
                        return sortAsc ? ranked.ThenBy(key) : ranked.ThenByDescending(key);
                    }
                    return sortAsc ? items.OrderBy(key) : items.OrderByDescending(key);
                }

                var blocked = SortRules(q.Where(r => r.Verdict == Verdict.Block)).Select(r => ToRow(r, last, recentCountriesDict, countryFilter, lastSeen, missing)).ToList();
                var allowed = SortRules(q.Where(r => r.Verdict == Verdict.Allow)).Select(r => ToRow(r, last, recentCountriesDict, countryFilter, lastSeen, missing)).ToList();
                return (blocked, allowed, missing, newCount, idle);
            });

            if (gen != _refreshGeneration) return;
            if (missingFilter && missing.Count == 0)
            {
                // Nothing left to show under the filter (all removed): back to the full list, with what the search box says now.
                _missingFilter = false;
                RefreshRules();
            }
            MissingFilterChip.Visibility = missing.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            MissingFilterChipText.Text = $"{Strings.T("ProgramMissing")} {missing.Count}";
            MissingFilterChip.ToolTip = Strings.T("ProgramMissingFilterTip");
            MissingFilterChip.BorderBrush = _missingFilter ? (Brush)FindResource("BadgeWarnFgBrush") : System.Windows.Media.Brushes.Transparent;
            if (newFilter && newCount == 0)
            {
                _newFilter = false;
                RefreshRules();
            }
            NewFilterChip.Visibility = newCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            NewFilterChipText.Text = $"{Strings.T("RulesNewChip")} {newCount}";
            NewFilterChip.ToolTip = Strings.T("RulesNewChipTip");
            NewFilterChip.BorderBrush = _newFilter ? (Brush)FindResource("AccentBrush") : System.Windows.Media.Brushes.Transparent;

            if (idleFilter && idle.Count == 0)
            {
                _idleFilter = false;
                RefreshRules();
            }
            IdleFilterChip.Visibility = idle.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            IdleFilterChipText.Text = $"{Strings.T("RulesIdleChip")} {idle.Count}";
            IdleFilterChip.ToolTip = Strings.T("RulesIdleChipTip");
            IdleFilterChip.BorderBrush = _idleFilter ? (Brush)FindResource("SubTextBrush") : System.Windows.Media.Brushes.Transparent;

            // The new rows replace the old ones: keep the selected app selected (Ctrl+C copies it).
            var selectedPath = ((AllowedGrid.SelectedItem ?? BlockedGrid.SelectedItem) as AppRuleRow)?.AppPath;
            BlockedGrid.ItemsSource = blockedRows;
            AllowedGrid.ItemsSource = allowedRows;
            if (selectedPath != null)
            {
                bool Same(AppRuleRow r) => string.Equals(r.AppPath, selectedPath, StringComparison.OrdinalIgnoreCase);
                if (allowedRows.FirstOrDefault(Same) is { } a) AllowedGrid.SelectedItem = a;
                else if (blockedRows.FirstOrDefault(Same) is { } b) BlockedGrid.SelectedItem = b;
            }
            UpdateExpanderHeaders();
            ResolvePublishers(allowedRows.Concat(blockedRows).Where(r => r.Publisher == null).ToList(), gen);

            if (CountryFilterChip != null && CountryFilterChipText != null)
            {
                if (!string.IsNullOrEmpty(countryFilter))
                {
                    CountryFilterChip.Visibility = Visibility.Visible;
                    CountryFilterChipText.Text = countryFilter.ToUpperInvariant();
                    CountryFilterChip.ToolTip = string.Format(Strings.T("CountryFilterActive"), countryFilter.ToUpperInvariant()) + " · " + Strings.T("ClearCountryFilterHint");
                }
                else
                {
                    CountryFilterChip.Visibility = Visibility.Collapsed;
                }
            }

            int matchCount = blockedRows.Count + allowedRows.Count;
            if (string.IsNullOrWhiteSpace(filter) && string.IsNullOrEmpty(countryFilter))
            {
                if (SearchMatchBadge != null) SearchMatchBadge.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (SearchMatchBadge != null && SearchMatchText != null)
                {
                    SearchMatchBadge.Visibility = Visibility.Visible;
                    SearchMatchText.Text = matchCount == 1
                        ? string.Format(Strings.T("SearchMatchSingle"), matchCount)
                        : string.Format(Strings.T("SearchMatchPlural"), matchCount);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ExecuteRefreshRulesAsync error: {ex}");
        }
        finally
        {
            if (gen == _refreshGeneration)
            {
                if (RulesLoadingBar != null) RulesLoadingBar.Visibility = Visibility.Collapsed;
                if (RulesLoadingOverlay != null) RulesLoadingOverlay.Visibility = Visibility.Collapsed;
                // Nothing to list: one calm sentence instead of two empty groups.
                var search = string.IsNullOrWhiteSpace(filter) ? _countryFilter?.ToUpperInvariant() : filter.Trim();
                var none = AllowedGrid.Items.Count + BlockedGrid.Items.Count == 0 && (_all.Count == 0 || !string.IsNullOrEmpty(search));
                RulesEmptyMsg.Text = _all.Count == 0 ? Strings.T("RulesEmpty") : Strings.T("RulesNoMatch", search ?? "");
                RulesEmptyState.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
                if (AllowedSectionBorder != null) AllowedSectionBorder.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
                if (BlockedSectionBorder != null) BlockedSectionBorder.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
                if (AllowedExpander != null) AllowedExpander.IsExpanded = App.Settings.AllowedRulesExpanded;
                if (BlockedExpander != null) BlockedExpander.IsExpanded = App.Settings.BlockedRulesExpanded;
                UpdateExpanderRowHeights();
            }
        }
    }

    private void UpdateExpanderHeaders()
    {
        var allowed = _all.Count(r => r.Verdict == Verdict.Allow);
        var blocked = _all.Count(r => r.Verdict == Verdict.Block);
        if (AllowedExpander != null)
            AllowedExpander.Header = $"{Strings.T("Allowed")} ({allowed})";
        if (BlockedExpander != null)
            BlockedExpander.Header = $"{Strings.T("Blocked")} ({blocked})";
        RuleCountsText.Text = RuleCountsLine(allowed, blocked);
        UpdateFooter();
    }

    /// <summary>
    /// Fills in the publisher of rules that have no stored signer yet. The check hashes the
    /// whole file, so it runs in the background, one file after the other.
    /// </summary>
    private void ResolvePublishers(List<AppRuleRow> rows, int gen)
    {
        if (rows.Count == 0) return;
        _ = Task.Run(() =>
        {
            foreach (var row in rows)
            {
                if (gen != _refreshGeneration) return;
                if (AppIdentity.TryGetSignature(row.AppPath) is { Signed: true, Publisher: { Length: > 0 } publisher })
                    Dispatcher.BeginInvoke(() => row.Publisher = publisher);
            }
        });
    }

    private string _shieldTone = "Allow";

    /// <summary>Protection state as shown by the shield: Allow (enforced), Warn (starting or simulated) or Block (off).</summary>
    internal string ShieldTone => _shieldTone;
    internal bool IsEnablingProtection => _isEnabling;

    /// <summary>Footer on every tab: protection state as on the start card, plus the rule count.</summary>
    private void UpdateFooter()
    {
        if (FooterStatusText == null) return;
        var text = MasterLabel.Text;
        if (_svc.OwnedByAnotherHost) text += " · " + Strings.T("StatusServiceOwned");
        else if (_svc.IsMasterOn && !_isEnabling && !_svc.Wfp.IsRealBlock) text += " · " + Strings.T("FooterSimulated");
        text += " · " + Strings.T(_all.Count == 1 ? "FooterRuleOne" : "FooterRuleMany", _all.Count);
        FooterStatusText.Text = text;
        FooterStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, $"Badge{_shieldTone}FgBrush");
    }

    internal static string RuleCountsLine(int allowed, int blocked) =>
        string.Format(Strings.T(allowed == 1 ? "HomeAllowedOne" : "HomeAllowedMany"), allowed) + " · " +
        string.Format(Strings.T("HomeBlockedCount"), blocked);

    private void RememberLastRemote(ConnectionEvent ev, bool isBlocked = false)
    {
        if (string.IsNullOrWhiteSpace(ev.RemoteAddress) ||
            !System.Net.IPAddress.TryParse(ev.RemoteAddress, out _))
            return;

        try
        {
            var normKey = AppRule.Normalize(ev.AppPath);
            var newGeo = GeoCountry.Lookup(ev.RemoteAddress);

            // Prioritize public external country IPs: do not overwrite a known country IP with a local/private IP
            if (_lastRemoteByApp.TryGetValue(normKey, out var existingIp))
            {
                var existingGeo = GeoCountry.Lookup(existingIp);
                if (existingGeo.HasCountry && !newGeo.HasCountry)
                {
                    ProcessTrafficTracker.Instance.RecordActivity(ev.AppPath, ev.RemoteAddress, ev.RemotePort, isBlocked);
                    return;
                }
            }

            _lastRemoteByApp[normKey] = ev.RemoteAddress;
        }
        catch
        {
            _lastRemoteByApp[ev.AppPath] = ev.RemoteAddress;
        }

        ProcessTrafficTracker.Instance.RecordActivity(ev.AppPath, ev.RemoteAddress, ev.RemotePort, isBlocked);
        var resolvedGeo = GeoCountry.Lookup(ev.RemoteAddress);
        if (resolvedGeo.HasCountry && !string.IsNullOrEmpty(resolvedGeo.Iso2))
        {
            var appKey = CountryKey(ev.AppPath);
            if (!_recentCountriesByApp.TryGetValue(appKey, out var cList))
            {
                cList = new List<string>();
                _recentCountriesByApp[appKey] = cList;
            }
            cList.RemoveAll(c => string.Equals(c, resolvedGeo.Iso2, StringComparison.OrdinalIgnoreCase));
            cList.Insert(0, resolvedGeo.Iso2);
            if (cList.Count > 3) cList.RemoveRange(3, cList.Count - 3);

            UpdateRowGeoIfMatching(AllowedGrid, ev.AppPath, resolvedGeo, cList);
            UpdateRowGeoIfMatching(BlockedGrid, ev.AppPath, resolvedGeo, cList);
        }
        else if (resolvedGeo.HasCountry)
        {
            UpdateRowGeoIfMatching(AllowedGrid, ev.AppPath, resolvedGeo, null);
            UpdateRowGeoIfMatching(BlockedGrid, ev.AppPath, resolvedGeo, null);
        }
    }

    /// <summary>Recent countries per program, not per path: a Store app's rule keeps its old version folder while it connects from the new one.</summary>
    private static string CountryKey(string path) => LogStats.ProgramKey(AppRule.Normalize(path));

    private static void UpdateRowGeoIfMatching(System.Windows.Controls.DataGrid? grid, string appPath, GeoResult geo, IReadOnlyList<string>? recent)
    {
        if (grid?.ItemsSource is IEnumerable<AppRuleRow> rows)
        {
            // The program's own row first; another program of the same package (its rule kept the old version folder) only without it.
            var norm = AppRule.Normalize(appPath);
            var key = LogStats.ProgramKey(norm);
            // The second pass (for every event of a program without a row) only where a key differs from the path.
            var row = rows.FirstOrDefault(r => string.Equals(AppRule.Normalize(r.AppPath), norm, StringComparison.OrdinalIgnoreCase))
                ?? (key != norm ? rows.FirstOrDefault(r => string.Equals(CountryKey(r.AppPath), key, StringComparison.OrdinalIgnoreCase)) : null);
            row?.UpdateGeo(geo, recent);
        }
    }

    private static AppRuleRow ToRow(AppRule rule, Dictionary<string, string> last, Dictionary<string, List<string>> recentCountries, string? countryFilter,
        Dictionary<string, DateTime> lastSeen, HashSet<string> missing)
    {
        // Only this program's own log entries: another program with the same file name says nothing about it.
        last.TryGetValue(LogStats.ProgramKey(rule.AppPath), out var ip);

        var geo = GeoCountry.Lookup(ip);
        if (!geo.HasCountry)
        {
            // If stored IP is local or unknown, check if live activity has a public internet destination
            var activity = ProcessTrafficTracker.Instance.GetActivity(rule.AppPath, rule.Verdict);
            var liveEp = activity.LastEndpoint ?? activity.LastBlockedEndpoint;
            if (!string.IsNullOrEmpty(liveEp))
            {
                var liveIp = NetworkEndpoint.ExtractAddress(liveEp);
                var liveGeo = GeoCountry.Lookup(liveIp);
                if (liveGeo.HasCountry)
                {
                    geo = liveGeo;
                }
            }
        }

        recentCountries.TryGetValue(CountryKey(rule.AppPath), out var recentList);
        var isFilterActive = !string.IsNullOrEmpty(countryFilter) &&
            ((geo.HasCountry && string.Equals(countryFilter, geo.Iso2, StringComparison.OrdinalIgnoreCase)) ||
             (recentList != null && recentList.Any(c => string.Equals(c, countryFilter, StringComparison.OrdinalIgnoreCase))));

        var row = new AppRuleRow
        {
            Rule = rule,
            Geo = geo,
            IsCountryFilterActive = isFilterActive,
            IsMissing = missing.Contains(rule.AppPath),
            Publisher = rule.LastKnownSigner,
            LastLoggedUtc = lastSeen.TryGetValue(LogStats.ProgramKey(rule.AppPath), out var seen) ? seen : null,
            RecentCountries = recentList != null ? recentList.ToArray() : (geo.HasCountry && !string.IsNullOrEmpty(geo.Iso2) ? [geo.Iso2] : null)
        };
        row.UpdateActivity(ProcessTrafficTracker.Instance);
        return row;
    }

    private void InvalidateAllTooltips()
    {
        if (AllowedGrid?.ItemsSource is IEnumerable<AppRuleRow> allowed)
            foreach (var r in allowed) r.InvalidateTooltip();
        if (BlockedGrid?.ItemsSource is IEnumerable<AppRuleRow> blocked)
            foreach (var r in blocked) r.InvalidateTooltip();
    }

    private bool CanDispatchActivityUpdate =>
        _isWindowForeground && _currentTabOrdinal == (int)MainTab.Firewall;

    private bool IsActivityGridVisible =>
        IsVisible && WindowState != WindowState.Minimized && CurrentTab == MainTab.Firewall;

    private bool IsFirewallTelemetryVisible =>
        IsActivityGridVisible && !RenderStabilityManager.Instance.IsRenderPaused;

    internal void OnActivityUpdated()
    {
        if (!Dispatcher.CheckAccess())
        {
            if (!CanDispatchActivityUpdate) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (IsActivityGridVisible) OnActivityUpdated();
            });
            return;
        }

        if (!IsActivityGridVisible) return;

        // The service tick removes them within 30 s; the visible list drops them at once.
        var now = DateTime.UtcNow;
        if (_all.Any(r => r.IsExpired(now)))
        {
            _svc.RemoveExpiredRules();
            RefreshRules(SearchBox.Text);
        }

        if (AllowedGrid.ItemsSource is IEnumerable<AppRuleRow> allowedRows)
        {
            foreach (var row in allowedRows)
            {
                row.UpdateActivity(ProcessTrafficTracker.Instance);
            }
        }

        if (BlockedGrid.ItemsSource is IEnumerable<AppRuleRow> blockedRows)
        {
            foreach (var row in blockedRows)
            {
                row.UpdateActivity(ProcessTrafficTracker.Instance);
            }
        }
    }

    private void OnAppIconChanged(string appPath)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnAppIconChanged(appPath));
            return;
        }

        if (AllowedGrid.ItemsSource is IEnumerable<AppRuleRow> allowedRows)
        {
            foreach (var row in allowedRows)
            {
                if (string.Equals(row.AppPath, appPath, StringComparison.OrdinalIgnoreCase))
                {
                    row.RefreshIcon();
                }
            }
        }

        if (BlockedGrid.ItemsSource is IEnumerable<AppRuleRow> blockedRows)
        {
            foreach (var row in blockedRows)
            {
                if (string.Equals(row.AppPath, appPath, StringComparison.OrdinalIgnoreCase))
                {
                    row.RefreshIcon();
                }
            }
        }
    }

    private static readonly object RemoteCacheLock = new();
    private static IReadOnlyList<ConnectionLogEntry>? _remoteCacheSource;
    private static Dictionary<string, string> _remoteCacheMap = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, DateTime> _remoteCacheSeen = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Last remote address and last log time per program (<see cref="LogStats.ProgramKey"/>). Every search keystroke
    /// rebuilds the list, so the walk over the whole log is only redone when the reader hands out a new snapshot.
    /// </summary>
    private static Dictionary<string, string> LastRemoteByApp(Dictionary<string, DateTime> lastSeen)
    {
        IReadOnlyList<ConnectionLogEntry> entries;
        try { entries = ConnectionLogReader.Refresh(); }
        catch { return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
        lock (RemoteCacheLock)
        {
            if (!ReferenceEquals(entries, _remoteCacheSource))
            {
                var seen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                _remoteCacheMap = BuildLastRemote(entries, seen);
                _remoteCacheSeen = seen;
                _remoteCacheSource = entries;
            }
            foreach (var kv in _remoteCacheSeen) lastSeen[kv.Key] = kv.Value;
            return new Dictionary<string, string>(_remoteCacheMap, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static Dictionary<string, string> BuildLastRemote(IReadOnlyList<ConnectionLogEntry> entries, Dictionary<string, DateTime> lastSeen)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            ConnectionLogGeo.Resolve(entries);

            foreach (var entry in entries)
            {
                try
                {
                    if (string.IsNullOrEmpty(entry.AppPath)) continue;
                    // The log writes local time; a Store app's rule keeps an older versioned path.
                    var key = LogStats.ProgramKey(entry.AppPath);
                    var utc = entry.Timestamp.ToUniversalTime();
                    if (!lastSeen.TryGetValue(key, out var seen) || utc > seen) lastSeen[key] = utc;
                    if (string.IsNullOrEmpty(entry.RemoteAddress)) continue;

                    var newGeo = entry.Geo.HasCountry ? entry.Geo : GeoCountry.Lookup(entry.RemoteAddress);
                    if (map.TryGetValue(key, out var existingIp))
                    {
                        var existingGeo = GeoCountry.Lookup(existingIp);
                        if (existingGeo.HasCountry && !newGeo.HasCountry)
                            continue;
                    }

                    map[key] = entry.RemoteAddress;
                }
                catch { }
            }
        }
        catch { }
        return map;
    }

    /// <summary>
    /// The saved allow rules are re-created before the default-deny starts, which takes
    /// a few seconds with a large rule set: the enable runs in the background while the
    /// UI shows the enabling state, then <paramref name="onDone"/> runs on the UI thread.
    /// </summary>
    private void EnableInBackground(FirewallMode mode, Action<bool> onDone)
    {
        _isEnabling = true;
        UpdateStatus();
        Task.Run(() =>
        {
            var ok = false;
            try
            {
                ok = _svc.Enable(mode);
            }
            catch (Exception ex)
            {
                App.LogError("Enable", ex);
            }
            finally
            {
                _isEnabling = false;
            }
            Dispatcher.BeginInvoke(() =>
            {
                onDone(ok);
                // A backup restored while protection was starting brought another mode: that step was left to this end.
                var wanted = App.Settings.FirewallMode;
                if (ok && !_closed && !_isEnabling && !_disabling && _svc.IsMasterOn && wanted != FirewallMode.Disabled && _svc.Mode != wanted)
                    _ = RunRuleWorkAsync("SetMode", () => _svc.SetMode(wanted));
            });
        });
    }

    /// <summary>
    /// Retries the takeover while the Windows service owns the engine; the service steps aside once it sees this window.
    /// No attempt limit: giving up would leave the window saying "protected by the service" while nobody enforces anything.
    /// </summary>
    private void StartOwnershipRetry()
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));

                // After Closed the engine is released for good: taking it now would leave a default-deny nobody owns.
                if (_closed || !App.Settings.FirewallEnabled || _svc.IsEnabled) return;
                // The owner (the service) may withdraw allows meanwhile (signer check): the list shows its rules, not an old copy.
                if (_svc.Store.ReloadIfChanged()) _ = Dispatcher.BeginInvoke(() => RefreshRules(SearchBox.Text));
                bool enabled;
                _retryEnabling = true;
                try { enabled = _svc.Enable(App.Settings.FirewallMode); }
                finally { _retryEnabling = false; }
                if (enabled)
                {
                    _ = Dispatcher.BeginInvoke(() =>
                    {
                        RefreshRules();
                        UpdateStatus();
                    });
                    return;
                }
            }
        });
    }

    /// <summary>Index of each mode in the mode selector, kept apart from the enum values.</summary>
    private const int ModeIndexAsk = 0;
    private const int ModeIndexBlockAll = 1;
    private const int ModeIndexKillswitch = 2;

    private static FirewallMode ModeFromIndex(int index) => index switch
    {
        ModeIndexBlockAll => FirewallMode.BlockAll,
        ModeIndexKillswitch => FirewallMode.Killswitch,
        _ => FirewallMode.Ask
    };

    private static int IndexFromMode(FirewallMode mode) => mode switch
    {
        FirewallMode.BlockAll => ModeIndexBlockAll,
        FirewallMode.Killswitch => ModeIndexKillswitch,
        _ => ModeIndexAsk
    };

    /// <summary>
    /// Warns the user when the firewall policy could not be restored the last time
    /// GimboWall closed. Without this warning the host can stay without connectivity
    /// and the cause is not obvious.
    /// </summary>
    internal void WarnAboutFailedPolicyRestore()
    {
        if (!App.Settings.PolicyRestoreFailed) return;

        App.Settings.PolicyRestoreFailed = false;
        App.Settings.Save();

        ConfirmDialog.Show(
            // A start in the tray never showed this window, and an unshown window cannot own a dialog.
            IsLoaded ? this : null,
            Strings.T("ProtectionRestoreFailedTitle"),
            Strings.T("ProtectionRestoreFailedDesc"),
            Strings.T("Ok"),
            string.Empty,
            ConfirmIconType.Warning);
    }

    private void UpdateStatus()
    {
        _updatingStatus = true;
        try
        {
            if (_isEnabling)
            {
                MasterToggle.IsChecked = true;
                MasterToggle.IsEnabled = false;
                MasterLabel.Text = Strings.T("HomeProtectionStarting");
                SetShieldTone("Warn");
                ModeBox.IsEnabled = false;
                _trafficWidget?.SetFirewallState(true, App.Settings.FirewallMode);
                StatusText.Text = Strings.T("StatusEnabling");
                _tray?.UpdateState();
                return;
            }

            MasterToggle.IsEnabled = !_rulesBusy;

            if (_svc.OwnedByAnotherHost)
            {
                // The Windows service owns the engine, this instance must not touch the firewall.
                MasterToggle.IsChecked = false;
                MasterToggle.IsEnabled = false;
                MasterLabel.Text = Strings.T("HomeProtected");
                SetShieldTone("Allow");
                ModeBox.IsEnabled = false;
                // The service does enforce the policy, so the traffic surfaces must report
                // protection as active: traffic keeps flowing and speeds are real.
                _trafficWidget?.SetFirewallState(true, _svc.Mode);
                // Also the case for a portable copy in another folder, which the service never hands the engine to.
                StatusText.Text = Strings.T("StatusServiceProtects");
                _tray?.UpdateState();
                return;
            }

            var on = _svc.IsMasterOn && !_disabling;
            MasterToggle.IsChecked = on;
            var real = _svc.Wfp.IsRealBlock;
            MasterLabel.Text = Strings.T(on ? "HomeProtected" : "HomeProtectionOff");
            SetShieldTone(!on ? "Block" : real ? "Allow" : "Warn");
            ModeBox.IsEnabled = on && !_rulesBusy;
            _trafficWidget?.SetFirewallState(on, _svc.Mode);
            // The title and the mode box already say it all, the line below only reports a simulated filter.
            if (!on || real) StatusText.Text = string.Empty;
            else
            {
                var statusKey = _svc.Mode switch
                {
                    FirewallMode.BlockAll => "StatusEnabledBlock",
                    FirewallMode.Killswitch => "StatusEnabledKillswitch",
                    _ => "StatusEnabledAsk"
                };
                StatusText.Text = $"{Strings.T(statusKey)} ({Strings.T("FooterSimulated")})";
            }
            _tray?.UpdateState();
        }
        finally
        {
            _updatingStatus = false;
            UpdateFooter();
            UpdateTaskbarBadge();
        }
    }

    /// <summary>
    /// A dot on the taskbar button while protection is off (Block) or starting or only simulated (Warn), in the
    /// shield's colors; nothing while protected. The thumbnail tooltip names the state.
    /// </summary>
    private void UpdateTaskbarBadge()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(UpdateTaskbarBadge); return; }
        var show = _shieldTone is "Block" or "Warn";
        if (!show && TaskbarItemInfo == null) return;
        TaskbarItemInfo ??= new System.Windows.Shell.TaskbarItemInfo();
        TaskbarItemInfo.Overlay = show && TryFindResource($"Badge{_shieldTone}FgBrush") is Brush fill ? TaskbarBadge(fill) : null;
        TaskbarItemInfo.Description = show
            ? string.Join(" · ", new[] { MasterLabel.Text, StatusText.Text }.Where(s => !string.IsNullOrWhiteSpace(s)))
            : "";
    }

    /// <summary>A filled circle with a white "!", drawn at 32 px; Windows scales it to the badge size.</summary>
    internal static ImageSource TaskbarBadge(Brush fill)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawEllipse(fill, null, new System.Windows.Point(16, 16), 15.5, 15.5);
            dc.DrawRoundedRectangle(System.Windows.Media.Brushes.White, null, new Rect(13.75, 6, 4.5, 13.5), 2.25, 2.25);
            dc.DrawEllipse(System.Windows.Media.Brushes.White, null, new System.Windows.Point(16, 24.25), 2.6, 2.6);
        }
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Settings back to their defaults through the restore path (safety backup first, then applied live). Rules,
    /// language, mode, the Windows service switches and the backup folder stay: a reset never changes protection.
    /// </summary>
    public async Task<bool> ResetSettingsAsync()
    {
        if (await RestoreAfterBackupAsync(() => new BackupDocument
            {
                Payload = new BackupPayload { Rules = null, Settings = AppSettings.DefaultsKeeping(App.Settings) }
            }, restoreRules: false, restoreSettings: true) == false) return false;
        // A pause and the quiet mode are not in a backup, but a reset promises prompts and notices as by default.
        App.Settings.PausePromptsToo = false;
        App.Settings.Save();
        FloatingAlertsController.Resume();
        return true;
    }

    /// <summary>Colors the state shield with the theme's badge pair: Allow, Warn or Block.</summary>
    private void SetShieldTone(string tone)
    {
        _shieldTone = tone;
        _trafficWidget?.SetShieldTone(tone);
        StatusShield.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, $"Badge{tone}FgBrush");
        StatusShieldTile.SetResourceReference(Border.BackgroundProperty, $"Badge{tone}BgBrush");
    }

    internal void OnNetworkSpeedUpdated(NetworkSpeedSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            if (!CanDispatchActivityUpdate || RenderStabilityManager.Instance.IsRenderPaused) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (IsFirewallTelemetryVisible)
                    UpdateFirewallTelemetry(snapshot);
            });
            return;
        }

        if (!IsFirewallTelemetryVisible) return;
        UpdateFirewallTelemetry(snapshot);
    }

    private void OnRenderPausedChanged(bool paused)
    {
        if (paused) return;

        if (IsFirewallTelemetryVisible)
        {
            UpdateFirewallTelemetry();
            OnActivityUpdated();
        }
    }

    private void OnSoftwareFallbackActivated()
    {
        if (HeroShadowBackdrop != null)
        {
            HeroShadowBackdrop.Effect = null;
        }
    }

    private void UpdateStatusDotState()
    {
        if (IsVisible && WindowState != WindowState.Minimized && !RenderStabilityManager.Instance.IsRenderPaused &&
            CurrentTab == MainTab.Firewall)
        {
            UpdateFirewallTelemetry();
            OnActivityUpdated();
        }
    }

    private void UpdateFirewallTelemetry(NetworkSpeedSnapshot? snapshot = null)
    {
        snapshot ??= NetworkSpeedService.Instance.CurrentSnapshot;
        var history = NetworkSpeedService.Instance.GetHistory(_firewallTimeWindowSeconds);

        FirewallDownSpeedText.Text = NetworkSpeedService.FormatSpeed(snapshot.DownloadBps);
        FirewallUpSpeedText.Text = NetworkSpeedService.FormatSpeed(snapshot.UploadBps);

        if (!_isFirewallChartPaused)
        {
            FirewallTrafficGraph?.UpdateData(history, snapshot);
        }

        UpdateFirewallScaleText();
    }

    private void OnPreferredAdapterChanged(string _)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnPreferredAdapterChanged(_));
            return;
        }

        var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
        FirewallTrafficGraph?.Reset(snapshot);
        UpdateFirewallTelemetry(snapshot);
    }

    private void UpdateFirewallScaleText()
    {
        double scale = FirewallTrafficGraph?.CurrentMaxScale ?? 0;
        string formatted = NetworkSpeedService.FormatSpeed(scale);
        FirewallPeakRateText.Text = $"▲ {Strings.T("ChartScaleLabel", formatted)}";
    }

    private void FirewallTimeWindow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton btn && int.TryParse(btn.Tag?.ToString(), out int seconds))
        {
            _firewallTimeWindowSeconds = seconds;
            FirewallChartTitleText.Text = $"{Strings.T("TrafficTelemetryTitle")} ({TrafficMonitorView.RangeLabel(seconds)})";
            var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
            var history = NetworkSpeedService.Instance.GetHistory(_firewallTimeWindowSeconds);
            FirewallTrafficGraph?.SwitchTimeframe(seconds, history, snapshot);
            UpdateFirewallScaleText();
        }
    }

    public void ToggleFirewallPause()
    {
        FirewallPauseChartBtn_Click(FirewallPauseChartBtn, new RoutedEventArgs());
    }

    private void FirewallPauseChartBtn_Click(object sender, RoutedEventArgs e)
    {
        _isFirewallChartPaused = !_isFirewallChartPaused;
        if (FirewallTrafficGraph != null)
        {
            FirewallTrafficGraph.IsPaused = _isFirewallChartPaused;
        }

        FirewallPauseBtnIcon.Data = _isFirewallChartPaused ? PlayGeometry : PauseGeometry;
        FirewallPauseBtnIcon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, _isFirewallChartPaused ? "AccentBrush" : "SubTextBrush");
        FirewallPauseChartBtn.ToolTip = _isFirewallChartPaused ? Strings.T("ChartResumeTooltip") : Strings.T("ChartPauseTooltip");
    }

    private void FirewallThroughputPill_Click(object sender, MouseButtonEventArgs e)
    {
        TopBandwidthFlyout.Toggle(FirewallThroughputPill);
    }

    private async void MasterToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || _updatingStatus || _isEnabling) return;
        // The switch is greyed out meanwhile, but "Turn protection on" in Notifications sets it from code: an enable next to a
        // restore or cleanup could lay allow rules for programs that are just being removed.
        if (_rulesBusy)
        {
            UpdateStatus();
            return;
        }
        if (_svc.OwnedByAnotherHost)
        {
            // Another host owns the engine, the toggle is not actionable here.
            UpdateStatus();
            return;
        }
        if (MasterToggle.IsChecked == true)
        {
            EnableInBackground(App.Settings.FirewallMode, ok =>
            {
                // Only a successful enable is reported and persisted as the intent the
                // next start enables from; on failure the toggle falls back to off.
                if (ok)
                {
                    App.Settings.FirewallEnabled = true;
                    App.Settings.Save();
                    _notifications.PurgeObsoleteProtectionOffNotifications();
                    if (App.Settings.ToastProtectionEventsEnabled)
                    {
                        AppInfoToast.ShowToast(Strings.T("NotifProtectionOn"), Strings.T("NotifProtectionOnDesc"), appPath: null, ToastBadgeType.Success);
                    }
                }
                UpdateStatus();
            });
            return;
        }

        if (!await DisableInBackgroundAsync())
        {
            AppInfoToast.ShowToast(
                Strings.T("ProtectionRestoreFailedTitle"),
                Strings.T("ProtectionRestoreFailedDesc"),
                appPath: null,
                ToastBadgeType.Danger,
                bypassPause: true);
        }
        _notifications.Add(AppNotificationKind.ProtectionOff);
        if (App.Settings.ToastProtectionEventsEnabled)
        {
            AppInfoToast.ShowToast(Strings.T("NotifProtectionOffTitle"), Strings.T("NotifProtectionOffDesc"), appPath: null, ToastBadgeType.Warning);
        }
        App.Settings.FirewallEnabled = _svc.IsMasterOn;
        App.Settings.Save();
        UpdateStatus();
    }

    private bool _disabling;

    /// <summary>Off the UI thread like the enable: netsh and one COM call per rule would freeze the window for seconds.
    /// The status reads off at once: the engine reports off only when the disable has left the queue of rule work. False when it failed.</summary>
    private async Task<bool> DisableInBackgroundAsync()
    {
        _disabling = true;
        try
        {
            var restored = true;
            return await RunRuleWorkAsync("Disable", () => restored = _svc.Disable()) && restored;
        }
        finally
        {
            _disabling = false;
            UpdateStatus();
        }
    }

    private async void ModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (_rulesBusy)
        {
            // The tray menu can still pick a mode while a rewrite runs: two in flight could finish out of order.
            _loading = true;
            ModeBox.SelectedIndex = IndexFromMode(App.Settings.FirewallMode);
            _loading = false;
            return;
        }
        var m = ModeFromIndex(ModeBox.SelectedIndex);
        // The chosen mode is stored even when the protection is off, so it is still
        // there when the protection is turned back on.
        App.Settings.FirewallMode = m;
        App.Settings.Save();
        if (_svc.IsMasterOn)
        {
            await RunRuleWorkAsync("SetMode", () => _svc.SetMode(m));
        }
        UpdateStatus();
    }

    private void RulesColumnHeader_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement header || header.Tag is not string sortBy)
            return;

        if (_sortBy == sortBy)
            _sortAsc = !_sortAsc;
        else
        {
            _sortBy = sortBy;
            _sortAsc = true;
        }

        UpdateColumnHeaders();
        RefreshRules(SearchBox.Text);
        e.Handled = true;
    }

    private void UpdateColumnHeaders()
    {
        var progHdr = Strings.T("Program") + (_sortBy == "DisplayName" ? (_sortAsc ? " ▾" : " ▴") : "");
        var dirHdr = Strings.T("Direction") + (_sortBy == "Direction" ? (_sortAsc ? " ▾" : " ▴") : "");
        var countryHdr = Strings.T("Country") + (_sortBy == "Country" ? (_sortAsc ? " ▾" : " ▴") : "");
        var activityHdr = Strings.T("ActivityHeader") + (_sortBy == "LastActive" ? (_sortAsc ? " ▾" : " ▴") : "");

        ActivityHeaderText.Text = activityHdr;
        ProgramHeaderText.Text = progHdr;
        CountryHeaderText.Text = countryHdr;
        DirectionHeaderText.Text = dirHdr;
        if (AllowColState != null) AllowColState.Header = Strings.T("State");
        if (BlockColState != null) BlockColState.Header = Strings.T("State");

        if (StateHeaderBorder != null)
        {
            StateHeaderBorder.ToolTip = Strings.T("SearchRulesTooltip");
            AutomationProperties.SetName(StateHeaderBorder, Strings.T("State"));
        }

        if (SearchClearBtn != null)
        {
            SearchClearBtn.ToolTip = Strings.T("CloseSearchTooltip");
        }

        if (SearchIconBtn != null)
        {
            SearchIconBtn.ToolTip = Strings.T("RecentSearchesTooltip");
        }

        if (ActivityHeaderBorder != null)
        {
            ActivityHeaderBorder.ToolTip = Strings.T("ActivitySortTooltip");
        }

        AllowColActivity.Header = activityHdr;
        AllowColProg.Header = progHdr;
        AllowColCountry.Header = countryHdr;
        AllowColDir.Header = dirHdr;

        BlockColActivity.Header = activityHdr;
        BlockColProg.Header = progHdr;
        BlockColCountry.Header = countryHdr;
        BlockColDir.Header = dirHdr;
    }

    private static void ExecuteSearchOnline(AppRule r)
    {
        var exeName = Path.GetFileName(r.AppPath);
        var displayName = !string.IsNullOrWhiteSpace(r.DisplayName) ? r.DisplayName.Trim() : Path.GetFileNameWithoutExtension(r.AppPath);
        string query;
        if (string.Equals(exeName, displayName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetFileNameWithoutExtension(exeName), displayName, StringComparison.OrdinalIgnoreCase))
        {
            query = $"{exeName} {Path.GetFileNameWithoutExtension(exeName)}";
        }
        else
        {
            query = $"{exeName} {displayName}";
        }

        ShellOpen.Url($"https://www.google.com/search?q={Uri.EscapeDataString(query)}");
    }

    private void OpenEditRule(AppRule rule, GeoResult? geo = null)
    {
        // Live activity instead of scanning the whole log on the UI thread.
        geo ??= ProcessTrafficTracker.Instance.GetGeo(rule.AppPath);

        _recentCountriesByApp.TryGetValue(CountryKey(rule.AppPath), out var recentList);
        var initialList = recentList != null ? recentList.ToArray() : (geo is { HasCountry: true, Iso2: { } iso } ? [iso] : null);
        var dlg = new EditRuleDialog(rule, geo, initialList) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            // The rule may have been revoked, expired or answered by a prompt while the dialog was
            // open: the dialog's verdicts are stale then (a 1-hour allow would become permanent).
            // Otherwise its expiry and undecided directions are kept.
            if (_svc.Store.TryGet(rule.AppPath, out var cur) && !ChangedSinceOpened(rule, cur))
            {
                // Only a direction the dialog changed counts: an old block on Defender may stay as it is.
                if ((dlg.InboundVerdict != cur.EffectiveInboundVerdict && !VerdictTakes(rule.AppPath, dlg.InboundVerdict))
                    || (dlg.OutboundVerdict != cur.EffectiveOutboundVerdict && !VerdictTakes(rule.AppPath, dlg.OutboundVerdict)))
                {
                    RefreshRules(SearchBox.Text);
                    return;
                }
                var (inUndecided, outUndecided) = UndecidedAfterEdit(cur, dlg.InboundVerdict, dlg.OutboundVerdict);
                _svc.UpdateRule(rule.AppPath, dlg.InboundVerdict, dlg.OutboundVerdict, expiresUtc: ExpiryAfterEdit(cur, dlg.InboundVerdict, dlg.OutboundVerdict),
                    inboundUndecided: inUndecided, outboundUndecided: outUndecided);
            }
            else
            {
                ShowCopyFeedback(Strings.T("EditRuleChangedMeanwhile"));
            }
            RefreshRules(SearchBox.Text);
        }
        else if (dlg.ShowConnectionsRequested)
        {
            ShowConnectionsFor(rule.AppPath);
        }
    }

    /// <summary>
    /// A direction nobody decided yet (it asks on its first attempt) stays undecided when the
    /// edit dialog leaves it at its effective verdict. Legacy both-way rules never ask.
    /// </summary>
    internal static (bool Inbound, bool Outbound) UndecidedAfterEdit(AppRule cur, Verdict inbound, Verdict outbound) =>
        (cur.InboundVerdict == null && cur.Direction != Direction.Both && inbound == cur.EffectiveInboundVerdict,
         cur.OutboundVerdict == null && cur.Direction != Direction.Both && outbound == cur.EffectiveOutboundVerdict);

    /// <summary>True when the stored rule's verdicts or expiry differ from the ones the edit dialog was opened with.</summary>
    internal static bool ChangedSinceOpened(AppRule opened, AppRule cur) =>
        cur.ExpiresUtc != opened.ExpiresUtc ||
        cur.InboundVerdict != opened.InboundVerdict || cur.OutboundVerdict != opened.OutboundVerdict ||
        cur.EffectiveInboundVerdict != opened.EffectiveInboundVerdict || cur.EffectiveOutboundVerdict != opened.EffectiveOutboundVerdict;

    /// <summary>The expiry of a temporary allow stays only while something is allowed: running out would undo a block.</summary>
    internal static DateTime? ExpiryAfterEdit(AppRule cur, Verdict inbound, Verdict outbound) =>
        inbound == Verdict.Allow || outbound == Verdict.Allow ? cur.ExpiresUtc : null;

    private void DirectionBadge_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement elem) return;
        var row = elem.Tag as AppRuleRow;
        var r = row?.Rule ?? elem.Tag as AppRule;
        if (r != null)
        {
            e.Handled = true;
            OpenEditRule(r, row?.Geo);
        }
    }

    /// <summary>The flag filters on a click but is no button: its double click opened the edit dialog on top, of the row the filter had moved there.</summary>
    internal static bool ActsOnItsOwn(DependencyObject d) => d is System.Windows.Controls.Primitives.ButtonBase or Controls.CountryFlagMark;

    private void RulesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // A fast double click on the toggle or a row button already acted twice; no edit dialog on top.
        for (var d = e.OriginalSource as DependencyObject; d != null && d != sender; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (ActsOnItsOwn(d)) return;

        if (sender is FrameworkElement elem)
        {
            var row = elem.DataContext as AppRuleRow;
            var r = row?.Rule ?? elem.DataContext as AppRule;
            if (r != null)
            {
                e.Handled = true;
                OpenEditRule(r, row?.Geo);
            }
        }
    }

    // Row the context menu opened on: a refresh while it is open can hand the recycled row another DataContext.
    private AppRuleRow? _menuRow;

    /// <summary>Row of a menu item (the one the menu opened on) or hover button (its DataContext), else the selected row.</summary>
    private AppRuleRow? RowFrom(object sender) =>
        (sender is MenuItem ? _menuRow : null)
        ?? (sender as FrameworkElement)?.DataContext as AppRuleRow
        ?? AllowedGrid.SelectedItem as AppRuleRow
        ?? BlockedGrid.SelectedItem as AppRuleRow;

    private void ContextEditRule_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row) OpenEditRule(row.Rule, row.Geo);
    }

    internal void ReportUnsafeStartupTaskRemoved()
    {
        App.Settings.RunAtStartup = false;
        App.Settings.Save();
        _notifications.Add(AppNotificationKind.StartupTaskRemoved);
    }

    private void RuleRowContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu) return;
        _menuRow = menu.DataContext as AppRuleRow;
        if (_menuRow?.Rule is not { } rule) return;
        T Item<T>(string name) where T : DependencyObject => (T)LogicalTreeHelper.FindLogicalNode(menu, name);
        void Show(string name, bool visible) => Item<UIElement>(name).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

        var timed = rule.ExpiresUtc != null;
        var canAllow = CanApply(rule.AppPath, Verdict.Allow);
        Show("CtxAllowItem", rule.Verdict != Verdict.Allow && canAllow);
        Show("CtxBlockItem", rule.Verdict == Verdict.Allow && CanApply(rule.AppPath, Verdict.Block));
        // A time limit on a permanent allow would turn it into one that runs out and is deleted.
        Show("CtxTempAllowItem", (rule.Verdict != Verdict.Allow || timed) && canAllow);
        Show("CtxTemp15Item", !timed);
        Show("CtxTemp60Item", !timed);
        Show("CtxTempMidnightItem", !timed);
        Show("CtxMakePermanentItem", timed);
        Show("CtxEndNowItem", timed);
        Show("CtxRemoveMissingItem", _menuRow.IsMissing);
        Item<MenuItem>("CtxCopyItem").InputGestureText = Strings.T("ShortcutCopy");
        Item<MenuItem>("CtxRemoveItem").InputGestureText = Strings.T("ShortcutDelete");
    }

    private void ContextVerdict_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row && sender is FrameworkElement { Tag: string verdict })
            SetVerdictFor(row.AppPath, verdict == "Allow");
    }

    /// <summary>The row's rule as it is now, or null (with a note) when it changed while the menu was open: a signer check
    /// may have withdrawn the allow, or it expired, and acting on the old row would bring it back.</summary>
    private AppRule? UnchangedRule(AppRule opened)
    {
        if (_svc.Store.TryGet(opened.AppPath, out var cur) && !ChangedSinceOpened(opened, cur)) return cur;
        ShowCopyFeedback(Strings.T("EditRuleChangedMeanwhile"));
        RefreshRules(SearchBox.Text);
        return null;
    }

    private void ContextTempAllow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item || RowFrom(sender)?.Rule is not { } opened || UnchangedRule(opened) is not { } r
            || !VerdictTakes(r.AppPath, Verdict.Allow)) return;

        var expiresUtc = item.Tag as string == "midnight"
            ? DateTime.Today.AddDays(1).ToUniversalTime()
            : DateTime.UtcNow.AddMinutes(int.Parse((string)item.Tag));
        // Keeps the directions the rule already allows; a blocked rule gets outbound, where apps connect.
        var direction = r.EffectiveInboundVerdict == Verdict.Allow
            ? (r.EffectiveOutboundVerdict == Verdict.Allow ? Direction.Both : Direction.Inbound)
            : Direction.Outbound;
        _svc.AllowUntil(r.AppPath, direction, expiresUtc);
        RefreshRules(SearchBox.Text);
    }

    private void ContextMakePermanent_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender)?.Rule is not { } opened || UnchangedRule(opened) is not { } r) return;
        _svc.UpdateRule(r.AppPath, r.EffectiveInboundVerdict, r.EffectiveOutboundVerdict);
        RefreshRules(SearchBox.Text);
    }

    private void ContextEndTempAllow_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender)?.Rule is not { } r) return;
        // Ends it the way the expiry does: back to the verdicts from before, or no rule.
        _svc.EndTimedAllow(r.AppPath);
        RefreshRules(SearchBox.Text);
    }

    private void ContextShowConnections_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row) ShowConnectionsFor(row.AppPath);
    }

    private void ContextSearch_Click(object sender, RoutedEventArgs e)
    {
        if (RowFrom(sender) is { } row) ExecuteSearchOnline(row.Rule);
    }

    private System.Windows.Threading.DispatcherTimer? _copyFeedbackTimer;

    /// <summary>Short pill at the bottom of the window; without text it says "copied to clipboard".</summary>
    public void ShowCopyFeedback(string? text = null)
    {
        if (CopyFeedbackPill == null || CopyFeedbackText == null) return;
        CopyFeedbackText.Text = text ?? Strings.T("CopiedToClipboard");
        CopyFeedbackPill.Visibility = Visibility.Visible;
        CopyFeedbackPill.BeginAnimation(UIElement.OpacityProperty, null);
        CopyFeedbackPill.Opacity = 1.0;

        if (_copyFeedbackTimer == null)
        {
            _copyFeedbackTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(1800)
            };
            _copyFeedbackTimer.Tick += (_, _) =>
            {
                _copyFeedbackTimer.Stop();
                var anim = new System.Windows.Media.Animation.DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(200));
                anim.Completed += (_, _) => CopyFeedbackPill.Visibility = Visibility.Collapsed;
                CopyFeedbackPill.BeginAnimation(UIElement.OpacityProperty, anim);
            };
        }
        _copyFeedbackTimer.Stop();
        _copyFeedbackTimer.Start();
    }

    private void ContextCopy_Click(object sender, RoutedEventArgs e) => CopyWithFeedback(RowFrom(sender)?.AppPath);

    internal void CopyWithFeedback(string? text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { System.Windows.Clipboard.SetText(text); } catch { return; } // held by another program
        var disp = text.Length > 45 ? text[..20] + "…" + text[^22..] : text;
        ShowCopyFeedback($"{Strings.T("CopiedPrefix")}: {disp}");
    }

    private void ContextFolder_Click(object sender, RoutedEventArgs e) => ShellFolderHelper.OpenFolderAndSelect(RowFrom(sender)?.AppPath);

    private void ContextRemove_Click(object sender, RoutedEventArgs e) => ConfirmAndRemove(RowFrom(sender)?.Rule);

    private async void ContextRemoveMissing_Click(object sender, RoutedEventArgs e) => await RemoveMissingRulesAsync();

    private void NewFilterChip_Click(object sender, RoutedEventArgs e)
    {
        _newFilter = !_newFilter;
        if (_newFilter) _missingFilter = _idleFilter = false; // both at once could leave nothing to show
        RefreshRules(SearchBox.Text);
    }

    private void MissingFilterChip_Click(object sender, RoutedEventArgs e)
    {
        _missingFilter = !_missingFilter;
        if (_missingFilter) _newFilter = _idleFilter = false;
        RefreshRules(SearchBox.Text);
    }

    private void IdleFilterChip_Click(object sender, RoutedEventArgs e)
    {
        _idleFilter = !_idleFilter;
        if (_idleFilter) _newFilter = _missingFilter = false;
        RefreshRules(SearchBox.Text);
    }

    /// <summary>Whatever knows of the program counts: the log, this session, and the data volume (a connection that stays open for days is logged once).</summary>
    private static HashSet<string> IdleRules(IEnumerable<AppRule> rules, Dictionary<string, DateTime> lastSeen)
    {
        var slots = TrafficHistory.Instance.Snapshot();
        var traffic = slots.GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(s => s.Start).ToUniversalTime(), StringComparer.OrdinalIgnoreCase);
        DateTime? logStart;
        lock (RemoteCacheLock) logStart = _remoteCacheSource is { Count: > 0 } log ? log[0].Timestamp.ToUniversalTime() : null;
        return LogStats.IdleRules(rules, rule =>
        {
            var key = LogStats.ProgramKey(rule.AppPath);
            DateTime? logged = lastSeen.TryGetValue(key, out var seen) ? seen : null;
            if (traffic.TryGetValue(key, out var moved) && !(logged > moved)) logged = moved;
            return AppRuleRow.LastActiveUtc(ProcessTrafficTracker.Instance.GetActivity(rule.AppPath, rule.Verdict), logged);
        }, logStart, slots.Count == 0 ? null : slots.Min(s => s.Start).ToUniversalTime(), DateTime.UtcNow);
    }

    /// <summary>Settings › Clean up › Show: the Firewall tab with only the rules of removed programs.</summary>
    internal void ShowMissingRules()
    {
        _missingFilter = true;
        _newFilter = _idleFilter = false;
        SelectTab(MainTab.Firewall);
        RefreshRules(SearchBox.Text);
    }

    internal IReadOnlyCollection<AppRule> RulesSnapshot => _svc.Store.All;
    internal NotificationStore Notifications => _notifications;

    /// <summary>Asks with the first names, backs up, then removes the rules of every removed program in one go.</summary>
    internal async Task RemoveMissingRulesAsync()
    {
        if (_cleanupBusy) return;
        // The confirm dialog runs a nested message loop: the daily cleanup must not start meanwhile.
        _cleanupBusy = true;
        try
        {
            var missing = (await Task.Run(() => RuleCleanup.Scan(_svc.Store.All))).Missing;
            if (missing.Count == 0)
            {
                RefreshRules(SearchBox.Text);
                return;
            }
            var names = string.Join(", ", missing.Take(3).Select(r => r.DisplayName));
            if (missing.Count > 3) names = Strings.T("CleanupAndMore", names, missing.Count - 3);
            if (!ConfirmDialog.Show(this, Strings.T("CleanupRulesTitle"), Strings.T("CleanupConfirm", names), Strings.T("CleanupRemove"), Strings.T("Cancel"), ConfirmIconType.Trash))
                return;
            if (!await TryCreateSafetyBackupAsync(BackupReason.PreCleanup)) return;
            await RemoveRulesAsync(missing);
        }
        finally { _cleanupBusy = false; }
    }

    private bool _cleanupBusy;

    private async Task RemoveRulesAsync(IReadOnlyList<AppRule> rules)
    {
        var paths = rules.Select(r => r.AppPath).ToList();
        var before = _svc.Store.All.Count;
        await RunRuleWorkAsync("Cleanup", () => _svc.RemoveRules(paths));
        // Closed meanwhile: nothing was removed, and the settings were saved for the last time.
        if (_closed) return;
        App.Settings.LastCleanupUtc = DateTime.UtcNow;
        // What really went: a failed removal or rules that were already gone do not count.
        App.Settings.LastCleanupRemoved = Math.Max(0, before - _svc.Store.All.Count);
        App.Settings.Save();
        RefreshRules(SearchBox.Text);
        SettingsTabContent.RefreshCleanupState();
    }

    private DateTime _nextAutoCleanupUtc;

    // shortcut: runs only while the app runs (a minute after the start, then once a day); the service would have to do it to clean up without the app.
    private async void RunAutoCleanupIfDue()
    {
        // An enable still re-creates the Windows rules from its own snapshot: wait for it.
        if (!App.Settings.AutoCleanupEnabled || DateTime.UtcNow < _nextAutoCleanupUtc || _isEnabling || _rulesBusy || _cleanupBusy) return;
        _nextAutoCleanupUtc = DateTime.UtcNow.AddDays(1);
        _cleanupBusy = true;
        try
        {
            var missing = (await Task.Run(() => RuleCleanup.Scan(_svc.Store.All))).Missing;
            // No dialog in the background: without a backup this round is skipped.
            if (missing.Count == 0
                || !(await Task.Run(() => _backupCoordinator.CreateSafetyBackup(BackupReason.PreCleanup))).Success) return;
            await RemoveRulesAsync(missing);
        }
        catch (Exception ex)
        {
            App.LogError("AutoCleanup", ex);
        }
        finally { _cleanupBusy = false; }
    }

    private void ConfirmAndRemove(AppRule? r)
    {
        if (r == null) return;
        var dlg = new ConfirmDialog(r.DisplayName, r.AppPath) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _svc.RemoveRule(r.AppPath);
            RefreshRules(SearchBox.Text);
        }
    }

    private void RuleToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox cb)
        {
            var r = cb.DataContext as AppRule ?? (cb.DataContext as AppRuleRow)?.Rule;
            if (r == null) return;
            var verdict = cb.IsChecked == true ? Verdict.Allow : Verdict.Block;
            if (VerdictTakes(r.AppPath, verdict)) _svc.SetVerdict(r.AppPath, verdict);
            RefreshRules(SearchBox.Text);
        }
    }

    /// <summary>Firewall tab with the rule of the program selected and its edit dialog open.</summary>
    public void OpenRuleFor(string appPath)
    {
        ShowMainWindow();
        SelectTab(MainTab.Firewall);
        if (!_svc.Store.TryGet(appPath, out var rule))
        {
            ShowCopyFeedback(Strings.T("NoRuleForApp"));
            return;
        }
        bool Same(AppRuleRow r) => string.Equals(r.AppPath, rule.AppPath, StringComparison.OrdinalIgnoreCase);
        var (grid, expander) = rule.Verdict == Verdict.Allow ? (AllowedGrid, AllowedExpander) : (BlockedGrid, BlockedExpander);
        var row = (grid.ItemsSource as IEnumerable<AppRuleRow>)?.FirstOrDefault(Same);
        if (row != null)
        {
            expander.IsExpanded = true;
            grid.SelectedItem = row;
            grid.ScrollIntoView(row);
        }
        OpenEditRule(rule, row?.Geo);
    }

    /// <summary>
    /// Allows or blocks the program, creating its rule when missing. Allow is outbound only, as
    /// on the prompt (an inbound allow given before stays); block covers both directions.
    /// </summary>
    public void SetVerdictFor(string appPath, bool allow)
    {
        if (VerdictTakes(appPath, allow ? Verdict.Allow : Verdict.Block)) _svc.SetVerdict(appPath, allow ? Verdict.Allow : Verdict.Block);
        RefreshRules(SearchBox.Text);
    }

    /// <summary>svchost and Defender get no rule for such a change (rules from older versions or backups): it would only look applied.</summary>
    internal static bool CanApply(string appPath, Verdict verdict) => verdict switch
    {
        Verdict.Allow => GimboWall.Service.Wfp.RealFirewall.CanAllow(appPath),
        Verdict.Block => GimboWall.Service.Wfp.RealFirewall.CanBlock(appPath),
        _ => true,
    };

    private bool VerdictTakes(string appPath, Verdict verdict)
    {
        if (CanApply(appPath, verdict)) return true;
        ShowCopyFeedback(Strings.T("VerdictNotApplicable"));
        return false;
    }

    private IReadOnlyList<ConnectionLogEntry>? _todayEntries;
    private DateTime _todayDate;
    private ConnectionLogEntry? _lastBlocked;
    private bool _todayBusy;

    /// <summary>Today's counts on the start card; recounted in the background only when the log grew or the day changed.</summary>
    private async void UpdateTodayStrip()
    {
        if (_todayBusy || !IsActivityGridVisible) return;
        _todayBusy = true;
        try
        {
            var now = DateTime.Now;
            var entries = await Task.Run(ConnectionLogReader.Refresh);
            if (!ReferenceEquals(entries, _todayEntries) || now.Date != _todayDate)
            {
                var (allowed, blocked, last) = await Task.Run(() => LogStats.Today(entries, now));
                (_todayEntries, _todayDate, _lastBlocked) = (entries, now.Date, last);
                TodayCountsText.Text = Strings.T("HomeToday", allowed.ToString("N0", LogStats.UiCulture), blocked.ToString("N0", LogStats.UiCulture));
            }

            var e = _lastBlocked;
            TodayLastBlockedText.Text = e == null ? "" : Strings.T("HomeLastBlocked",
                $"{BlockedName(e)} {(e.Direction == Direction.Inbound ? "←" : "→")} {HostNames.Display(e.RemoteAddress)}",
                LogStats.Ago(e.Timestamp, now));
            TodayLastBlockedText.ToolTip = e == null ? null : AppIdentity.ShowPath(e.AppPath);
            // Allow is outbound only (see SetVerdictFor), so it is offered for outbound blocks the rule does not allow yet.
            // Never for svchost: one click would let every Windows service out.
            TodayAllowBtn.Visibility = e is { Direction: Direction.Outbound, AppPath.Length: > 0 } && RuleFor(e.AppPath)?.GetVerdictFor(Direction.Outbound) != Verdict.Allow
                && !GimboWall.Service.Wfp.RealFirewall.IsSharedServiceHost(e.AppPath)
                ? Visibility.Visible : Visibility.Collapsed;
            // The click acts on the entry shown; when another program takes the button's place, a click meant for the old one must not land.
            var shown = TodayAllowBtn.Visibility == Visibility.Visible ? e : null;
            if (shown != null && !string.Equals((TodayAllowBtn.Tag as ConnectionLogEntry)?.AppPath, shown.AppPath, StringComparison.OrdinalIgnoreCase))
                (_guardTodayAllow ??= PopupWindowHelper.CreateClickGuard(on => TodayAllowBtn.IsEnabled = on))();
            TodayAllowBtn.Tag = shown;
            TodayStrip.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { Debug.WriteLine($"UpdateTodayStrip: {ex.Message}"); }
        finally { _todayBusy = false; }
    }

    internal static string BlockedName(ConnectionLogEntry e) =>
        string.IsNullOrWhiteSpace(e.DisplayName) ? Path.GetFileName(e.AppPath) : e.DisplayName;

    private Action? _guardTodayAllow;

    private void TodayAllow_Click(object sender, RoutedEventArgs e)
    {
        if (TodayAllowBtn.Tag is not ConnectionLogEntry last) return;
        if (!ConfirmAllowProgram(BlockedName(last), last.AppPath)) return;
        SetVerdictFor(last.AppPath, true);
        TodayAllowBtn.Visibility = Visibility.Collapsed;
    }

    /// <summary>Asked before any one-click allow: the name alone can be borrowed by any file; the path tells which one is meant.</summary>
    internal bool ConfirmAllowProgram(string name, string appPath, string? note = null)
    {
        var text = Strings.T("HomeAllowAnywayConfirm", name, AppIdentity.ShowPath(appPath));
        if (note != null) text += "\n\n" + note;
        var dlg = new ConfirmDialog(Strings.T("HomeAllowAnywayTitle"), text, Strings.T("Allow"), Strings.T("Cancel"), ConfirmIconType.Warning);
        // An Enter meant for another window must not allow unread: only a click on "Allow" does.
        dlg.OkBtn.IsDefault = false;
        dlg.RefuseWhenCovered = true; // like the prompt card: an overlay could paint another program's path over this one
        // From the toast this window may be in the tray or minimized and cannot own a dialog then.
        if (IsVisible && WindowState != WindowState.Minimized) dlg.Owner = this;
        return dlg.ShowDialog() == true;
    }

    /// <summary>Connections tab filtered to the program.</summary>
    public void ShowConnectionsFor(string appPath) => ShowConnections(new LogScope(appPath));

    public void OpenSettings()
    {
        ShowMainWindow();
        SelectTab(MainTab.Settings);
    }

    public void OpenAbout(bool checkUpdatesNow = false)
    {
        if (checkUpdatesNow && TryOpenPendingUpdate()) return;

        ShowMainWindow();
        SelectTab(MainTab.About);
        if (checkUpdatesNow)
            AboutTabContent?.CheckUpdatesNow();
    }

    /// <summary>
    /// Brings the window to the front. Requests can come from the tray or the floating
    /// widget while the window is hidden, so showing it is part of every such request.
    /// </summary>
    private void ShowMainWindow()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    /// <summary>
    /// Registers a shortcut chosen in Settings. The service restores the previous combination
    /// when the new one is already owned by another application, and false is reported back.
    /// </summary>
    private bool ApplyHotkeyChange(int id, string hotkey)
    {
        if (!_hotkeys.Register(this, id, hotkey)) return false;

        if (id == GlobalHotkeyService.WidgetHotkeyId)
            App.Settings.WidgetHotkey = hotkey;
        else
            App.Settings.GlobalHotkey = hotkey;

        App.Settings.Save();
        return true;
    }

    private void OnGlobalHotkeyPressed(int id)
    {
        // Windows hands a registered combination only to this event: the box waiting for one never saw it.
        if (SettingsTabContent.IsCapturingHotkey)
        {
            SettingsTabContent.CaptureRegistered(_hotkeys.RegisteredFor(id));
            return;
        }

        if (id == GlobalHotkeyService.WidgetHotkeyId)
        {
            SetTrafficWidgetVisible(_trafficWidget?.IsVisible != true);
            return;
        }

        ToggleWindowFromHotkey();
    }

    /// <summary>Open and not covered by another program: a click on the tray icon, its overflow or its menu takes the focus first,
    /// so the focus alone does not tell. Open but behind other windows, a toggle brings it forward instead of hiding it.</summary>
    internal bool IsInFront => IsVisible && WindowState != WindowState.Minimized && (IsActive || !PopupWindowHelper.IsCoveredByNormalWindow(this));

    private void ToggleWindowFromHotkey()
    {
        // Open but behind other windows: bring it forward instead of hiding it.
        if (IsVisible && WindowState != WindowState.Minimized && IsActive)
            Hide();
        else
            ShowMainWindow();
    }

    /// <summary>Shows the window on the Traffic Monitor tab, taking it out of the tray.</summary>
    public void OpenTrafficMonitor()
    {
        ShowMainWindow();
        SelectTab(MainTab.TrafficMonitor);
    }

    private MainTab _previousTab = MainTab.Firewall;

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (sender == SettingsBtn && CurrentTab == MainTab.Settings)
        {
            SelectTab(_previousTab);
            return;
        }
        OpenSettings();
    }

    private void MoreBtn_Click(object sender, RoutedEventArgs e)
    {
        MenuToggleHelper.Toggle(MoreBtn);
    }

    private static void OpenExternalUrl(string url) => ShellOpen.Url(url);

    private void MoreDocs_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(HelpLinks.Docs);

    private void MoreChangelog_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(HelpLinks.Changelog);

    private void MoreCheckUpdates_Click(object sender, RoutedEventArgs e)
        => OpenAbout(checkUpdatesNow: true);

    private void About_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentTab == MainTab.About)
            SelectTab(_previousTab);
        else
            OpenAbout(checkUpdatesNow: false);
    }

    private void MoreExit_Click(object sender, RoutedEventArgs e) => ExitApplication(confirm: true);

    private void WidgetBtn_Click(object sender, RoutedEventArgs e) =>
        SetTrafficWidgetVisible(_trafficWidget?.IsVisible != true);

    public bool IsTrafficWidgetVisible => _trafficWidget?.IsVisible == true;

    /// <summary>
    /// Computes the protection state and mode to push to the floating widget, accounting
    /// for startup enabling and external ownership by the Windows service.
    /// </summary>
    internal static (bool Active, FirewallMode Mode) ResolveWidgetFirewallState(
        bool isEnabling,
        bool ownedByAnotherHost,
        bool isMasterOn,
        FirewallMode configuredMode,
        FirewallMode serviceMode)
    {
        if (isEnabling) return (true, configuredMode);
        if (ownedByAnotherHost) return (true, serviceMode);
        return (isMasterOn, serviceMode);
    }

    /// <summary>Web access for Windows Update or the Microsoft account services; home page, tray and settings all switch it here.</summary>
    public void SetWindowsServiceAccess(bool? windowsUpdate = null, bool? account = null)
    {
        // Unreadable settings: the rules stay as the file has them, so a switch here would move only on screen.
        if (App.Settings.LoadFailed && (windowsUpdate is not null || account is not null))
        {
            UpdateWinUpdateToggle();
            SettingsTabContent.WinUpdateSettingToggle.IsChecked = App.Settings.AllowWindowsUpdate;
            SettingsTabContent.MsAccountToggle.IsChecked = App.Settings.AllowMicrosoftAccount;
            ConfirmDialog.Show(IsVisible ? this : null, Strings.T("SettingsUnreadableTitle"), Strings.T("SettingsUnreadable"),
                Strings.T("Ok"), string.Empty, ConfirmIconType.Warning);
            return;
        }
        if (windowsUpdate is { } wu) App.Settings.AllowWindowsUpdate = wu;
        if (account is { } acc) App.Settings.AllowMicrosoftAccount = acc;
        App.Settings.Save();
        UpdateWinUpdateToggle();
        // Only the two switches: reloading the whole page would drop a folder path typed but not yet applied.
        SettingsTabContent.WinUpdateSettingToggle.IsChecked = App.Settings.AllowWindowsUpdate;
        SettingsTabContent.MsAccountToggle.IsChecked = App.Settings.AllowMicrosoftAccount;
        _ = Task.Run(() => GimboWall.Service.Wfp.RealFirewall.ApplyWindowsServiceRules());
    }

    private void UpdateWinUpdateToggle()
    {
        var on = App.Settings.AllowWindowsUpdate;
        WinUpdateToggle.IsChecked = on;
        WinUpdateLbl.Text = Strings.T("WindowsUpdate");
        WinUpdateIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, on ? "AccentBrush" : "SubTextBrush");
        WinUpdatePill.ToolTip = Strings.T(on ? "WinUpdateTipOn" : "WinUpdateTipOff");
        AutomationProperties.SetName(WinUpdateToggle, Strings.T("WindowsUpdate"));
    }

    private void WinUpdateToggle_Click(object sender, RoutedEventArgs e)
        => SetWindowsServiceAccess(windowsUpdate: WinUpdateToggle.IsChecked == true);

    // The switch itself marks its click handled, so this only runs for the icon and the name.
    private void WinUpdatePill_Click(object sender, MouseButtonEventArgs e)
        => SetWindowsServiceAccess(windowsUpdate: !App.Settings.AllowWindowsUpdate);

    /// <summary>
    /// Shows or hides the floating traffic widget and keeps the setting in sync so it comes
    /// back on the next start when it was left open.
    /// </summary>
    public void SetTrafficWidgetVisible(bool visible)
    {
        bool boundsUpdated = false;
        if (visible)
        {
            if (_trafficWidget == null)
            {
                _trafficWidget = new Dialogs.FloatingTrafficWidget();
                // Alt+F4 really closes it; a closed window cannot be shown again. Saved, or the next start brings it back;
                // not while the app exits (this window closes first), which keeps it for the next start.
                _trafficWidget.Closed += (_, _) =>
                {
                    _trafficWidget = null;
                    UpdateWidgetButtonState(false);
                    if (!_closed && App.Settings.TrafficWidgetVisible)
                    {
                        App.Settings.TrafficWidgetVisible = false;
                        App.Settings.Save();
                    }
                };
                _trafficWidget.CloseRequested += () => SetTrafficWidgetVisible(false);
                _trafficWidget.AlwaysOnTopChanged += onTop =>
                {
                    App.Settings.TrafficWidgetAlwaysOnTop = onTop;
                    App.Settings.Save();
                };
                _trafficWidget.PositionChanged += () => _trafficWidget?.StorePosition();
                _trafficWidget.OpenTrafficMonitorRequested += OpenTrafficMonitor;
                _trafficWidget.ShowMainWindowRequested += ShowMainWindow;
            }

            var (widgetActive, widgetMode) = ResolveWidgetFirewallState(
                _isEnabling,
                _svc.OwnedByAnotherHost,
                _svc.IsMasterOn,
                App.Settings.FirewallMode,
                _svc.Mode);
            _trafficWidget.SetFirewallState(widgetActive, widgetMode);
            _trafficWidget.SetShieldTone(_shieldTone);
            _trafficWidget.Show();
        }
        else
        {
            if (_trafficWidget != null && _trafficWidget.PositionApplied)
            {
                _trafficWidget.StorePosition();
                boundsUpdated = true;
            }
            _trafficWidget?.Hide();
        }

        UpdateWidgetButtonState(visible);
        if (App.Settings.TrafficWidgetVisible != visible || boundsUpdated)
        {
            App.Settings.TrafficWidgetVisible = visible;
            App.Settings.Save();
        }
    }

    private void UpdateWidgetButtonState(bool visible)
    {
        if (WidgetBtn != null)
        {
            WidgetBtn.Tag = visible ? "Active" : null;
        }
    }

    private void RulesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.DataGrid grid && grid.SelectedItem != null)
        {
            if (grid == AllowedGrid)
                BlockedGrid.UnselectAll();
            else if (grid == BlockedGrid)
                AllowedGrid.UnselectAll();
        }
    }

    private void Expander_StateChanged(object sender, RoutedEventArgs e)
    {
        UpdateExpanderRowHeights();
        if (_loading) return;
        if (AllowedExpander != null && BlockedExpander != null)
        {
            App.Settings.AllowedRulesExpanded = AllowedExpander.IsExpanded;
            App.Settings.BlockedRulesExpanded = BlockedExpander.IsExpanded;
            App.Settings.Save();
        }
    }

    private void UpdateExpanderRowHeights()
    {
        if (AllowedRowDef == null || BlockedRowDef == null || AllowedExpander == null || BlockedExpander == null) return;
        bool allowOpen = AllowedExpander.IsExpanded;
        bool blockOpen = BlockedExpander.IsExpanded;

        if (allowOpen && blockOpen)
        {
            AllowedRowDef.Height = new GridLength(1, GridUnitType.Star);
            BlockedRowDef.Height = new GridLength(1, GridUnitType.Star);
        }
        else if (allowOpen && !blockOpen)
        {
            AllowedRowDef.Height = new GridLength(1, GridUnitType.Star);
            BlockedRowDef.Height = GridLength.Auto;
        }
        else if (!allowOpen && blockOpen)
        {
            AllowedRowDef.Height = GridLength.Auto;
            BlockedRowDef.Height = new GridLength(1, GridUnitType.Star);
        }
        else
        {
            AllowedRowDef.Height = GridLength.Auto;
            BlockedRowDef.Height = GridLength.Auto;
        }
    }

    private void FirewallTabContent_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (AllowedGrid == null || BlockedGrid == null)
            return;

        // Keep the program name and row actions usable when the restored window
        // has fewer logical pixels on a high-DPI monitor.
        var wideFacts = e.NewSize.Width >= 1000;
        StatusFacts.MaxWidth = wideFacts ? double.PositiveInfinity : 250;
        FactsSeparator.Visibility = wideFacts ? Visibility.Visible : Visibility.Collapsed;
        WinUpdateLbl.Visibility = wideFacts ? Visibility.Visible : Visibility.Collapsed;

        QueueRulesColumnSync();
    }

    private void RulesColumnGrid_SizeChanged(object sender, SizeChangedEventArgs e) => QueueRulesColumnSync();

    private void QueueRulesColumnSync()
    {
        if (_rulesColumnSyncQueued)
            return;

        _rulesColumnSyncQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            _rulesColumnSyncQueued = false;
            if (RulesColumnGrid == null || RulesColumnGrid.ActualWidth <= 0 || AllowedGrid == null || BlockedGrid == null)
                return;

            // The pinned header owns the layout. Explicit pixel widths prevent
            // recycled DataGrid star columns from retaining a stale narrow width.
            AllowColState.Width = BlockColState.Width = new DataGridLength(RulesStateColumn.ActualWidth);
            AllowColProg.Width = BlockColProg.Width = new DataGridLength(RulesProgramColumn.ActualWidth);
            AllowColActivity.Width = BlockColActivity.Width = new DataGridLength(RulesActivityColumn.ActualWidth);
                AllowColCountry.Width = BlockColCountry.Width = new DataGridLength(RulesCountryColumn.ActualWidth);
            AllowColDir.Width = BlockColDir.Width = new DataGridLength(RulesDirectionColumn.ActualWidth);
        }));
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (TabFirewallText == null)
            return;

        var compact = e.NewSize.Width < 980;
        var textVisibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TabFirewallText.Visibility = textVisibility;
        TabTrafficText.Visibility = textVisibility;
        TabConnectionsText.Visibility = textVisibility;
        TabStatsText.Visibility = textVisibility;

        var padding = compact ? new Thickness(8, 0, 8, 0) : new Thickness(14, 0, 14, 0);
        TabFirewallBtn.Padding = padding;
        TabTrafficBtn.Padding = padding;
        TabConnectionsBtn.Padding = padding;
        TabStatsBtn.Padding = padding;

        var iconMargin = compact ? new Thickness(0) : new Thickness(0, 0, 7, 0);
        TabFirewallIconWrap.Margin = iconMargin;
        TabTrafficIconWrap.Margin = iconMargin;
        TabConnectionsIconWrap.Margin = iconMargin;
        TabStatsIconWrap.Margin = iconMargin;
    }

    private bool _isSearchClosing;

    public void OpenSearch()
    {
        if (HeaderSearchBar == null) return;
        _isSearchClosing = false;
        HeaderSearchBar.Visibility = Visibility.Visible;
        HeaderSearchBar.IsHitTestVisible = true;

        var widthAnim = new DoubleAnimation(56, 330, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var opacityAnim = new DoubleAnimation(0.2, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        HeaderSearchBar.BeginAnimation(WidthProperty, widthAnim);
        HeaderSearchBar.BeginAnimation(OpacityProperty, opacityAnim);

        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    public void CloseSearch(bool clearText = true)
    {
        if (HeaderSearchBar == null || HeaderSearchBar.Visibility != Visibility.Visible || _isSearchClosing) return;

        bool filterWasActive = !string.IsNullOrEmpty(_countryFilter);
        if (clearText)
        {
            _countryFilter = null;
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
            }
            else if (filterWasActive)
            {
                RefreshRules();
            }
        }

        if (CountryFilterChip != null) CountryFilterChip.Visibility = Visibility.Collapsed;
        if (SearchMatchBadge != null) SearchMatchBadge.Visibility = Visibility.Collapsed;

        _isSearchClosing = true;
        HeaderSearchBar.IsHitTestVisible = false;

        var currentWidth = HeaderSearchBar.ActualWidth > 0 ? HeaderSearchBar.ActualWidth : 330;
        var widthAnim = new DoubleAnimation(currentWidth, 56, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var opacityAnim = new DoubleAnimation(HeaderSearchBar.Opacity, 0.0, TimeSpan.FromMilliseconds(130))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        opacityAnim.Completed += (s, e) =>
        {
            if (_isSearchClosing)
            {
                HeaderSearchBar.Visibility = Visibility.Collapsed;
                HeaderSearchBar.BeginAnimation(WidthProperty, null);
                HeaderSearchBar.BeginAnimation(OpacityProperty, null);
                HeaderSearchBar.Width = 330;
                HeaderSearchBar.Opacity = 1.0;
                HeaderSearchBar.IsHitTestVisible = true;
                _isSearchClosing = false;
            }
        };

        HeaderSearchBar.BeginAnimation(WidthProperty, widthAnim);
        HeaderSearchBar.BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void StateHeaderBorder_Click(object sender, MouseButtonEventArgs e)
    {
        OpenSearch();
    }

    private void StateHeaderBorder_RightClick(object sender, MouseButtonEventArgs e)
    {
        ShowRecentSearchesMenu(StateHeaderBorder);
        e.Handled = true;
    }

    private void SearchIconBtn_Click(object sender, RoutedEventArgs e)
    {
        MenuToggleHelper.Toggle(SearchIconBtn);
    }

    private (int Time, string Country)? _lastFlagClick;

    private void CountryFlag_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement el || el.DataContext is not AppRuleRow row) return;
        if (!row.HasCountry || string.IsNullOrEmpty(row.CountryCode)) return;

        // The second click of a double click would take the filter off again.
        var secondClick = _lastFlagClick is { } last && last.Country == row.CountryCode
            && unchecked(e.Timestamp - last.Time) < System.Windows.Forms.SystemInformation.DoubleClickTime;
        _lastFlagClick = secondClick ? null : (e.Timestamp, row.CountryCode);
        if (secondClick)
        {
            e.Handled = true;
            return;
        }

        if (string.Equals(_countryFilter, row.CountryCode, StringComparison.OrdinalIgnoreCase))
        {
            ClearCountryFilter();
        }
        else
        {
            _countryFilter = row.CountryCode;
            OpenSearch();
            RefreshRules();
        }
        e.Handled = true;
    }

    private void CountryFilterChip_Click(object sender, RoutedEventArgs e)
    {
        if (CountryFilterChip != null) CountryFilterChip.Visibility = Visibility.Collapsed;
        ClearCountryFilter();
    }

    private void ClearCountryFilter()
    {
        _countryFilter = null;
        // Here, not in CloseSearch: with the filter gone already it saw no reason to load the list again.
        RefreshRules();
        if (string.IsNullOrEmpty(SearchBox?.Text)) CloseSearch(clearText: true);
    }

    private void ShowRecentSearchesMenu(FrameworkElement target)
    {
        if (RecentSearchesMenu == null || target == null) return;
        PopulateRecentSearchesMenu(RecentSearchesMenu);
        RecentSearchesMenu.PlacementTarget = target;
        RecentSearchesMenu.Placement = PlacementMode.Bottom;
        RecentSearchesMenu.IsOpen = true;
    }

    private void PopulateRecentSearchesMenu(ContextMenu menu)
    {
        if (menu == null) return;
        menu.Items.Clear();

        var titleItem = new MenuItem
        {
            Header = Strings.T("RecentSearches"),
            IsEnabled = false,
            FontWeight = FontWeights.Bold,
            FontSize = 11.5,
            Style = (Style)FindResource("ModernMenuItem"),
            Icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 12 2 A 10 10 0 1 0 12 22 A 10 10 0 0 0 12 2 Z M 12 6 L 12 12 L 16 14"),
                Stroke = (Brush)FindResource("SubTextBrush"),
                StrokeThickness = 1.4,
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            }
        };
        menu.Items.Add(titleItem);
        menu.Items.Add(new Separator { Style = (Style)FindResource("ModernMenuSeparator") });

        var recents = App.Settings.RecentSearches;
        if (recents != null && recents.Count > 0)
        {
            foreach (var term in recents.Take(3))
            {
                var item = new MenuItem
                {
                    Header = term.Replace("_", "__"), // a single one marks the access key and vanishes
                    Style = (Style)FindResource("ModernMenuItem"),
                    Icon = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M6,1.2 C3.4,1.2 1.2,3.4 1.2,6 C1.2,8.6 3.4,10.8 6,10.8 C7.1,10.8 8.1,10.4 8.9,9.8 L11.1,12 L12,11.1 L9.8,8.9 C10.4,8.1 10.8,7.1 10.8,6 C10.8,3.4 8.6,1.2 6,1.2 Z M6,2.4 C7.99,2.4 9.6,4.01 9.6,6 C9.6,7.99 7.99,9.6 6,9.6 C4.01,9.6 2.4,7.99 2.4,6 C2.4,4.01 4.01,2.4 6,2.4 Z"),
                        Fill = (Brush)FindResource("SubTextBrush"),
                        Width = 11,
                        Height = 11,
                        Stretch = Stretch.Uniform,
                        VerticalAlignment = System.Windows.VerticalAlignment.Center,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                    }
                };
                var searchTerm = term;
                item.Click += (s, e) =>
                {
                    OpenSearch();
                    SearchBox.Text = searchTerm;
                    SearchBox.CaretIndex = searchTerm.Length;
                    SearchBox.Focus();
                    RefreshRules(searchTerm);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator { Style = (Style)FindResource("ModernMenuSeparator") });
            var clearItem = new MenuItem
            {
                Header = Strings.T("ClearRecentSearches"),
                Style = (Style)FindResource("ModernMenuItem"),
                Icon = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 1 1 L 7 7 M 7 1 L 1 7"),
                    Stroke = (Brush)FindResource("SubTextBrush"),
                    StrokeThickness = 1.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Width = 8,
                    Height = 8,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = System.Windows.VerticalAlignment.Center,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                }
            };
            clearItem.Click += (s, e) =>
            {
                App.Settings.ClearRecentSearches();
            };
            menu.Items.Add(clearItem);
        }
        else
        {
            var emptyItem = new MenuItem
            {
                Header = Strings.T("NoRecentSearches"),
                IsEnabled = false,
                Style = (Style)FindResource("ModernMenuItem")
            };
            menu.Items.Add(emptyItem);
        }
    }

    private void SearchClearBtn_Click(object sender, RoutedEventArgs e)
    {
        CloseSearch(clearText: true);
    }

    private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(SearchBox.Text))
        {
            // The country chip lives in the bar: closing it would hide a filter that stays active.
            if (string.IsNullOrEmpty(_countryFilter)) CloseSearch(clearText: false);
        }
        else if (SearchBox.Text.Trim().Length >= 2)
        {
            App.Settings.AddRecentSearch(SearchBox.Text.Trim());
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var text = SearchBox.Text;
        bool hasText = !string.IsNullOrEmpty(text);

        if (SearchPlaceholder != null)
            SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;

        // Skip heavy search on 1 single char to avoid freezes on large rule sets; search on empty or >= 2 chars
        if (string.IsNullOrEmpty(text))
        {
            RefreshRules("");
        }
        else if (text.Length >= 2)
        {
            RefreshRules(text);
        }
        else if (_pendingFilter is { Length: >= 2 })
        {
            // Back to one char: the longer filter no longer applies, show the full list.
            RefreshRules("");
        }
    }

    private void SelectAndFocusRow(System.Windows.Controls.DataGrid grid, int index)
    {
        if (grid == null || grid.Items.Count == 0) return;
        int targetIdx = Math.Clamp(index, 0, grid.Items.Count - 1);

        grid.Focus();
        grid.SelectedIndex = targetIdx;
        grid.CurrentItem = grid.Items[targetIdx];
        grid.ScrollIntoView(grid.Items[targetIdx]);

        grid.UpdateLayout();
        if (grid.ItemContainerGenerator.ContainerFromIndex(targetIdx) is DataGridRow row)
        {
            row.Focus();
            row.IsSelected = true;
        }
    }

    private async void ToggleRuleAndAdvanceSelection(System.Windows.Controls.DataGrid grid)
    {
        try
        {
            await ToggleRuleAndAdvanceSelectionAsync(grid);
        }
        catch (Exception ex)
        {
            App.LogError(nameof(ToggleRuleAndAdvanceSelection), ex);
        }
    }

    private async Task ToggleRuleAndAdvanceSelectionAsync(System.Windows.Controls.DataGrid grid)
    {
        if (grid == null || grid.Items.Count == 0) return;
        var rowItem = grid.SelectedItem ?? grid.CurrentItem;
        var r = rowItem as AppRule ?? (rowItem as AppRuleRow)?.Rule;
        if (r == null) return;

        int currentIdx = grid.SelectedIndex >= 0 ? grid.SelectedIndex : 0;
        bool isAllowed = (grid == AllowedGrid);
        var newVerdict = r.Verdict == Verdict.Allow ? Verdict.Block : Verdict.Allow;
        if (!VerdictTakes(r.AppPath, newVerdict)) return;

        _svc.SetVerdict(r.AppPath, newVerdict);

        _refreshRulesDebounceTimer?.Stop();
        await ExecuteRefreshRulesAsync(SearchBox?.Text);

        var targetGrid = isAllowed ? AllowedGrid : BlockedGrid;
        var otherGrid = isAllowed ? BlockedGrid : AllowedGrid;

        if (targetGrid.Items.Count > 0)
        {
            int nextIdx = Math.Clamp(currentIdx, 0, targetGrid.Items.Count - 1);
            SelectAndFocusRow(targetGrid, nextIdx);
        }
        else if (otherGrid.Items.Count > 0)
        {
            SelectAndFocusRow(otherGrid, 0);
        }
    }

    private async void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        try
        {
            await HandleSearchBoxKeyAsync(e);
        }
        catch (Exception ex)
        {
            App.LogError(nameof(SearchBox_PreviewKeyDown), ex);
        }
    }

    private async Task HandleSearchBoxKeyAsync(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Down && string.IsNullOrEmpty(SearchBox.Text) && App.Settings.RecentSearches.Count > 0)
        {
            e.Handled = true;
            ShowRecentSearchesMenu(SearchIconBtn ?? (FrameworkElement)SearchBox);
            return;
        }

        if (e.Key == System.Windows.Input.Key.Down || e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Tab)
        {
            e.Handled = true;
            var back = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            var q = SearchBox.Text.Trim();
            if (q.Length >= 2)
            {
                App.Settings.AddRecentSearch(q);
            }

            if (_refreshRulesDebounceTimer != null && _refreshRulesDebounceTimer.IsEnabled)
            {
                _refreshRulesDebounceTimer.Stop();
                await ExecuteRefreshRulesAsync(SearchBox.Text);
            }

            var targetGrid = AllowedGrid.Items.Count > 0 ? AllowedGrid : (BlockedGrid.Items.Count > 0 ? BlockedGrid : null);
            if (targetGrid != null && targetGrid.Items.Count > 0)
            {
                SelectAndFocusRow(targetGrid, 0);
            }
            else if (e.Key == System.Windows.Input.Key.Tab)
            {
                // No hits: on to the next control instead of staying in the box.
                SearchBox.MoveFocus(new TraversalRequest(back ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
            }
        }
        else if (e.Key == System.Windows.Input.Key.Escape)
        {
            CloseSearch(clearText: true);
            e.Handled = true;
        }
    }

    private void DataGrid_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (sender is not System.Windows.Controls.DataGrid grid) return;

        if (e.Key == System.Windows.Input.Key.Escape && HeaderSearchBar?.Visibility == Visibility.Visible)
        {
            CloseSearch(clearText: true);
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.None && grid.SelectedItem is AppRuleRow keyRow &&
            e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                e.Handled = true;
                OpenEditRule(keyRow.Rule, keyRow.Geo);
                return;
            }
            if (e.Key == System.Windows.Input.Key.Delete)
            {
                e.Handled = true;
                ConfirmAndRemove(keyRow.Rule);
                return;
            }
        }

        if (e.Key == System.Windows.Input.Key.Space)
        {
            e.Handled = true;
            // Held down, the key would toggle one rule after the other as the selection moves on.
            if (!e.IsRepeat) ToggleRuleAndAdvanceSelection(grid);
        }
        else if (e.Key == System.Windows.Input.Key.Down)
        {
            e.Handled = true;
            if (grid.SelectedIndex < grid.Items.Count - 1)
            {
                SelectAndFocusRow(grid, grid.SelectedIndex + 1);
            }
            else if (grid == AllowedGrid && BlockedGrid.Items.Count > 0)
            {
                SelectAndFocusRow(BlockedGrid, 0);
            }
        }
        else if (e.Key == System.Windows.Input.Key.Up)
        {
            e.Handled = true;
            if (grid.SelectedIndex > 0)
            {
                SelectAndFocusRow(grid, grid.SelectedIndex - 1);
            }
            else if (grid == BlockedGrid && AllowedGrid.Items.Count > 0)
            {
                SelectAndFocusRow(AllowedGrid, AllowedGrid.Items.Count - 1);
            }
            else if (grid == AllowedGrid)
            {
                FocusSearch(grid);
            }
        }
        else if (e.Key == System.Windows.Input.Key.Tab)
        {
            e.Handled = true;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                if (grid == BlockedGrid && AllowedGrid.Items.Count > 0)
                {
                    SelectAndFocusRow(AllowedGrid, Math.Min(grid.SelectedIndex >= 0 ? grid.SelectedIndex : 0, AllowedGrid.Items.Count - 1));
                }
                else
                {
                    e.Handled = FocusSearch(grid);
                }
            }
            else
            {
                if (grid == AllowedGrid && BlockedGrid.Items.Count > 0)
                {
                    SelectAndFocusRow(BlockedGrid, Math.Min(grid.SelectedIndex >= 0 ? grid.SelectedIndex : 0, BlockedGrid.Items.Count - 1));
                }
                else
                {
                    e.Handled = FocusSearch(grid);
                }
            }
        }
    }

    /// <summary>False while the search bar is closed: it takes no focus then, and Tab leaves the list its normal way.</summary>
    private bool FocusSearch(System.Windows.Controls.DataGrid grid)
    {
        if (HeaderSearchBar.Visibility != Visibility.Visible || _isSearchClosing) return false;
        SearchBox.Focus();
        SearchBox.SelectAll();
        grid.UnselectAll();
        return true;
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (SettingsTabContent.IsCapturingHotkey) return;

        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        if ((key == System.Windows.Input.Key.Space || key == System.Windows.Input.Key.P) && modifiers == ModifierKeys.None)
        {
            // Space belongs to a focused button, switch, checkbox, list or grid row.
            var spaceOwned = key == System.Windows.Input.Key.Space &&
                e.OriginalSource is System.Windows.Controls.Primitives.ButtonBase or Selector or ListBoxItem
                    or System.Windows.Controls.DataGridCell or DataGridRow;
            if (!spaceOwned &&
                e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase &&
                e.OriginalSource is not System.Windows.Controls.PasswordBox)
            {
                if (CurrentTab == MainTab.Firewall)
                {
                    ToggleFirewallPause();
                    e.Handled = true;
                    return;
                }
                if (CurrentTab == MainTab.TrafficMonitor && TrafficMonitorTabContent != null)
                {
                    TrafficMonitorTabContent.TogglePause();
                    e.Handled = true;
                    return;
                }
            }
        }

        // Search, copy and Home/End act on the rule list, which only the firewall tab shows.
        if (modifiers == ModifierKeys.Control && key == System.Windows.Input.Key.F && CurrentTab == MainTab.Firewall)
        {
            OpenSearch();
            e.Handled = true;
            return;
        }

        if (modifiers == ModifierKeys.None && key == System.Windows.Input.Key.F5)
        {
            RefreshRules(SearchBox.Text);
            e.Handled = true;
            return;
        }

        if ((modifiers == ModifierKeys.Control || modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) && key == System.Windows.Input.Key.C
            && CurrentTab == MainTab.Firewall)
        {
            if (e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
            {
                var path = (AllowedGrid.SelectedItem as AppRuleRow ?? BlockedGrid.SelectedItem as AppRuleRow)?.AppPath;
                if (!string.IsNullOrEmpty(path))
                {
                    // Ctrl+Shift+C copies only the file name.
                    CopyWithFeedback((modifiers & ModifierKeys.Shift) != 0 ? Path.GetFileName(path) : path);
                    e.Handled = true;
                    return;
                }
            }
        }

        var titleBarAction = KeyboardShortcuts.ResolveTitleBarAction(key, modifiers);
        if (titleBarAction != TitleBarShortcutAction.None)
        {
            ExecuteTitleBarShortcut(titleBarAction);
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox) return;

        if (e.Key == System.Windows.Input.Key.Escape && CurrentTab == MainTab.About)
        {
            SelectTab(_previousTab);
            e.Handled = true;
            return;
        }

        if (CurrentTab != MainTab.Firewall) return;

        if (e.Key == System.Windows.Input.Key.Home)
        {
            DismissOpenToolTips();
            var target = (AllowedGrid.IsKeyboardFocusWithin || AllowedGrid.SelectedItem != null) ? AllowedGrid : BlockedGrid;
            if (target.Items.Count > 0) SelectAndFocusRow(target, 0);
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.End)
        {
            DismissOpenToolTips();
            var target = (BlockedGrid.IsKeyboardFocusWithin || BlockedGrid.SelectedItem != null) ? BlockedGrid : AllowedGrid;
            if (target.Items.Count > 0) SelectAndFocusRow(target, target.Items.Count - 1);
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.PageUp || e.Key == System.Windows.Input.Key.PageDown)
        {
            DismissOpenToolTips();
        }
    }

    private void ExecuteTitleBarShortcut(TitleBarShortcutAction action)
    {
        switch (action)
        {
            case TitleBarShortcutAction.ToggleAbout:
                About_Click(this, new RoutedEventArgs());
                break;
            case TitleBarShortcutAction.SelectFirewall:
                SelectTab(MainTab.Firewall);
                break;
            case TitleBarShortcutAction.SelectTraffic:
                SelectTab(MainTab.TrafficMonitor);
                break;
            case TitleBarShortcutAction.SelectConnections:
                SelectTab(MainTab.ConnectionsLog);
                break;
            case TitleBarShortcutAction.SelectStatistics:
                SelectTab(MainTab.Statistics);
                break;
            case TitleBarShortcutAction.OpenSettings:
                SelectTab(MainTab.Settings);
                break;
            case TitleBarShortcutAction.CheckOrApplyUpdate:
                if (UpdateAvailableBtn.Visibility == Visibility.Visible)
                    UpdateAvailableBtn_Click(UpdateAvailableBtn, new RoutedEventArgs());
                else
                    OpenAbout(checkUpdatesNow: true);
                break;
            case TitleBarShortcutAction.OpenNotifications:
                ShowNotifications();
                break;
            case TitleBarShortcutAction.ToggleWidget:
                WidgetBtn_Click(WidgetBtn, new RoutedEventArgs());
                break;
            case TitleBarShortcutAction.ToggleMoreMenu:
                MoreBtn_Click(MoreBtn, new RoutedEventArgs());
                break;
            case TitleBarShortcutAction.RestoreOrMinimizeWindow:
                if (WorkAreaMaximize.IsFilled(this) || WindowState == WindowState.Maximized)
                    Maximize_Click(this, new RoutedEventArgs());
                else
                    Minimize_Click(this, new RoutedEventArgs());
                break;
            case TitleBarShortcutAction.MaximizeWindow:
                if (!WorkAreaMaximize.IsFilled(this) && WindowState != WindowState.Maximized)
                    Maximize_Click(this, new RoutedEventArgs());
                break;
            case TitleBarShortcutAction.CloseWindow:
                // Same action as the X: with Send to tray on close enabled this hides
                // the window, otherwise it exits. The tray menu keeps a real Exit.
                Close();
                break;
        }
    }

    private void DataGrid_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        DismissOpenToolTips();
    }

    private static readonly DependencyPropertyKey? ToolTipIsOpenKey =
        typeof(ToolTipService).GetField("IsOpenPropertyKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as DependencyPropertyKey;

    private void DismissOpenToolTips()
    {
        try
        {
            if (ToolTipIsOpenKey == null) return;
            var cur = Mouse.DirectlyOver as DependencyObject;
            while (cur != null)
            {
                if (cur is UIElement elem)
                {
                    elem.SetValue(ToolTipIsOpenKey, false);
                }
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur);
            }
        }
        catch { }
    }
}
