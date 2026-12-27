using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.UI.Controls;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using UserControl = System.Windows.Controls.UserControl;

namespace GimboWall.UI.Views;

public partial class NotificationsView : UserControl
{
    private NotificationStore? _store;
    private Func<string, bool, Task>? _onAllow;
    private Func<string, bool, Task>? _onBlock;
    private Action? _onEnableProtection;
    private Action? _onOpenUpdate;
    private Action? _onBeforeActivate;
    private Func<bool>? _isProtectionOn;
    private Func<bool>? _isOnline;
    private HashSet<Guid> _openedUnread = new();
    // Actions may overlap; the list is rebuilt once the last one ends, not under one still running.
    private int _busyCount;
    private bool _subscribed;
    // Bursts of blocks change the store several times a second: one rebuild per half second, and none while the pointer is
    // on the list, cards moving under it would lose or misplace its click.
    private readonly System.Windows.Threading.DispatcherTimer _storeRebind = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private NotificationSortBy _sortOrder = App.Settings?.NotificationsSortBy ?? NotificationSortBy.Date;

    public event EventHandler? BackRequested;

    public NotificationsView()
    {
        InitializeComponent();
        MenuToggleHelper.Attach(SortBtn, SortMenu, beforeOpen: UpdateSortUi);
        Unloaded += (_, _) => Unsubscribe();
        _storeRebind.Tick += (_, _) =>
        {
            if (NotifList.IsMouseOver) return;
            // The same for the keyboard, but only while it is in use: after a mouse click the focus stays on the button.
            if (NotifList.IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice) return;
            _storeRebind.Stop();
            Rebind();
        };
        // The "time ago" labels are computed when the list is built: refresh them when the view is shown again (e.g. from the tray).
        IsVisibleChanged += (_, e) => { if (e.NewValue is true && _subscribed) Rebind(); };
    }

    public void Initialize(
        NotificationStore store,
        Func<string, bool, Task> onAllow,
        Func<string, bool, Task> onBlock,
        Action onEnableProtection,
        Action onOpenUpdate,
        Action? onBeforeActivate = null,
        Func<bool>? isProtectionOn = null,
        Func<bool>? isOnline = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _onAllow = onAllow ?? throw new ArgumentNullException(nameof(onAllow));
        _onBlock = onBlock ?? throw new ArgumentNullException(nameof(onBlock));
        _onEnableProtection = onEnableProtection ?? throw new ArgumentNullException(nameof(onEnableProtection));
        _onOpenUpdate = onOpenUpdate ?? throw new ArgumentNullException(nameof(onOpenUpdate));
        _onBeforeActivate = onBeforeActivate;
        _isProtectionOn = isProtectionOn;
        _isOnline = isOnline;
    }

    public void Activate()
    {
        if (_store == null) return;

        _onBeforeActivate?.Invoke();
        _store.PurgeObsoleteUpdateNotifications(UpdateService.GetCurrentVersion());
        if (_isProtectionOn?.Invoke() == true)
        {
            _store.PurgeObsoleteProtectionOffNotifications();
        }

        _openedUnread = _store.All.Where(n => !n.Read).Select(n => n.Id).ToHashSet();
        _store.MarkAllRead();

        Subscribe();
        RefreshLanguage();
        UpdatePausedBanner();
        Rebind();
    }

    public void Deactivate()
    {
        Unsubscribe();
        _openedUnread.Clear();
    }

    public void RefreshLanguage()
    {
        TitleLbl.Text = Strings.T("Notifications");
        SubtitleLbl.Text = Strings.T("NotificationsSubtitle");
        MarkReadBtnText.Text = Strings.T("MarkAllRead");
        ClearBtnText.Text = Strings.T("ClearNotifications");
        BackBtnText.Text = Strings.T("Back");
        AutomationProperties.SetName(BackBtn, Strings.T("Back"));
        EmptyMsg.Text = Strings.T("NotificationsEmpty");
        SortHeaderItem.Header = Strings.T("NotifSortByHeader");
        SortDateItem.Header = Strings.T("NotifSortDate");
        SortTypeItem.Header = Strings.T("NotifSortType");
        SortAppsItem.Header = Strings.T("NotifSortApps");
        UpdateSortUi();

        UpdatePausedBanner();
        if (_store != null)
        {
            Rebind();
        }
    }

