using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GimboWall.Common.Backups;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.UI.Controls;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using UserControl = System.Windows.Controls.UserControl;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;
using CheckBox = System.Windows.Controls.CheckBox;
using TextBox = System.Windows.Controls.TextBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using OpenFolderDialog = Microsoft.Win32.OpenFolderDialog;

namespace GimboWall.UI.Views;

public partial class SettingsView : UserControl
{
    private const string DefaultGlobalHotkey = "Alt+Shift+W";
    private const string DefaultWidgetHotkey = "Alt+Shift+F2";

    private readonly AppSettings _s;
    private bool _loading;
    private bool _pauseSubscribed;
    private readonly Dictionary<int, string> _committedHotkeys = new();
    private TextBox? _activeHotkeyBox;

    /// <summary>A hotkey box waits for a combination: the window's own shortcuts must not take it.</summary>
    internal bool IsCapturingHotkey => _activeHotkeyBox != null;

    /// <summary>Asks the main window to register a shortcut. False means the combination is taken.</summary>
    public event Func<int, string, bool>? HotkeyChangeRequested;

    public SettingsView()
    {
        InitializeComponent();
        _s = App.Settings;
        foreach (var box in new[] { GlobalHotkeyBox, WidgetHotkeyBox })
            box.CommandBindings.Add(new CommandBinding(TextFieldContextMenu.ClearFieldCommand,
                (_, _) => ApplyPresetHotkey(box, ""),
                (_, e) => e.CanExecute = _committedHotkeys.TryGetValue(HotkeyIdFor(box), out var hotkey) && hotkey.Length > 0));
        _loading = true;

        Loaded += (_, _) =>
        {
            if (!_pauseSubscribed)
            {
                FloatingAlertsController.PauseStateChanged += OnPauseStateChanged;
                NetworkSpeedService.Instance.PreferredAdapterChanged += OnPreferredAdapterChanged;
                _pauseSubscribed = true;
            }
            if (_loading)
            {
                LoadCurrentSettings();
            }
            else
            {
                UpdatePauseUiState();
                PopulateNetworkAdapters();
            }
        };

        Unloaded += (_, _) =>
        {
            if (_pauseSubscribed)
            {
                FloatingAlertsController.PauseStateChanged -= OnPauseStateChanged;
                NetworkSpeedService.Instance.PreferredAdapterChanged -= OnPreferredAdapterChanged;
                _pauseSubscribed = false;
            }
        };
    }

    private void OnPauseStateChanged()
    {
        Dispatcher.BeginInvoke(UpdatePauseUiState);
    }

    private void OnPreferredAdapterChanged(string _)
    {
        Dispatcher.BeginInvoke(PopulateNetworkAdapters);
    }

    public void Activate()
    {
        LoadCurrentSettings();
    }

    public void Deactivate()
    {
        PromptManager.Instance.DismissPreview();
        _s.Save();
    }

    public void LoadCurrentSettings()
    {
        _loading = true;
        LangBox.SelectedIndex = _s.Language == Lang.De ? 0 : 1;
        PopulateUiScale();

        switch (_s.Theme)
        {
            case AppTheme.GimboWall:
                GimboWallCard.IsChecked = true;
                break;
            case AppTheme.Gray:
                GrayCard.IsChecked = true;
                break;
            case AppTheme.Light:
                LightCard.IsChecked = true;
                break;
            case AppTheme.Warm:
                WarmCard.IsChecked = true;
                break;
        }

        SelectPositionUi(_s.NotificationPosition);
        PopulateMonitors();
        SoundToggle.IsChecked = _s.PlaySoundOnPrompt;
        ToastAppInfoToggle.IsChecked = _s.ToastAppInfoEnabled;
        ToastInternetToggle.IsChecked = _s.ToastInternetEventsEnabled;
        ToastProtectionToggle.IsChecked = _s.ToastProtectionEventsEnabled;
        ToastAutoBlockToggle.IsChecked = _s.ToastAutoBlockEnabled;
        StartupToggle.IsChecked = _s.RunAtStartup;
        _ = RefreshStartupToggleAsync();
        StartMinimizedToggle.IsChecked = _s.StartMinimized;
        MinimizeToTrayToggle.IsChecked = _s.MinimizeToTrayOnClose;
        UpdateNotificationsToggle.IsChecked = _s.AutoCheckForUpdates;
        WinUpdateSettingToggle.IsChecked = _s.AllowWindowsUpdate;
        MsAccountToggle.IsChecked = _s.AllowMicrosoftAccount;
        LoadHotkeyBox(GlobalHotkeyBox, GlobalHotkeyService.MainHotkeyId, _s.GlobalHotkey);
        LoadHotkeyBox(WidgetHotkeyBox, GlobalHotkeyService.WidgetHotkeyId, _s.WidgetHotkey);
        AutoBlockToggle.IsChecked = _s.PopupAutoBlockEnabled;
        PopulateAutoBlockWait();
        PopulateReminder();
        PopulateUploadAlert();
        UpdateAutoBlockUiState();
        AutoBackupToggle.IsChecked = _s.AutoBackupEnabled;
        AutoCleanupToggle.IsChecked = _s.AutoCleanupEnabled;
        PopulateBackupFrequency();
        PopulateBackupRetention();
        BackupFolderBox.Text = ConfiguredBackupFolder();
        BackupFolderErrorLbl.Visibility = Visibility.Collapsed;
        BackupFeedbackLbl.Visibility = Visibility.Collapsed;
        // UpdateTexts also refreshes the pause banner and the backup state.
        UpdateTexts();
        _loading = false;
    }

    /// <summary>The task lookup (COM, schtasks) can take seconds, so it runs off the UI thread.</summary>
    private async Task RefreshStartupToggleAsync()
    {
        var shown = StartupToggle.IsChecked;
        var enabled = await StartupHelper.IsStartupEnabledAsync();
        if (StartupToggle.IsChecked != shown) return; // the user clicked meanwhile
        StartupToggle.IsChecked = enabled;
        UpdateStartupTogglesState();
    }

    public void NotifyBackupStatusChanged()
    {
        Dispatcher.BeginInvoke(UpdateBackupUiState);
    }

    private void UpdatePauseUiState()
    {
        var desc = FloatingAlertsController.GetPausedBannerDescription(_s);
        bool paused = !string.IsNullOrEmpty(desc);

        ToastPausedBanner.Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
        if (paused)
        {
            ToastPausedTitleLbl.Text = Strings.T("FloatingAlertsPausedBannerTitle");
            ToastPausedDescLbl.Text = desc;
            ResumeToastBtn.Content = Strings.T("ResumeNow");
        }

        ToastTogglesPanel.IsEnabled = !paused;
        ToastTogglesPanel.Opacity = paused ? 0.5 : 1.0;
    }

    private void ResumeToastBtn_Click(object sender, RoutedEventArgs e)
    {
        FloatingAlertsController.Resume();
    }

    public void RefreshLanguage()
    {
        UpdateTexts();
    }

    private void SelectPositionUi(PopupPosition position)
    {
        var dotInactiveBrush = new SolidColorBrush(WpfColor.FromArgb(64, 128, 128, 128));

        var blocks = new[]
        {
            (PosBlock_TopLeft, PosDot_TopLeft, PopupPosition.TopLeft),
            (PosBlock_TopCenter, PosDot_TopCenter, PopupPosition.TopCenter),
            (PosBlock_TopRight, PosDot_TopRight, PopupPosition.TopRight),
            (PosBlock_Left, PosDot_Left, PopupPosition.Left),
            (PosBlock_Right, PosDot_Right, PopupPosition.Right),
            (PosBlock_BottomLeft, PosDot_BottomLeft, PopupPosition.BottomLeft),
            (PosBlock_BottomCenter, PosDot_BottomCenter, PopupPosition.BottomCenter),
            (PosBlock_BottomRight, PosDot_BottomRight, PopupPosition.BottomRight)
        };

        foreach (var (block, dot, pos) in blocks)
        {
            if (block is null || dot is null) continue;
            if (pos == position)
            {
                // Resource references follow a later theme switch.
                block.SetResourceReference(System.Windows.Controls.Border.BorderBrushProperty, "AccentBrush");
                block.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "AccentGlowBrush");
                dot.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "AccentBrush");
            }
            else
            {
                // Back to the style, whose hover color a value set here would outrank.
                block.ClearValue(System.Windows.Controls.Border.BorderBrushProperty);
                block.ClearValue(System.Windows.Controls.Border.BackgroundProperty);
                dot.Background = dotInactiveBrush;
            }
        }
    }

    private void PositionBlock_Click(object sender, MouseButtonEventArgs e) => SelectPosition(sender);

    private void PositionBlock_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Space or Key.Enter)) return;
        e.Handled = true;
        SelectPosition(sender);
    }

    private void SelectPosition(object sender)
    {
        if (sender is not FrameworkElement el || el.Tag is not string tag) return;
        if (!Enum.TryParse<PopupPosition>(tag, out var selected)) return;

        _s.NotificationPosition = selected;
        _s.Save();
        SelectPositionUi(selected);
        TriggerPreviewPopup();
    }

    private void PopulateMonitors()
    {
        var wasLoading = _loading;
        _loading = true;
        MonBox.Items.Clear();
        MonBox.Items.Add(new ComboBoxItem { Content = Strings.T("AutomaticMonitor"), Tag = -1 });

        var screens = PopupWindowHelper.GetSortedScreens();
        for (int i = 0; i < screens.Length; i++)
        {
            var scr = screens[i];
            var label = scr.Primary
                ? $"{Strings.T("PrimaryMonitor")} ({scr.Bounds.Width}x{scr.Bounds.Height})"
                : $"{string.Format(Strings.T("MonitorN"), i + 1)} ({scr.Bounds.Width}x{scr.Bounds.Height})";

            MonBox.Items.Add(new ComboBoxItem { Content = label, Tag = i });
        }

        int targetIndex = 0;
        for (int i = 0; i < MonBox.Items.Count; i++)
        {
            if (MonBox.Items[i] is ComboBoxItem cbi && cbi.Tag is int tag && tag == _s.NotificationMonitor)
            {
                targetIndex = i;
                break;
            }
        }
        MonBox.SelectedIndex = targetIndex;
        _loading = wasLoading;
    }

    private void LoadHotkeyBox(TextBox box, int id, string hotkey)
    {
        _committedHotkeys[id] = hotkey;
        box.Text = GlobalHotkeyService.FormatDisplay(hotkey);
        if (id == GlobalHotkeyService.WidgetHotkeyId) WidgetHotkeyErrorLbl.Visibility = Visibility.Collapsed;
        else GlobalHotkeyErrorLbl.Visibility = Visibility.Collapsed;
    }

    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_loading || sender is not TextBox box) return;

        _activeHotkeyBox = box;
        box.Text = Strings.T("GlobalHotkeyCaptureHint");
        box.SelectAll();
    }

    private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box || !ReferenceEquals(box, _activeHotkeyBox)) return;

        _activeHotkeyBox = null;
        box.Text = GlobalHotkeyService.FormatDisplay(_committedHotkeys[HotkeyIdFor(box)]);
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || !ReferenceEquals(box, _activeHotkeyBox)) return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        // Tab moves on, as everywhere: the box would keep the keyboard for good.
        if (key == Key.Tab && (Keyboard.Modifiers & ~ModifierKeys.Shift) == 0) return;
        e.Handled = true;
        if (key == Key.Escape)
        {
            Keyboard.ClearFocus();
            return;
        }

        if (key == Key.None) return;

        var modifier = GlobalHotkeyService.GetModifier(key);
        var modifiers = Keyboard.Modifiers | modifier;
        if (modifier != ModifierKeys.None)
        {
            UpdateHotkeyPreview(modifiers);
            return;
        }

        var candidate = GlobalHotkeyService.FormatHotkey(modifiers, key);
        box.Text = candidate;
        if (modifiers == ModifierKeys.None) return;

        TryApplyHotkey(box, candidate);
        Keyboard.ClearFocus();
    }

    /// <summary>A combination registered already, which Windows sent to the main window instead of the box waiting for one.</summary>
    internal void CaptureRegistered(string hotkey)
    {
        if (_activeHotkeyBox is not { } box) return;
        if (hotkey.Length > 0) TryApplyHotkey(box, hotkey);
        Keyboard.ClearFocus();
    }

    private void HotkeyBox_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (_activeHotkeyBox == null) return;

        var modifier = GlobalHotkeyService.GetModifier(e.Key == Key.System ? e.SystemKey : e.Key);
        if (modifier == ModifierKeys.None) return;

        UpdateHotkeyPreview(Keyboard.Modifiers & ~modifier);
        e.Handled = true;
    }

    private void GlobalHotkeyResetBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(GlobalHotkeyBox, DefaultGlobalHotkey);

    private void GlobalHotkeyClearBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(GlobalHotkeyBox, "");

    private void WidgetHotkeyResetBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(WidgetHotkeyBox, DefaultWidgetHotkey);

    private void WidgetHotkeyClearBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(WidgetHotkeyBox, "");

    private void ApplyPresetHotkey(TextBox box, string hotkey)
    {
        if (TryApplyHotkey(box, hotkey))
            box.Text = GlobalHotkeyService.FormatDisplay(hotkey);
    }

    /// <summary>Sends the captured combination to the main window, which registers and persists it; a rejected one keeps the previous and shows the error.</summary>
    private bool TryApplyHotkey(TextBox box, string hotkey)
    {
        var id = HotkeyIdFor(box);
        var error = id == GlobalHotkeyService.WidgetHotkeyId ? WidgetHotkeyErrorLbl : GlobalHotkeyErrorLbl;

        if (HotkeyChangeRequested?.Invoke(id, hotkey) == false)
        {
            box.Text = GlobalHotkeyService.FormatDisplay(_committedHotkeys[id]);
            error.Text = Strings.T("GlobalHotkeyUnavailable");
            error.Visibility = Visibility.Visible;
            return false;
        }

        _committedHotkeys[id] = hotkey;
        if (id == GlobalHotkeyService.WidgetHotkeyId) _s.WidgetHotkey = hotkey;
        else _s.GlobalHotkey = hotkey;

        error.Visibility = Visibility.Collapsed;
        return true;
    }

    private int HotkeyIdFor(TextBox box) =>
        ReferenceEquals(box, WidgetHotkeyBox) ? GlobalHotkeyService.WidgetHotkeyId : GlobalHotkeyService.MainHotkeyId;

    private void UpdateHotkeyPreview(ModifierKeys modifiers)
    {
        if (_activeHotkeyBox == null) return;

        _activeHotkeyBox.Text = modifiers == ModifierKeys.None
            ? Strings.T("GlobalHotkeyCaptureHint")
            : GlobalHotkeyService.FormatHotkey(modifiers, Key.None) + " + ...";
    }

    private void UpdateStartupTogglesState()
    {
        var startupOn = StartupToggle.IsChecked == true;
        StartMinimizedRow.IsEnabled = startupOn;
        StartMinimizedRow.Opacity = startupOn ? 1.0 : 0.45;
    }

    private void UpdateTexts()
    {
        var de = Strings.Current == Lang.De;
        TitleLbl.Text = Strings.T("NavSettings");
        SubtitleLbl.Text = Strings.T("SettingsSubtitle");
        TabGeneral.Header = Strings.T("SettingsTabGeneral");
        TabPrompts.Header = Strings.T("SettingsTabPrompts");
        TabAlerts.Header = Strings.T("SettingsTabAlerts");
        TabSystem.Header = Strings.T("SystemHeader");
        TabBackups.Header = Strings.T("SecBackups");
        SecGeneralLbl.Text = de ? "Allgemein und Aussehen" : "General & Appearance";
        LangLbl.Text = de ? "Sprache der Oberfläche" : "Interface Language";
        LangDescLbl.Text = de ? "Sprache für Fenster, Hinweise, Menüs und Messwerte." : "Language used in windows, alerts, menus, and metrics.";
        UiScaleLbl.Text = Strings.T("UiScaleTitle");
        UiScaleDescLbl.Text = Strings.T("UiScaleDesc");
        PopulateUiScale();
        ThemeLbl.Text = de ? "Design" : "Application Theme";
        ThemeSubLbl.Text = de ? "Wähle das Aussehen von Gimbo Wall." : "Choose the signature visual appearance of Gimbo Wall.";

        GimboWallCard.RefreshCaption("Gimbo Wall");
        GrayCard.RefreshCaption(de ? "Grau" : "Gray");
        LightCard.RefreshCaption(de ? "Hell" : "Light");
        WarmCard.RefreshCaption("Warm");

        InstantChangeLbl.Text = de ? "Wirkt sofort, ohne Neustart." : "Applied instantly without needing to restart the app.";
        SecLocationLbl.Text = Strings.T("SettingsPositionHdr");
        PermPromptsHdrLbl.Text = Strings.T("SettingsPermissionPromptsHdr");
        PermPromptsNoteLbl.Text = Strings.T("SettingsPermissionPromptsNote");
        PosTitleLbl.Text = Strings.T("NotificationPosition");
        PosDescLbl.Text = Strings.T("PosDesc");
        MonTitleLbl.Text = Strings.T("NotificationMonitor");
        MonDescLbl.Text = Strings.T("MonDesc");
        SoundTitleLbl.Text = Strings.T("PromptSoundToggle");
        SoundDescLbl.Text = Strings.T("PromptSoundDesc");
        SoundChoiceLbl.Text = Strings.T("SoundChoice");
        PreviewSoundBtn.ToolTip = Strings.T("PreviewSound");
        TestTitleLbl.Text = Strings.T("TestNotification");
        TestDescLbl.Text = Strings.T("TestNotifDesc");
        ToastHdrLbl.Text = Strings.T("ToastNotificationsHdr");
        ToastNoteLbl.Text = Strings.T("ToastNotificationsNote");
        ToastAppInfoTitleLbl.Text = Strings.T("ToastAppInfoTitle");
        ToastAppInfoDescLbl.Text = Strings.T("ToastAppInfoDesc");
        ToastInternetTitleLbl.Text = Strings.T("ToastInternetTitle");
        ToastInternetDescLbl.Text = Strings.T("ToastInternetDesc");
        ToastProtectionTitleLbl.Text = Strings.T("ToastProtectionTitle");
        ToastProtectionDescLbl.Text = Strings.T("ToastProtectionDesc");
        ToastAutoBlockTitleLbl.Text = Strings.T("ToastAutoBlockTitle");
        ToastAutoBlockDescLbl.Text = Strings.T("ToastAutoBlockDesc");
        NetworkAdapterTitleLbl.Text = Strings.T("NetworkAdapter");
        NetworkAdapterDescLbl.Text = Strings.T("NetworkAdapterDesc");
        SecSystemLbl.Text = Strings.T("SystemHeader");
        StartupTitleLbl.Text = Strings.T("RunAtStartup");
        StartupDescLbl.Text = Strings.T("RunAtStartupDesc");
        StartMinimizedTitleLbl.Text = Strings.T("StartMinimized");
        StartMinimizedDescLbl.Text = Strings.T("StartMinimizedDesc");
        MinimizeToTrayTitleLbl.Text = Strings.T("MinimizeToTrayOnClose");
        MinimizeToTrayDescLbl.Text = Strings.T("MinimizeToTrayOnCloseDesc");
        SecUpdateLbl.Text = Strings.T("UpdateGroupTitle");
        RenderUpdateState();
        BuildChangelog();
        UpdateNotificationsTitleLbl.Text = Strings.T("AutoUpdateTitle");
        UpdateNotificationsDescLbl.Text = Strings.T("AutoUpdateDesc");
        GlobalHotkeyTitleLbl.Text = Strings.T("GlobalHotkeyTitle");
        GlobalHotkeyDescLbl.Text = Strings.T("GlobalHotkeyDesc");
        GlobalHotkeyResetBtn.Content = Strings.T("GlobalHotkeyReset");
        GlobalHotkeyClearBtn.Content = Strings.T("GlobalHotkeyClear");
        GlobalHotkeyResetBtn.ToolTip = Strings.T("GlobalHotkeyReset");
        GlobalHotkeyClearBtn.ToolTip = Strings.T("GlobalHotkeyClear");
        GlobalHotkeyBox.ToolTip = Strings.T("GlobalHotkeyCaptureHint");
        System.Windows.Automation.AutomationProperties.SetName(GlobalHotkeyBox, Strings.T("GlobalHotkeyTitle"));
        WidgetHotkeyTitleLbl.Text = Strings.T("WidgetHotkeyTitle");
        WidgetHotkeyDescLbl.Text = Strings.T("WidgetHotkeyDesc");
        WidgetHotkeyResetBtn.Content = Strings.T("GlobalHotkeyReset");
        WidgetHotkeyClearBtn.Content = Strings.T("GlobalHotkeyClear");
        WidgetHotkeyResetBtn.ToolTip = Strings.T("GlobalHotkeyReset");
        WidgetHotkeyClearBtn.ToolTip = Strings.T("GlobalHotkeyClear");
        WidgetHotkeyBox.ToolTip = Strings.T("GlobalHotkeyCaptureHint");
        System.Windows.Automation.AutomationProperties.SetName(WidgetHotkeyBox, Strings.T("WidgetHotkeyTitle"));
        AutoBlockWaitLbl.Text = Strings.T("PopupAutoBlockWait");
        AutoBlockWaitDescLbl.Text = Strings.T("PopupAutoBlockWaitDesc");
        UploadAlertTitleLbl.Text = Strings.T("UploadAlertTitle");
        UploadAlertDescLbl.Text = Strings.T("UploadAlertDesc");
        ReminderTitleLbl.Text = Strings.T("PromptReminderTitle");
        ReminderDescLbl.Text = Strings.T("PromptReminderDesc");
        ClearAllTitleLbl.Text = Strings.T("ClearAllRules");
        ClearAllDescLbl.Text = Strings.T("ClearAllRulesDesc");
        ClearAllBtn.Content = Strings.T("ClearAllRulesShort");
        ResetSettingsTitleLbl.Text = Strings.T("ResetSettingsTitle");
        ResetSettingsDescLbl.Text = Strings.T("ResetSettingsDesc");
        ResetSettingsBtn.Content = Strings.T("ResetSettingsBtn");
        PreviewBtn.Content = Strings.T("PreviewPopup");

        SecBackupsLbl.Text = Strings.T("SecBackups");
        AutoBackupTitleLbl.Text = Strings.T("AutoBackupEnabled");
        AutoBackupDescLbl.Text = Strings.T("AutoBackupEnabledDesc");
        BackupFreqLbl.Text = Strings.T("AutoBackupFreq");
        BackupFreqDescLbl.Text = Strings.T("AutoBackupFreqDesc");
        BackupRetentionLbl.Text = Strings.T("BackupRetentionCount");
        BackupRetentionDescLbl.Text = Strings.T("BackupRetentionCountDesc");
        BackupFolderTitleLbl.Text = Strings.T("BackupFolder");
        BackupFolderDescLbl.Text = Strings.T("BackupFolderDesc");
        BackupFolderBrowseBtn.Content = Strings.T("BackupFolderBrowse");
        BackupFolderOpenBtn.Content = Strings.T("BackupFolderOpen");
        BackupFolderResetBtn.Content = Strings.T("BackupFolderReset");
        BackupNowBtn.Content = Strings.T("BackupNowBtn");
        BackupRestoreBtn.Content = Strings.T("BackupRestoreBtn");

        UpdateSoundUiState();
        UpdateStartupTogglesState();
        PopulateMonitors();
        PopulateAutoBlockWait();
        PopulateReminder();
        PopulateUploadAlert();
        UpdateAutoBlockUiState();
        PopulateNetworkAdapters();
        PopulateBackupFrequency();
        PopulateBackupRetention();
        UpdatePauseUiState();
        UpdateBackupUiState();

        SecCleanupLbl.Text = Strings.T("SecCleanup");
        SecWinServicesLbl.Text = Strings.T("SecWinServices");
        WinUpdateTitleLbl.Text = Strings.T("WindowsUpdate");
        WinUpdateDescLbl.Text = Strings.T("WinUpdateDesc");
        MsAccountTitleLbl.Text = Strings.T("MsAccountServices");
        MsAccountDescLbl.Text = Strings.T("MsAccountServicesDesc");
        WinServicesAlwaysLbl.Text = Strings.T("WinServicesAlways");
        System.Windows.Automation.AutomationProperties.SetName(WinUpdateSettingToggle, Strings.T("WindowsUpdate"));
        System.Windows.Automation.AutomationProperties.SetName(MsAccountToggle, Strings.T("MsAccountServices"));
        CleanupRulesTitleLbl.Text = Strings.T("CleanupRulesTitle");
        CleanupShowBtn.Content = Strings.T("CleanupShow");
        CleanupRemoveBtn.Content = Strings.T("CleanupRemove");
        AutoCleanupTitleLbl.Text = Strings.T("AutoCleanupTitle");
        AutoCleanupDescLbl.Text = Strings.T("AutoCleanupDesc");
        CleanupNotifTitleLbl.Text = Strings.T("CleanupNotifTitle");
        CleanupNotifBtn.Content = Strings.T("CleanupRemove");
        CleanupLogTitleLbl.Text = Strings.T("CleanupLogTitle");
        CleanupLogBtn.Content = Strings.T("CleanupLogClear");
        RefreshCleanupState();
    }

    private int _cleanupVersion;

    /// <summary>Counts what can be cleaned up off the UI thread: one file lookup per rule and notification.</summary>
    internal async void RefreshCleanupState()
    {
        if (Window.GetWindow(this) is not MainWindow mw) return;
        var version = ++_cleanupVersion;
        var rules = mw.RulesSnapshot;
        var notifications = mw.Notifications.All;
        try
        {
            var (scan, notes, log) = await Task.Run(() =>
                (RuleCleanup.Scan(rules), RuleCleanup.CountNotificationsOfMissingPrograms(notifications), BlockedLog.Info()));
            if (version == _cleanupVersion) ShowCleanupState(scan.Missing.Count, scan.Unavailable, notes, log.Bytes, log.Oldest);
        }
        catch (Exception ex)
        {
            App.LogError("CleanupState", ex);
        }
    }

    internal void ShowCleanupState(int missing, int unavailable, int notifications, long logBytes, DateTime? logOldest)
    {
        CleanupRulesDescLbl.Text = missing switch
        {
            0 => Strings.T("CleanupRulesNone"),
            1 => Strings.T("CleanupRulesFoundOne"),
            _ => Strings.T("CleanupRulesFound", missing),
        };
        CleanupRulesAwayLbl.Text = unavailable == 1 ? Strings.T("CleanupRulesAwayOne") : Strings.T("CleanupRulesAway", unavailable);
        CleanupRulesAwayLbl.Visibility = unavailable > 0 ? Visibility.Visible : Visibility.Collapsed;
        CleanupShowBtn.Visibility = CleanupRemoveBtn.Visibility = missing > 0 ? Visibility.Visible : Visibility.Collapsed;

        CleanupNotifDescLbl.Text = notifications switch
        {
            0 => Strings.T("CleanupNone"),
            1 => Strings.T("CleanupNotifFoundOne"),
            _ => Strings.T("CleanupNotifFound", notifications),
        };
        CleanupNotifBtn.Visibility = notifications > 0 ? Visibility.Visible : Visibility.Collapsed;

        var size = NetworkSpeedService.FormatBytes(logBytes);
        var days = logOldest is { } oldest ? Math.Max(1, (int)Math.Ceiling((DateTime.Now - oldest).TotalDays)) : 1;
        CleanupLogDescLbl.Text = logBytes == 0 ? Strings.T("CleanupLogEmpty")
            : days == 1 ? Strings.T("CleanupLogSizeOne", size) : Strings.T("CleanupLogSize", size, days);
        CleanupLogBtn.Visibility = logBytes > 0 ? Visibility.Visible : Visibility.Collapsed;

        CleanupLastLbl.Text = _s.LastCleanupUtc is not { } last ? Strings.T("CleanupLastNever")
            : Strings.T(_s.LastCleanupRemoved == 1 ? "CleanupLastOne" : "CleanupLast",
                last.ToLocalTime().ToString("g", LogStats.UiCulture), _s.LastCleanupRemoved);
    }

    private void CleanupShowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow mw) mw.ShowMissingRules();
    }

    private async void CleanupRemoveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow mw) return;
        CleanupRemoveBtn.IsEnabled = false;
        try { await mw.RemoveMissingRulesAsync(); }
        finally { CleanupRemoveBtn.IsEnabled = true; }
        RefreshCleanupState();
    }

    private async void CleanupNotifBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow mw) return;
        CleanupNotifBtn.IsEnabled = false;
        try { await Task.Run(() => RuleCleanup.RemoveNotificationsOfMissingPrograms(mw.Notifications)); }
        finally { CleanupNotifBtn.IsEnabled = true; }
        RefreshCleanupState();
    }

    private void CleanupLogBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ConnectionsLogView.ConfirmAndClearLog(Window.GetWindow(this))) RefreshCleanupState();
    }

    private void AutoCleanupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.AutoCleanupEnabled = AutoCleanupToggle.IsChecked == true;
        _s.Save();
    }

    private void UpdateSoundUiState()
    {
        var soundOn = _s.PlaySoundOnPrompt;
        SoundToggle.IsChecked = soundOn;
        CustomSoundRow.IsEnabled = soundOn;
        CustomSoundRow.Opacity = soundOn ? 1.0 : 0.45;

        var wasLoading = _loading;
        _loading = true;
        SoundBox.Items.Clear();
        foreach (var (key, nameKey) in PromptSoundService.Tones)
            SoundBox.Items.Add(new ComboBoxItem { Content = Strings.T(nameKey), Tag = key });
        var hasFile = PromptSoundService.TrustedCustomSound(_s.CustomSoundPath) != null;
        if (hasFile)
            SoundBox.Items.Add(new ComboBoxItem { Content = string.Format(Strings.T("SoundOwnFile"), Path.GetFileName(_s.CustomSoundPath)), Tag = SoundFileTag });
        SoundBox.Items.Add(new ComboBoxItem { Content = Strings.T("SoundPickFile"), Tag = SoundPickTag });

        var want = hasFile ? SoundFileTag : PromptSoundService.Normalize(_s.PromptSound);
        SoundBox.SelectedItem = SoundBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == want) ?? SoundBox.Items[0];
        _loading = wasLoading;
    }

    private void SoundToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.PlaySoundOnPrompt = SoundToggle.IsChecked == true;
        _s.Save();
        UpdateSoundUiState();
    }

    private void ToastToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.ToastAppInfoEnabled = ToastAppInfoToggle.IsChecked == true;
        _s.ToastInternetEventsEnabled = ToastInternetToggle.IsChecked == true;
        _s.ToastProtectionEventsEnabled = ToastProtectionToggle.IsChecked == true;
        _s.ToastAutoBlockEnabled = ToastAutoBlockToggle.IsChecked == true;
        _s.Save();
    }

    private const string SoundFileTag = "file";
    private const string SoundPickTag = "pick";

    private void SoundBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SoundBox.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        if (tag == SoundFileTag) return;
        if (tag == SoundPickTag)
        {
            var before = _s.CustomSoundPath;
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Strings.T("CustomSound"),
                Filter = Strings.T("SoundFilter"),
                CheckFileExists = true
            };
            if (dlg.ShowDialog(Window.GetWindow(this)) == true)
            {
                var copy = PromptSoundService.ImportCustomSound(dlg.FileName);
                if (copy != null) _s.CustomSoundPath = copy;
                else ConfirmDialog.Show(Window.GetWindow(this), Strings.T("CustomSound"), Strings.T("CustomSoundRejected"), Strings.T("Ok"), null, ConfirmIconType.Warning);
            }
            if (_s.CustomSoundPath == before)
            {
                UpdateSoundUiState(); // cancelled or refused: the list goes back, and nothing new to hear
                return;
            }
        }
        else
        {
            _s.CustomSoundPath = null;
            _s.PromptSound = tag;
        }
        _s.Save();
        UpdateSoundUiState();
        PromptSoundService.PreviewSound(_s.CustomSoundPath, _s.PromptSound);
    }


    private void PreviewSound_Click(object sender, RoutedEventArgs e)
    {
        PromptSoundService.PreviewSound(_s.CustomSoundPath, _s.PromptSound);
    }

    private async void ClearAllRules_Click(object sender, RoutedEventArgs e)
    {
        var parentWindow = Window.GetWindow(this);
        var dlg = new ConfirmDialog(Strings.T("ClearAllRules"), Strings.T("ClearAllRulesConfirm"), Strings.T("ClearAllRulesShort"), Strings.T("Cancel"), ConfirmIconType.Trash) { Owner = parentWindow };
        if (dlg.ShowDialog() == true)
        {
            if (parentWindow is MainWindow mw)
            {
                ClearAllBtn.IsEnabled = false;
                try { await mw.ClearAllRulesFromSettingsAsync(); }
                finally { ClearAllBtn.IsEnabled = true; }
                RefreshCleanupState();
            }
        }
    }

    private void SetRestoreButtonsEnabled(bool on) => BackupRestoreBtn.IsEnabled = ResetSettingsBtn.IsEnabled = on;

    private async void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow mw) return;
        var dlg = new ConfirmDialog(Strings.T("ResetSettingsConfirmTitle"), Strings.T("ResetSettingsConfirm"), Strings.T("ResetSettingsBtn"), Strings.T("Cancel"), ConfirmIconType.Warning) { Owner = mw };
        if (dlg.ShowDialog() != true) return;
        // Both: a restore started during the reset (or the other way round) would be turned away without a word.
        SetRestoreButtonsEnabled(false);
        try
        {
            if (!await mw.ResetSettingsAsync()) return;
        }
        finally { SetRestoreButtonsEnabled(true); }
        LoadCurrentSettings();
    }

    private async void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var enabled = StartupToggle.IsChecked == true;
        // Set before the wait: a page reloaded meanwhile shows it, and a restore finishing meanwhile is not overwritten after.
        _s.RunAtStartup = enabled;
        _s.Save();
        if (await SetStartupInBackground(enabled) is { } problem)
        {
            StartupToggle.IsChecked = false;
            _s.RunAtStartup = false;
            _s.Save();
            ConfirmDialog.Show(Window.GetWindow(this), Strings.T("UnsafeStartupLocationTitle"), Strings.T(problem), Strings.T("Ok"), null, ConfirmIconType.Warning);
        }
        UpdateStartupTogglesState();
    }

    /// <summary>Both switches locked while the task is written, so a second click waits for the result of the first.</summary>
    private async Task<string?> SetStartupInBackground(bool enabled)
    {
        var minimized = _s.StartMinimized;
        StartupToggle.IsEnabled = false;
        StartMinimizedRow.IsEnabled = false;
        try { return await StartupHelper.SetStartupEnabledAsync(enabled, minimized); }
        finally
        {
            StartupToggle.IsEnabled = true;
            UpdateStartupTogglesState();
        }
    }

    /// <summary>With the date once it was not today: "at 14:30" read like today a week later.</summary>
    internal static string LastCheckedText(DateTime at, DateTime now) => at.Date == now.Date
        ? Strings.T("UpdateLastChecked", at.ToString("t", LogStats.UiCulture))
        : Strings.T("UpdateLastCheckedOn", at.ToString("g", LogStats.UiCulture));

    private async void StartMinimizedToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.StartMinimized = StartMinimizedToggle.IsChecked == true;
        _s.Save();
        if (StartupToggle.IsChecked == true)
        {
            if (await SetStartupInBackground(true) is { } problem)
                ConfirmDialog.Show(Window.GetWindow(this), Strings.T("UnsafeStartupLocationTitle"), Strings.T(problem), Strings.T("Ok"), null, ConfirmIconType.Warning);
        }
    }

    private void MinimizeToTrayToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.MinimizeToTrayOnClose = MinimizeToTrayToggle.IsChecked == true;
        _s.Save();
        if (Window.GetWindow(this) is MainWindow mw)
        {
            mw.UpdateCloseButtonTooltip();
        }
    }

    internal Func<Task<UpdateCheckResult>>? CheckForUpdates { get; set; }
    internal Func<bool>? OpenPendingUpdate { get; set; }
    private UpdateCheckResult? _updateResult;
    private DateTime? _updateCheckedAt;
    private bool _updateChecking;

    internal void ApplyUpdateResult(UpdateCheckResult result)
    {
        _updateResult = result;
        _updateCheckedAt = DateTime.Now;
        RenderUpdateState();
    }

    private async void CheckUpdatesBtn_Click(object sender, RoutedEventArgs e)
    {
        // An update that is already known opens the update card with download and install.
        if (_updateResult?.IsUpdateAvailable == true && OpenPendingUpdate?.Invoke() == true) return;
        if (_updateChecking || CheckForUpdates is not { } check) return;
        _updateChecking = true;
        RenderUpdateState();
        try
        {
            ApplyUpdateResult(await check());
        }
        catch (Exception ex)
        {
            App.LogError(nameof(CheckUpdatesBtn_Click), ex);
            ApplyUpdateResult(UpdateService.CheckFailed("UpdateCheckConnectionError"));
        }
        finally
        {
            _updateChecking = false;
            RenderUpdateState();
        }
    }

    private void RenderUpdateState()
    {
        UpdateVersionLbl.Text = "Gimbo Wall " + UpdateService.GetCurrentVersionLabel();
        var result = _updateChecking ? null : _updateResult;
        var (badge, bg, fg) = result switch
        {
            null => ((string?)null, "", ""),
            { IsUpdateAvailable: true } => (Strings.T("UpdateBadgeAvailable", result.LatestVersionLabel), "SelectionBgBrush", "AccentBrush"),
            { IsCheckError: true } => (Strings.T("UpdateBadgeError"), "BadgeWarnBgBrush", "BadgeWarnFgBrush"),
            _ => (Strings.T("UpdateBadgeCurrent"), "BadgeAllowBgBrush", "BadgeAllowFgBrush")
        };
        UpdateBadge.Visibility = badge is null ? Visibility.Collapsed : Visibility.Visible;
        if (badge is not null)
        {
            UpdateBadgeText.Text = badge;
            UpdateBadge.SetResourceReference(Border.BackgroundProperty, bg);
            UpdateBadgeText.SetResourceReference(TextBlock.ForegroundProperty, fg);
        }

        UpdateStatusLbl.Text = _updateChecking ? Strings.T("CheckingUpdates")
            : result is { IsCheckError: true } ? result.StatusMessage
            : _updateCheckedAt is { } at ? LastCheckedText(at, DateTime.Now)
            : Strings.T("UpdateNotCheckedYet");
        CheckUpdatesBtn.IsEnabled = !_updateChecking;
        CheckUpdatesBtn.Content = result is { IsUpdateAvailable: true } ? Strings.T("UpdateNow") : Strings.T("CheckNow");

        bool available = result is { IsUpdateAvailable: true };
        UpdateAvailablePanel.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
        if (!available) return;
        UpdateAvailableTitle.Text = Strings.T("UpdateHighlights") + " · " + result!.LatestVersionLabel;
        var notes = ReleaseNotes.Peek(result.ReleaseNotes, Strings.Current);
        UpdateAvailableNotes.Text = string.Join("\n", notes.Select(n => "✓  " + n));
        UpdateAvailableNotes.Visibility = notes.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Only the installed version shows, folded; earlier versions sit folded under one header, each with its main points and fixes.</summary>
    private void BuildChangelog()
    {
        ChangelogPanel.Children.Clear();
        var entries = ChangelogNotes.Load(Strings.Current);
        const int shownEarlier = 5; // a long list: older versions only on request
        var earlier = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(20, 0, 0, 0) };
        var older = new StackPanel { Visibility = Visibility.Collapsed };

        // A header with an arrow that folds target in and out.
        Button Toggle(UIElement target, string text, string teaserText, double fontSize)
        {
            var arrow = new System.Windows.Shapes.Path
            {
                Width = 10, Height = 10, Margin = new Thickness(2, 0, 10, 0), Stretch = Stretch.Uniform, StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center
            }.WithResource(System.Windows.Shapes.Shape.StrokeProperty, "SubTextBrush");
            var title = new TextBlock
            {
                Text = text, FontSize = fontSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
            }.WithResource(TextBlock.ForegroundProperty, "TextBrush");
            var teaser = new TextBlock
            {
                Text = teaserText, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            }.WithResource(TextBlock.ForegroundProperty, "SubTextBrush");
            var head = new DockPanel();
            DockPanel.SetDock(arrow, Dock.Left);
            DockPanel.SetDock(title, Dock.Left);
            head.Children.Add(arrow);
            head.Children.Add(title);
            head.Children.Add(teaser);
            void SetArrow() => arrow.Data = Geometry.Parse(target.Visibility == Visibility.Visible ? "M 1 3 L 5 7 L 9 3" : "M 3 1 L 7 5 L 3 9");
            SetArrow();

            var button = new Button { Content = head, Style = (Style)FindResource("ChangelogHeaderButton") };
            System.Windows.Automation.AutomationProperties.SetName(button, text);
            button.Click += (_, _) =>
            {
                target.Visibility = target.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                SetArrow();
            };
            return button;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            bool current = i == 0;
            var panel = current ? ChangelogPanel : i <= shownEarlier ? earlier : older;
            if (i == 1)
            {
                var group = Toggle(earlier, Strings.T("ChangelogEarlier"), "  ·  " + (entries.Count - 1), 13.5);
                group.Margin = new Thickness(0, 8, 0, 0);
                ChangelogPanel.Children.Add(group);
                ChangelogPanel.Children.Add(earlier);
            }

            var body = new StackPanel { Margin = new Thickness(26, 2, 0, current ? 0 : 8), Visibility = Visibility.Collapsed };
            foreach (var point in entry.Points)
                body.Children.Add(new TextBlock
                {
                    Text = "✓  " + point, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2)
                }.WithResource(TextBlock.ForegroundProperty, "TextBrush"));
            if (entry.Fixes.Length > 0)
            {
                body.Children.Add(new TextBlock
                {
                    Text = Strings.T(entry.Fixes.Length == 1 ? "ChangelogFixesOne" : "ChangelogFixes", entry.Fixes.Length),
                    FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2)
                }.WithResource(TextBlock.ForegroundProperty, "SubTextBrush"));
                foreach (var fix in entry.Fixes)
                    body.Children.Add(new TextBlock
                    {
                        Text = "•  " + fix, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1)
                    }.WithResource(TextBlock.ForegroundProperty, "SubTextBrush"));
            }

            panel.Children.Add(Toggle(body,
                current ? Strings.T("ChangelogCurrent", entry.Version) : entry.Version,
                current || entry.Points.Length == 0 ? "" : "  ·  " + entry.Points[0],
                current ? 13.5 : 13));
            panel.Children.Add(body);
        }
        if (older.Children.Count == 0) return;

        var hidden = entries.Count - 1 - shownEarlier;
        string More() => Strings.T(hidden == 1 ? "ChangelogShowOlderOne" : "ChangelogShowOlder", hidden);
        var label = new TextBlock { Text = More(), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(22, 4, 0, 0) }
            .WithResource(TextBlock.ForegroundProperty, "AccentBrush");
        var more = new Button { Content = label, Style = (Style)FindResource("ChangelogHeaderButton") };
        more.Click += (_, _) =>
        {
            var open = older.Visibility != Visibility.Visible;
            older.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            label.Text = open ? Strings.T("ChangelogShowLess") : More();
        };
        earlier.Children.Add(older);
        earlier.Children.Add(more);
    }

    private void WinServiceToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || Window.GetWindow(this) is not MainWindow mw) return;
        mw.SetWindowsServiceAccess(WinUpdateSettingToggle.IsChecked == true, MsAccountToggle.IsChecked == true);
    }

    private void UpdateNotificationsToggle_Click(object sender, RoutedEventArgs e)
    {
        _s.AutoCheckForUpdates = UpdateNotificationsToggle.IsChecked == true;
        _s.Save();
    }

    private static readonly (int Seconds, string Key)[] AutoBlockWaitOptions =
    {
        (30, "PopupAutoBlock30s"),
        (60, "PopupAutoBlock1m"),
        (120, "PopupAutoBlock2m"),
        (300, "PopupAutoBlock5m"),
        (600, "PopupAutoBlock10m"),
        (900, "PopupAutoBlock15m"),
        (1800, "PopupAutoBlock30m"),
        (3600, "PopupAutoBlock1h"),
        (0, "PopupAutoBlockUnlimited")
    };

    private static readonly (int Minutes, string Key)[] ReminderOptions =
        [(0, "PromptReminderNextTry"), (5, "PopupAutoBlock5m"), (15, "PopupAutoBlock15m"), (30, "PopupAutoBlock30m"), (60, "PopupAutoBlock1h")];

    private void PopulateReminder()
    {
        var wasLoading = _loading;
        _loading = true;
        ReminderBox.Items.Clear();
        foreach (var (minutes, key) in ReminderOptions)
        {
            var text = minutes == 0 ? Strings.T(key) : string.Format(Strings.T("PromptReminderAfter"), Strings.T(key));
            ReminderBox.Items.Add(new ComboBoxItem { Content = text, Tag = minutes });
        }
        var index = Array.FindIndex(ReminderOptions, o => o.Minutes == _s.PromptReminderMinutes);
        ReminderBox.SelectedIndex = index >= 0 ? index : 0;
        _loading = wasLoading;
    }

    private void ReminderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ReminderBox.SelectedItem is not ComboBoxItem { Tag: int minutes }) return;
        _s.PromptReminderMinutes = minutes;
        _s.Save();
    }

    private static readonly int[] UploadAlertOptions = [0, 1, 5, 10, 20, 50];

    private void PopulateUploadAlert()
    {
        var wasLoading = _loading;
        _loading = true;
        UploadAlertBox.Items.Clear();
        // A value from an edited file or a later version stays and is shown.
        foreach (var gb in UploadAlertOptions.Append(_s.UploadAlertGb).Distinct().Order())
        {
            var item = new ComboBoxItem { Content = gb == 0 ? Strings.T("UploadAlertOff") : Strings.T("UploadAlertFrom", gb), Tag = gb };
            UploadAlertBox.Items.Add(item);
            if (gb == _s.UploadAlertGb) UploadAlertBox.SelectedItem = item;
        }
        _loading = wasLoading;
    }

    private void UploadAlertBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || UploadAlertBox.SelectedItem is not ComboBoxItem { Tag: int gb }) return;
        _s.UploadAlertGb = gb;
        _s.Save();
    }

    private void PopulateAutoBlockWait()
    {
        var wasLoading = _loading;
        _loading = true;
        AutoBlockWaitBox.Items.Clear();
        foreach (var (secs, key) in AutoBlockWaitOptions)
            AutoBlockWaitBox.Items.Add(new ComboBoxItem { Content = Strings.T(key), Tag = secs });

        var want = _s.PopupAutoBlockSeconds;
        int best = 3;
        int bestDiff = int.MaxValue;
        for (int i = 0; i < AutoBlockWaitBox.Items.Count; i++)
        {
            if (AutoBlockWaitBox.Items[i] is not ComboBoxItem { Tag: int secs }) continue;
            var d = Math.Abs(secs - want);
            if (d >= bestDiff) continue;
            bestDiff = d;
            best = i;
        }
        AutoBlockWaitBox.SelectedIndex = best;
        _loading = wasLoading;
    }

    private void UpdateAutoBlockUiState()
    {
        // Blocking on timeout needs a time limit; with "no limit" the prompt waits for the user.
        var limited = _s.PopupAutoBlockSeconds > 0;
        AutoBlockRow.IsEnabled = limited;
        AutoBlockRow.Opacity = limited ? 1 : 0.45;
        AutoBlockTitleLbl.Text = Strings.T("PopupAutoBlock");
        AutoBlockDescLbl.Text = Strings.T(limited ? "PopupAutoBlockDesc" : "PopupAutoBlockNeedsLimit");

        var autoBlocks = limited && _s.PopupAutoBlockEnabled;
        ToastAutoBlockRow.IsEnabled = autoBlocks;
        ToastAutoBlockRow.Opacity = autoBlocks ? 1 : 0.45;
    }

    private void AutoBlockToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.PopupAutoBlockEnabled = AutoBlockToggle.IsChecked == true;
        _s.Save();
        UpdateAutoBlockUiState();
    }

    private void AutoBlockWaitBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (AutoBlockWaitBox.SelectedItem is ComboBoxItem { Tag: int secs })
        {
            _s.PopupAutoBlockSeconds = secs;
            _s.Save();
            UpdateAutoBlockUiState();
        }
    }

    private void TriggerPreviewPopup()
    {
        PromptManager.Instance.ShowPreview(_s.NotificationPosition, _s.NotificationMonitor);
    }

    private void PreviewBtn_Click(object sender, RoutedEventArgs e)
    {
        TriggerPreviewPopup();
    }

    private void Lang_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        _s.Language = LangBox.SelectedIndex == 0 ? Lang.De : Lang.En;
        Strings.Current = _s.Language;
        _s.Save();
        UpdateTexts();
        if (Window.GetWindow(this) is MainWindow mw)
        {
            mw.RefreshLanguage();
        }
    }

    private void PopulateUiScale()
    {
        var wasLoading = _loading;
        _loading = true;
        UiScaleSlider.Value = Math.Round(_s.UiScale * 100);
        UiScaleValue.Text = Strings.T("UiScalePercent", UiScaleSlider.Value);
        _loading = wasLoading;
    }

    // While the thumb is dragged only the label follows: rescaling the window under the mouse would move the slider away.
    private bool _scaleDragging;

    private void UiScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsInitialized) return; // Minimum="100" already moves the value inside InitializeComponent, before the label exists
        UiScaleValue.Text = Strings.T("UiScalePercent", UiScaleSlider.Value);
        if (!_loading && !_scaleDragging) ApplyUiScale();
    }

    private void UiScaleSlider_DragStarted(object sender, System.Windows.Controls.Primitives.DragStartedEventArgs e) => _scaleDragging = true;

    private void UiScaleSlider_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        _scaleDragging = false;
        ApplyUiScale();
    }

    private void ApplyUiScale()
    {
        var factor = Math.Round(UiScaleSlider.Value) / 100;
        if (factor == _s.UiScale) return;
        _s.UiScale = factor;
        _s.Save();
        UiScale.Set(factor);
    }

    private void ThemeCard_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (sender is ThemeCard card)
        {
            _s.Theme = card.ThemeMode;
            ThemeManager.Apply(_s.Theme);
            _s.Save();
            SelectPositionUi(_s.NotificationPosition);
        }
    }

    private void MonBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (MonBox.SelectedItem is ComboBoxItem cbi && cbi.Tag is int mon)
        {
            _s.NotificationMonitor = mon;
            _s.Save();
            TriggerPreviewPopup();
        }
    }

    private void PopulateNetworkAdapters()
    {
        var wasLoading = _loading;
        _loading = true;
        try
        {
            NetworkAdapterBox.Items.Clear();
            NetworkAdapterBox.Items.Add(new ComboBoxItem
            {
                Content = Strings.T("NetworkAdapterAuto"),
                Tag = (Id: string.Empty, Name: string.Empty)
            });

            var adapters = NetworkSpeedService.Instance.GetSelectableAdapters();
            var savedId = _s.PreferredNetworkAdapterId ?? string.Empty;
            int selectedIndex = 0;
            bool foundSaved = false;

            foreach (var adapter in adapters)
            {
                var label = adapter.IsUp
                    ? adapter.DisplayName
                    : Strings.T("NetworkAdapterDisconnected", adapter.DisplayName);
                int idx = NetworkAdapterBox.Items.Add(new ComboBoxItem
                {
                    Content = label,
                    Tag = (Id: adapter.Id, Name: adapter.DisplayName)
                });
                if (!string.IsNullOrEmpty(savedId) &&
                    string.Equals(adapter.Id, savedId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = idx;
                    foundSaved = true;
                }
            }

            if (!string.IsNullOrEmpty(savedId) && !foundSaved)
            {
                var fallbackName = string.IsNullOrWhiteSpace(_s.PreferredNetworkAdapterName)
                    ? savedId
                    : _s.PreferredNetworkAdapterName;
                selectedIndex = NetworkAdapterBox.Items.Add(new ComboBoxItem
                {
                    Content = Strings.T("NetworkAdapterDisconnected", fallbackName),
                    Tag = (Id: savedId, Name: fallbackName)
                });
            }

            NetworkAdapterBox.SelectedIndex = selectedIndex;
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    private void NetworkAdapterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (NetworkAdapterBox.SelectedItem is ComboBoxItem { Tag: ValueTuple<string, string> selection })
        {
            _s.PreferredNetworkAdapterId = selection.Item1;
            _s.PreferredNetworkAdapterName = selection.Item2;
            _s.Save();
            NetworkSpeedService.Instance.SetPreferredAdapter(selection.Item1, selection.Item2);
        }
    }

    private void PopulateBackupFrequency()
    {
        var wasLoading = _loading;
        _loading = true;
        BackupFreqBox.Items.Clear();
        BackupFreqBox.Items.Add(new ComboBoxItem { Content = Strings.T("BackupFreqDaily"), Tag = BackupFrequency.Daily });
        BackupFreqBox.Items.Add(new ComboBoxItem { Content = Strings.T("BackupFreqWeekly"), Tag = BackupFrequency.Weekly });
        BackupFreqBox.Items.Add(new ComboBoxItem { Content = Strings.T("BackupFreqOnChange"), Tag = BackupFrequency.OnChange });

        BackupFreqBox.SelectedIndex = _s.AutoBackupFrequency switch
        {
            BackupFrequency.Weekly => 1,
            BackupFrequency.OnChange => 2,
            _ => 0
        };
        _loading = wasLoading;
    }

    private void PopulateBackupRetention()
    {
        var wasLoading = _loading;
        _loading = true;
        BackupRetentionBox.Items.Clear();

        int current = Math.Clamp(_s.BackupRetentionCount, AppSettings.MinBackupRetention, AppSettings.MaxBackupRetention);
        int selectedIdx = 0;

        for (int i = AppSettings.MinBackupRetention; i <= AppSettings.MaxBackupRetention; i++)
        {
            string label = i == 1
                ? Strings.T("BackupRetentionCopyOne")
                : i == AppSettings.DefaultBackupRetention
                    ? string.Format(Strings.T("BackupRetentionDefaultFmt"), i)
                    : string.Format(Strings.T("BackupRetentionCopiesFmt"), i);

            BackupRetentionBox.Items.Add(new ComboBoxItem { Content = label, Tag = i });
            if (i == current)
            {
                selectedIdx = BackupRetentionBox.Items.Count - 1;
            }
        }

        BackupRetentionBox.SelectedIndex = selectedIdx;
        _loading = wasLoading;
    }

    private int _backupStateGeneration;

    private void UpdateBackupUiState()
    {
        bool autoEnabled = AutoBackupToggle.IsChecked == true;
        AutoBackupOptionsPanel.IsEnabled = autoEnabled;
        AutoBackupOptionsPanel.Opacity = autoEnabled ? 1.0 : 0.5;

        // ApplyBackupFolder stores the default as empty.
        BackupFolderResetBtn.IsEnabled = !string.IsNullOrWhiteSpace(_s.BackupDirectory);

        DateTime? latestUtc = _s.LastAutoBackupUtc;
        var generation = ++_backupStateGeneration;
        var settings = _s;
        // Every backup file is parsed and hashed: a full folder or an offline share must not freeze the window (prompts included).
        Task.Run(() =>
        {
            DateTime? newestUtc = null;
            try { newestUtc = BackupService.ListBackups(settings).FirstOrDefault(b => b.IsValid && !b.IsForeign)?.CreatedUtc; }
            catch { }
            Dispatcher.BeginInvoke(() =>
            {
                if (generation != _backupStateGeneration) return;
                if (newestUtc is DateTime newest && (latestUtc == null || newest > latestUtc.Value)) latestUtc = newest;
                ShowLastBackup(latestUtc);
            });
        });
    }

    private void ShowLastBackup(DateTime? latestUtc)
    {
        BackupLastStatusLbl.Text = latestUtc is DateTime utc
            ? string.Format(Strings.T("BackupLastFmt"), utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))
            : Strings.T("BackupNever");
    }

    private void AutoBackupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _s.AutoBackupEnabled = AutoBackupToggle.IsChecked == true;
        _s.Save();
        UpdateBackupUiState();

        if (_s.AutoBackupEnabled && Window.GetWindow(this) is MainWindow mw)
        {
            mw.TriggerAutoBackupSoon();
        }
    }

    private void BackupFreqBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (BackupFreqBox.SelectedItem is ComboBoxItem { Tag: BackupFrequency freq })
        {
            _s.AutoBackupFrequency = freq;
            _s.Save();
            if (_s.AutoBackupEnabled && Window.GetWindow(this) is MainWindow mw)
            {
                mw.TriggerAutoBackupSoon();
            }
        }
    }

    private void BackupRetentionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (BackupRetentionBox.SelectedItem is ComboBoxItem { Tag: int count })
        {
            _s.BackupRetentionCount = count;
            _s.Save();
        }
    }

    private bool _applyingFolder;
    private string? _queuedFolder;

    /// <summary>The check reads the rights of every parent and writes a test file: on a sleeping share that waits for the
    /// network timeout, so it runs off the UI thread with the box locked meanwhile. A Reset or Browse during it waits its
    /// turn and wins, as it did when the check ran at once.</summary>
    private async Task ApplyBackupFolder(string candidatePath)
    {
        if (_applyingFolder)
        {
            _queuedFolder = candidatePath;
            return;
        }
        _applyingFolder = true;
        BackupFolderBox.IsEnabled = false;
        try
        {
            for (string? next = candidatePath; next != null; next = TakeQueuedFolder())
                await ApplyOneBackupFolder(next);
        }
        finally
        {
            BackupFolderBox.IsEnabled = true;
            _applyingFolder = false;
        }
    }

    private string? TakeQueuedFolder()
    {
        var next = _queuedFolder;
        _queuedFolder = null;
        return next;
    }

    private async Task ApplyOneBackupFolder(string candidatePath)
    {
        // An emptied box means the default folder, not an error (whose text was English only).
        if (string.IsNullOrWhiteSpace(candidatePath)) candidatePath = BackupService.DefaultBackupDirectory;
        var (valid, err) = await Task.Run(() => (BackupService.ValidateWritableDirectory(candidatePath, out var e), e));
        if (!valid)
        {
            BackupFolderErrorLbl.Text = string.Format(Strings.T("BackupFolderInvalid"), err ?? "");
            BackupFolderErrorLbl.Visibility = Visibility.Visible;
            BackupFolderBox.Text = ConfiguredBackupFolder();
            return;
        }

        BackupFolderErrorLbl.Visibility = Visibility.Collapsed;
        var full = Path.GetFullPath(candidatePath.Trim());
        var defaultFull = Path.GetFullPath(BackupService.DefaultBackupDirectory);
        _s.BackupDirectory = string.Equals(full, defaultFull, StringComparison.OrdinalIgnoreCase) ? "" : full;
        _s.Save();
        BackupFolderBox.Text = ConfiguredBackupFolder();
        UpdateBackupUiState();

        if (_s.AutoBackupEnabled && Window.GetWindow(this) is MainWindow mw)
        {
            mw.TriggerAutoBackupSoon();
        }
    }

    /// <summary>The chosen folder as text. Not the resolved one: that is the default while a drive is offline, and leaving the
    /// box would then save the default. Resolving also reads the rights of every parent, which waits on a sleeping share.</summary>
    private string ConfiguredBackupFolder() =>
        string.IsNullOrWhiteSpace(_s.BackupDirectory) ? BackupService.DefaultBackupDirectory : _s.BackupDirectory.Trim();

    private async void BackupFolderBox_LostFocus(object sender, RoutedEventArgs e)
    {
        // The running apply is this text (Enter) or an explicit choice; locking the box during it also moves the focus.
        if (_loading || _applyingFolder) return;
        var current = ConfiguredBackupFolder();
        var entered = BackupFolderBox.Text?.Trim() ?? "";
        if (!string.Equals(entered, current, StringComparison.OrdinalIgnoreCase))
        {
            await ApplyBackupFolder(entered);
        }
    }

    private async void BackupFolderBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            // Started before the focus leaves, so the LostFocus that follows finds it running and does not apply it twice.
            var apply = ApplyBackupFolder(BackupFolderBox.Text ?? "");
            Keyboard.ClearFocus();
            await apply;
        }
        else if (e.Key == Key.Escape)
        {
            BackupFolderErrorLbl.Visibility = Visibility.Collapsed;
            BackupFolderBox.Text = ConfiguredBackupFolder();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }

    private async void BackupFolderBrowseBtn_Click(object sender, RoutedEventArgs e)
    {
        var current = ConfiguredBackupFolder();
        var there = await Task.Run(() => Directory.Exists(current));
        var dlg = new OpenFolderDialog
        {
            Title = Strings.T("BackupBrowseFolderTitle"),
            InitialDirectory = there
                ? current
                : Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
        };

        if (dlg.ShowDialog(Window.GetWindow(this)) == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
        {
            await ApplyBackupFolder(dlg.FolderName);
        }
    }

    private async void BackupFolderOpenBtn_Click(object sender, RoutedEventArgs e)
    {
        // Where backups really go: resolving and creating the folder touches the drive, which waits on a sleeping share.
        var settings = _s;
        var dir = await Task.Run(() => BackupService.GetEffectiveDirectory(settings));
        // Explorer runs without admin rights and cannot open the data folder (its "Continue" would open it to every program): the restore list shows those backups.
        if (dir.StartsWith(GimboWall.Common.IO.DataFolderSecurity.DataDirectory, StringComparison.OrdinalIgnoreCase))
        {
            BackupRestoreBtn_Click(sender, e);
            return;
        }
        try
        {
            await Task.Run(() => Directory.CreateDirectory(dir));
            ShellOpen.Explorer($"\"{dir}\"");
        }
        catch (Exception ex)
        {
            BackupFolderErrorLbl.Text = string.Format(Strings.T("BackupFolderInvalid"), ex.Message);
            BackupFolderErrorLbl.Visibility = Visibility.Visible;
        }
    }

    private async void BackupFolderResetBtn_Click(object sender, RoutedEventArgs e)
    {
        await ApplyBackupFolder(BackupService.DefaultBackupDirectory);
    }

    private async void BackupNowBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow mw) return;

        BackupNowBtn.IsEnabled = false;
        BackupCreateResult result;
        try { result = await mw.CreateManualBackupFromSettingsAsync(); }
        finally { BackupNowBtn.IsEnabled = true; }
        if (result.Success && !string.IsNullOrWhiteSpace(result.FilePath))
        {
            BackupFeedbackLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeAllowFgBrush");
            BackupFeedbackLbl.Text = string.Format(Strings.T("BackupCreatedMsg"), Path.GetFileName(result.FilePath));
        }
        else
        {
            BackupFeedbackLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeWarnFgBrush");
            BackupFeedbackLbl.Text = string.Format(Strings.T("BackupCreateFailedMsg"), result.ErrorMessage ?? "");
        }

        BackupFeedbackLbl.Visibility = Visibility.Visible;
        UpdateBackupUiState();
    }

    private async void BackupRestoreBtn_Click(object sender, RoutedEventArgs e)
    {
        // "Open" on a backup folder inside the data folder lands here too: not while a restore or reset runs.
        if (!BackupRestoreBtn.IsEnabled || Window.GetWindow(this) is not MainWindow mw) return;

        var dlg = new BackupRestoreDialog(_s) { Owner = mw };
        if (dlg.ShowDialog() == true && dlg.SelectedDocument != null)
        {
            SetRestoreButtonsEnabled(false);
            bool? restored;
            try
            {
                restored = await mw.RestoreFromBackupAsync(dlg.SelectedDocument, dlg.RestoreRules, dlg.RestoreSettings);
                if (restored == false) return;
            }
            finally
            {
                SetRestoreButtonsEnabled(true);
            }
            LoadCurrentSettings();
            // Applied but not saved: the warning said so, a green "restored" would contradict it.
            if (restored == null) return;
            BackupFeedbackLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeAllowFgBrush");
            BackupFeedbackLbl.Text = Strings.T("BackupRestoredSuccess");
            BackupFeedbackLbl.Visibility = Visibility.Visible;
        }
    }
}

internal static class FrameworkElementResourceExtensions
{
    internal static T WithResource<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }
}