    private void Subscribe()
    {
        if (_subscribed || _store == null) return;
        _store.Changed += OnStoreChanged;
        FloatingAlertsController.PauseStateChanged += OnPauseStateChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _store == null) return;
        _store.Changed -= OnStoreChanged;
        FloatingAlertsController.PauseStateChanged -= OnPauseStateChanged;
        _storeRebind.Stop();
        _subscribed = false;
    }

    private void OnPauseStateChanged()
    {
        Dispatcher.BeginInvoke(UpdatePausedBanner);
    }

    private void UpdatePausedBanner()
    {
        var desc = FloatingAlertsController.GetPausedBannerDescription(App.Settings);
        if (string.IsNullOrEmpty(desc))
        {
            PausedBanner.Visibility = Visibility.Collapsed;
            return;
        }

        PausedBannerTitle.Text = Strings.T("FloatingAlertsPausedBannerTitle");
        PausedBannerDesc.Text = desc;
        PausedResumeBtn.Content = Strings.T("ResumeNow");
        PausedBanner.Visibility = Visibility.Visible;
    }

    private void PausedResume_Click(object sender, RoutedEventArgs e)
    {
        FloatingAlertsController.Resume();
    }

    private void OnStoreChanged()
    {
        if (_busyCount > 0) return;
        Dispatcher.BeginInvoke(() => { if (_subscribed && !_storeRebind.IsEnabled) _storeRebind.Start(); });
    }

    /// <summary>While an action runs its card keeps its state; the last one to finish rebuilds the list.</summary>
    private void Rebind()
    {
        if (_busyCount == 0) BindList();
    }

    private void BindList()
    {
        if (_store == null) return;

        bool isProt = _isProtectionOn?.Invoke() ?? false;
        bool isOnline = _isOnline?.Invoke() ?? ConnectivityService.Instance.IsOnline;
        var all = _store.All;
        // One that arrived while the page is open is unread too, like on the bell; a removed one no longer counts.
        _openedUnread.UnionWith(all.Where(n => !n.Read).Select(n => n.Id));
        _openedUnread.IntersectWith(all.Select(n => n.Id));
        var sorted = SortNotifications(all, CurrentSortOrder);
        var items = sorted
            .Select(n => NotificationItemVm.From(n, _openedUnread.Contains(n.Id), isProt, isOnline))
            .ToList();

        NotifList.ItemsSource = items;
        CountBadge.Text = _openedUnread.Count > 0
            ? Strings.T("NotifUnread", _openedUnread.Count)
            : Strings.T(items.Count == 1 ? "NotifCountOne" : "NotifCount", items.Count);

        EmptyStateCard.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NotifList.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ClearBtn.IsEnabled = items.Count > 0;
        MarkReadBtn.IsEnabled = _openedUnread.Count > 0;
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: NotificationItemVm vm }) return;
        if (!vm.CanAct) return;

        switch (vm.Kind)
        {
            case AppNotificationKind.AutoBlocked:
            case AppNotificationKind.SilentBlock:
            case AppNotificationKind.PendingDecision:
                await AllowAsync(vm);
                break;
            case AppNotificationKind.ProtectionOff:
                EnableProtection();
                break;
            case AppNotificationKind.UpdateAvailable:
                _onOpenUpdate?.Invoke();
                break;
            case AppNotificationKind.InternetLost:
                await CheckInternetAsync(vm);
                break;
            case AppNotificationKind.ForeignRule:
                await SetForeignRuleAsync(vm, keepOff: true);
                break;
            case AppNotificationKind.ForeignRuleKeptOff:
                await SetForeignRuleAsync(vm, keepOff: false);
                break;
        }
    }

    private async Task SetForeignRuleAsync(NotificationItemVm vm, bool keepOff)
    {
        if (_store == null || vm.AppName is not { Length: > 0 } ruleName) return;
        // Like every one-click allow: the card shows only names, which the rule's creator chose.
        if (!keepOff && (Window.GetWindow(this) is not MainWindow main || !ConfirmWhileBusy(() => main.ConfirmAllowProgram(NotificationItemVm.RuleLabel(ruleName),
                NotificationItemVm.RuleTarget(vm.AppPath, ruleName))))) return;
        // Without admin rights or once the rule is gone this fails; the button stays for another try.
        await RunResolveAsync(vm, null,
            () => Task.Run(() => keepOff ? ForeignRuleWatch.Disable(ruleName, vm.AppPath) : ForeignRuleWatch.AllowAgain(ruleName, vm.AppPath)),
            Strings.T(keepOff ? "NotifRuleDisabled" : "NotifRuleAllowedAgain"), vm.Description);
    }

    /// <summary>The confirm dialog runs its own message loop: a list rebuilt meanwhile would part the card from its action.
    /// A yes goes straight on to <see cref="RunResolveAsync"/>, which counts as busy itself.</summary>
    private bool ConfirmWhileBusy(Func<bool> confirm)
    {
        _busyCount++;
        var ok = false;
        try { ok = confirm(); }
        finally
        {
            _busyCount--;
            if (!ok) Rebind();
        }
        return ok;
    }

    /// <summary>Busy, run the action, show the result for a moment and remove the entry; a failed action leaves it for another try.</summary>
    private async Task RunResolveAsync(NotificationItemVm vm, string? busyLabel, Func<Task<bool>> action, string title, string description, bool blocked = false)
    {
        _busyCount++;
        var originalLabel = vm.ActionLabel;
        if (busyLabel != null) vm.MarkBusy(busyLabel);
        else vm.IsBusy = true;
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Render);
        try
        {
            bool ok;
            try { ok = await action(); }
            catch { ok = false; }
            if (!ok)
            {
                vm.IsBusy = false;
                vm.ActionLabel = originalLabel;
                return;
            }
            vm.MarkResolved(title, description, blocked);
            await Task.Delay(900);
            _store?.Remove(vm.Id);
            _openedUnread.Remove(vm.Id);
        }
        finally
        {
            if (--_busyCount == 0) BindList();
        }
    }

    private async Task AllowAsync(NotificationItemVm vm)
    {
        if (_store == null || _onAllow == null || string.IsNullOrWhiteSpace(vm.AppPath)) return;
        var name = string.IsNullOrWhiteSpace(vm.AppName) ? "?" : vm.AppName;
        // The name in the notification is chosen by the program itself: same check as "Allow anyway" on the start page.
        if (Window.GetWindow(this) is not MainWindow mw || !ConfirmWhileBusy(() => mw.ConfirmAllowProgram(name, vm.AppPath, vm.Inbound ? Strings.T("InboundWarning") : null))) return;
        await RunResolveAsync(vm, Strings.T("NotifAllowing"), async () => { await _onAllow(vm.AppPath, vm.Inbound); return true; },
            Strings.T("NotifAllowed"), Strings.T("NotifAllowedDesc", name));
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (_store == null) return;
        if (sender is not FrameworkElement { Tag: NotificationItemVm vm }) return;
        if (!vm.CanDismiss) return;
        DismissNotification(vm.Id);
    }

    internal bool DismissNotification(Guid id)
    {
        if (_store == null) return false;
        _store.Remove(id);
        _openedUnread.Remove(id);
        Rebind();
        return true;
    }

    private async void Block_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: NotificationItemVm vm }) return;
        if (!vm.CanBlock) return;
        await BlockAsync(vm);
    }

    private async Task BlockAsync(NotificationItemVm vm)
    {
        if (_store == null || _onBlock == null || string.IsNullOrWhiteSpace(vm.AppPath)) return;
        var name = string.IsNullOrWhiteSpace(vm.AppName) ? "?" : vm.AppName;
        await RunResolveAsync(vm, null, async () => { await _onBlock(vm.AppPath, vm.Inbound); return true; },
            Strings.T("NotifBlocked"), Strings.T("NotifBlockedDesc", name), blocked: true);
    }

    private void EnableProtection()
    {
        if (_store == null || _onEnableProtection == null) return;
        // The main window removes the notification once protection is really on; a failed or refused enable keeps it.
        _onEnableProtection();
        Rebind();
    }

    private async Task CheckInternetAsync(NotificationItemVm vm)
    {
        if (_store == null) return;
        _busyCount++;
        vm.MarkBusy(Strings.T("NotifInternetChecking"));
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Render);
        try
        {
            bool online = await ConnectivityService.Instance.CheckConnectivityAsync();
            if (online)
            {
                vm.MarkResolved(Strings.T("NotifInternetRestoredTitle"), Strings.T("NotifInternetRestoredDesc"));
                await Task.Delay(900);
                _store.Remove(vm.Id);
                _openedUnread.Remove(vm.Id);
            }
            else
            {
                vm.IsBusy = false;
                vm.ShowAction = true;
                vm.ActionLabel = Strings.T("NotifInternetStillOffline");
                await Task.Delay(1400);
                vm.ActionLabel = Strings.T("NotifInternetRecheck");
            }
        }
        finally
        {
            if (--_busyCount == 0) BindList();
        }
    }

    private void MarkAllRead_Click(object sender, RoutedEventArgs e)
    {
        if (_store == null) return;
        _openedUnread.Clear();
        _store.MarkAllRead();
        Rebind();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_store == null) return;
        var owner = Window.GetWindow(this);
        if (!ConfirmDialog.Show(owner, Strings.T("ClearNotifications"), Strings.T("ClearNotificationsConfirm"), Strings.T("ClearNotifications"), Strings.T("Cancel"), ConfirmIconType.Trash))
            return;

        _openedUnread.Clear();
        _store.Clear();
        Rebind();
    }

    internal static IReadOnlyList<AppNotification> SortNotifications(IEnumerable<AppNotification> items, NotificationSortBy sortBy)
    {
        return sortBy switch
        {
            NotificationSortBy.Type => items
                .OrderBy(GetKindSortRank)
                .ThenByDescending(n => n.Timestamp)
                .ToList(),
            NotificationSortBy.Apps => items
                .OrderBy(n => string.IsNullOrWhiteSpace(ResolveAppSortName(n)) ? 1 : 0)
                .ThenBy(ResolveAppSortName, StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(n => n.Timestamp)
                .ToList(),
            _ => items
                .OrderByDescending(n => n.Timestamp)
                .ToList()
        };
    }

    private static int GetKindSortRank(AppNotification n) => n.Kind switch
    {
        AppNotificationKind.PendingDecision => 0,
        AppNotificationKind.ProtectionOff => 1,
        AppNotificationKind.RulesNotSaved => 2,
        AppNotificationKind.FirewallRestored => 3,
        AppNotificationKind.ForeignRule => 4,
        AppNotificationKind.StartupTaskRemoved => 5,
        AppNotificationKind.LargeUpload => 6,
        AppNotificationKind.UpdateAvailable => 7,
        AppNotificationKind.InternetLost => 8,
        AppNotificationKind.AutoBlocked => 9,
        AppNotificationKind.SilentBlock => 10,
        AppNotificationKind.AppExecutableChanged => 11,
        AppNotificationKind.AppVersionChanged => 12,
        AppNotificationKind.ForeignRuleKeptOff => 13,
        AppNotificationKind.InternetRestored => 14,
        _ => 15
    };

    private static string ResolveAppSortName(AppNotification n)
    {
        if (!string.IsNullOrWhiteSpace(n.AppName)) return n.AppName;
        if (!string.IsNullOrWhiteSpace(n.AppPath)) return System.IO.Path.GetFileNameWithoutExtension(n.AppPath);
        return string.Empty;
    }

    private NotificationSortBy CurrentSortOrder =>
        App.Settings?.NotificationsSortBy ?? _sortOrder;

    private void UpdateSortUi()
    {
        var current = CurrentSortOrder;
        var activeName = current switch
        {
            NotificationSortBy.Type => Strings.T("NotifSortType"),
            NotificationSortBy.Apps => Strings.T("NotifSortApps"),
            _ => Strings.T("NotifSortDate")
        };
        var label = Strings.T("NotifSortByFormat", activeName);
        SortBtnText.Text = label;
        AutomationProperties.SetName(SortBtn, label);

        SortDateItem.IsChecked = current == NotificationSortBy.Date;
        SortTypeItem.IsChecked = current == NotificationSortBy.Type;
        SortAppsItem.IsChecked = current == NotificationSortBy.Apps;
    }

    private void SortBtn_Click(object sender, RoutedEventArgs e)
    {
        MenuToggleHelper.Toggle(SortBtn);
    }

    private void SortMenu_Opened(object sender, RoutedEventArgs e)
    {
        UpdateSortUi();
    }

    private void SortOption_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.MenuItem { Tag: string raw } ||
            !Enum.TryParse<NotificationSortBy>(raw, out var selected))
        {
            return;
        }

        _sortOrder = selected;
        if (App.Settings != null && App.Settings.NotificationsSortBy != selected)
        {
            App.Settings.NotificationsSortBy = selected;
            App.Settings.Save();
        }

        UpdateSortUi();
        Rebind();
    }

    private void BackBtn_Click(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}

