using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.UI.Controls;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class ViewsSmokeTests
{
    private static void RunOnSta(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            var prevLang = Strings.Current;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
            finally
            {
                Strings.Current = prevLang;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured != null)
        {
            ExceptionDispatchInfo.Capture(captured).Throw();
        }
    }

    [Fact]
    public void AboutView_ConstructsAndRefreshesLanguagesOnSta()
    {
        RunOnSta(() =>
        {
            Strings.Current = Lang.En;
            var view = new AboutView();
            view.RefreshLanguage();
            Assert.False(string.IsNullOrWhiteSpace(view.AboutTitleText.Text));
            var enTitle = view.AboutTitleText.Text;
            var enDiagTip = Assert.IsType<string>(view.AboutFooterDiagBtn.ToolTip);
            Assert.False(string.IsNullOrWhiteSpace(enDiagTip));

            Strings.Current = Lang.De;
            view.RefreshLanguage();
            Assert.NotEqual(enTitle, view.AboutTitleText.Text);
            Assert.NotEqual(enDiagTip, Assert.IsType<string>(view.AboutFooterDiagBtn.ToolTip));
        });
    }

    [Fact]
    public void NotificationsView_ActivatesDismissesAndRefreshesLanguagesOnSta()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"gimbowall-notif-view-{Guid.NewGuid():N}.json");
        try
        {
            RunOnSta(() =>
            {
                var store = new NotificationStore(tempPath);
                store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo", "1.2.3.4:443");
                store.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\Other.exe", "Other");
                store.Add(AppNotificationKind.ProtectionOff, null, null);
                Assert.Equal(3, store.All.Count);

                var view = new NotificationsView();
                view.Initialize(
                    store,
                    (_, _) => Task.CompletedTask,
                    (_, _) => Task.CompletedTask,
                    () => { },
                    () => { },
                    isProtectionOn: () => false,
                    isOnline: () => true);

                Strings.Current = Lang.En;
                view.Activate();
                Assert.Null(view.FindName("SettingsBtn"));
                Assert.False(string.IsNullOrWhiteSpace(view.SortBtnText.Text));
                var enSortLabel = view.SortBtnText.Text;

                var items = Assert.IsAssignableFrom<IReadOnlyList<NotificationItemVm>>(view.NotifList.ItemsSource);
                Assert.Equal(3, items.Count);
                Assert.All(items, item =>
                {
                    Assert.True(item.CanDismiss);
                    Assert.False(string.IsNullOrWhiteSpace(item.DismissToolTip));
                });

                var enTooltip = items[0].DismissToolTip;
                Strings.Current = Lang.De;
                view.RefreshLanguage();
                Assert.NotEqual(enSortLabel, view.SortBtnText.Text);
                var esItems = Assert.IsAssignableFrom<IReadOnlyList<NotificationItemVm>>(view.NotifList.ItemsSource);
                Assert.NotEqual(enTooltip, esItems[0].DismissToolTip);

                Assert.True(view.DismissNotification(esItems[0].Id));
                Assert.Equal(2, store.All.Count);
                var afterDismiss = Assert.IsAssignableFrom<IReadOnlyList<NotificationItemVm>>(view.NotifList.ItemsSource);
                Assert.Equal(2, afterDismiss.Count);

                // While another card's action runs, X still removes its entry; the list keeps that card until the action ends.
                var busy = typeof(NotificationsView).GetField("_busyCount", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                busy.SetValue(view, 1);
                Assert.True(view.DismissNotification(afterDismiss[1].Id));
                Assert.Single(store.All);
                Assert.Same(afterDismiss, view.NotifList.ItemsSource);
                busy.SetValue(view, 0);

                // An Allow confirm dialog counts as busy: a rebuild while it is open would part the card from its action.
                var confirm = typeof(NotificationsView).GetMethod("ConfirmWhileBusy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                var shownBefore = view.NotifList.ItemsSource;
                var refused = (bool)confirm.Invoke(view, [new Func<bool>(() =>
                {
                    view.RefreshLanguage();
                    Assert.Same(shownBefore, view.NotifList.ItemsSource);
                    return false;
                })])!;
                Assert.False(refused);
                Assert.NotSame(shownBefore, view.NotifList.ItemsSource);
                Assert.Equal(0, (int)busy.GetValue(view)!);

                view.Deactivate();
                Assert.Equal(Visibility.Visible, view.NotifList.Visibility);
            });
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    /// <summary>One that arrived while the page was open counted on the bell only: "Mark all as read" stayed grey.</summary>
    [Fact]
    public void NotificationsView_CountsWhatArrivesWhileItIsOpen()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"gimbowall-notif-view-{Guid.NewGuid():N}.json");
        try
        {
            RunOnSta(() =>
            {
                var store = new NotificationStore(tempPath);
                var view = new NotificationsView();
                view.Initialize(store, (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask, () => { }, () => { },
                    isProtectionOn: () => false, isOnline: () => true);
                view.Activate();
                Assert.False(view.MarkReadBtn.IsEnabled);

                store.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\Other.exe", "Other");
                view.RefreshLanguage(); // rebuilds the list, like the store's change does

                Assert.True(view.MarkReadBtn.IsEnabled);
                Assert.Equal(Strings.T("NotifUnread", 1), view.CountBadge.Text);

                store.Clear();
                view.RefreshLanguage();
                Assert.False(view.MarkReadBtn.IsEnabled);
                view.Deactivate();
            });
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void NotificationsView_SortNotificationsOrdersByDateTypeAndApps()
    {
        var t0 = new DateTime(2026, 11, 13, 10, 0, 0, DateTimeKind.Utc);
        var items = new[]
        {
            new AppNotification
            {
                Kind = AppNotificationKind.AutoBlocked,
                AppPath = @"C:\Apps\Zeta.exe",
                AppName = "Zeta",
                Timestamp = t0.AddMinutes(3),
                Read = true
            },
            new AppNotification
            {
                Kind = AppNotificationKind.ProtectionOff,
                Timestamp = t0.AddMinutes(2)
            },
            new AppNotification
            {
                Kind = AppNotificationKind.PendingDecision,
                AppPath = @"C:\Apps\Alpha.exe",
                AppName = "Alpha",
                Detail = "1.1.1.1:443",
                Timestamp = t0.AddMinutes(1)
            }
        };

        var byDate = NotificationsView.SortNotifications(items, NotificationSortBy.Date);
        Assert.Equal([AppNotificationKind.AutoBlocked, AppNotificationKind.ProtectionOff, AppNotificationKind.PendingDecision],
            byDate.Select(n => n.Kind).ToArray());

        var byType = NotificationsView.SortNotifications(items, NotificationSortBy.Type);
        Assert.Equal([AppNotificationKind.PendingDecision, AppNotificationKind.ProtectionOff, AppNotificationKind.AutoBlocked],
            byType.Select(n => n.Kind).ToArray());

        var byApps = NotificationsView.SortNotifications(items, NotificationSortBy.Apps);
        Assert.Equal(3, byApps.Count);
        Assert.Equal("Alpha", byApps[0].AppName);
        Assert.Equal("Zeta", byApps[1].AppName);
        Assert.Null(byApps[2].AppName);
    }

    [Fact]
    public void AboutView_InlineUpdateBannerWorksOnSta()
    {
        RunOnSta(() =>
        {
            var settings = new AppSettings();
            Strings.Current = Lang.En;
            var view = new AboutView(settings);
            view.Activate();

            Assert.Equal(Visibility.Collapsed, view.UpdateStatusBanner.Visibility);


            var current = UpdateService.GetCurrentVersion();
            view.ApplyCheckResult(new UpdateCheckResult(
                current, current, UpdateService.GetCurrentVersionLabel(),
                "https://github.com/Hiarni/Gimbo-Wall/releases/tag/v2.4.0",
                null, null, null, null, false, null));
            Assert.Equal(Visibility.Visible, view.UpdateStatusBanner.Visibility);
            var enUpToDate = view.UpdateStatusTitle.Text;

            var newer = new Version(current.Major + 1, 0, 0);
            var checkCount = 0;
            view.CheckForUpdates = () =>
            {
                checkCount++;
                return Task.FromResult(new UpdateCheckResult(
                    current, newer, $"v{newer}",
                    "https://github.com/Hiarni/Gimbo-Wall/releases/tag/v99.0.0",
                    "https://example.invalid/setup.exe", "setup.exe", "abc",
                    new DateTimeOffset(2026, 11, 13, 12, 0, 0, TimeSpan.Zero),
                    true, null));
            };
            view.UpdateBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(1, checkCount);
            Assert.Equal(Visibility.Visible, view.UpdateStatusBanner.Visibility);
            Assert.Null(view.FindName("UpdateDownloadBtn"));
            Assert.Null(view.FindName("UpdateProgressPanel"));
            Assert.Null(view.FindName("UpdateOpenReleaseBtn"));
            var enAvail = view.UpdateStatusTitle.Text;

            Strings.Current = Lang.De;
            view.RefreshLanguage();
            Assert.NotEqual(enAvail, view.UpdateStatusTitle.Text);

            view.ApplyCheckResult(UpdateService.CheckFailed("UpdateCheckConnectionError"));
            Assert.Equal(Visibility.Visible, view.UpdateStatusBanner.Visibility);
            Assert.Equal(Strings.T("UpdateCheckConnectionError"), view.UpdateStatusDetail.Text);
            Assert.NotEqual(enUpToDate, view.UpdateStatusTitle.Text);
        });
    }

    /// <summary>Hand-drawn flags without their emblems passed for other countries' (Czechia for Poland, Georgia for England),
    /// so many showed only their code. The embedded set has every country; lowercase and the UK alias find it too.</summary>
    [Fact]
    public void EveryCountryHasItsFlagFromTheEmbeddedSet()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var embedded = typeof(GimboWall.UI.Controls.FlagPainter).Assembly.GetManifestResourceNames().Count(n => n.StartsWith("Flags.", StringComparison.Ordinal));
            Assert.True(embedded >= 250, $"only {embedded} flags embedded");
            foreach (var code in new[] { "CA", "MX", "CZ", "GE", "BY", "PL", "LV", "AT", "DE", "US", "gb", "UK", "xk" })
                Assert.NotNull(GimboWall.UI.Controls.FlagPainter.Create(code));
            foreach (var code in new[] { "QQ", "XX", "ZZ", "D", "DEU", "1A", "" })
                Assert.Null(GimboWall.UI.Controls.FlagPainter.Create(code));
        });
    }

    /// <summary>Made-up stripes for a country without a flag gave Belarus the look of Ghana's or Bolivia's flag.</summary>
    [Fact]
    public void ACodeWithoutAFlagShowsItsCodeNotMadeUpColors()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var mark = new GimboWall.UI.Controls.CountryFlagMark { HasCountry = true, CountryCode = "qq" };
            Assert.Equal(Visibility.Visible, mark.CodeFlagBorder.Visibility);
            Assert.Equal("QQ", mark.CodeFlagText.Text);
            Assert.Equal(Visibility.Collapsed, mark.FlagImage.Visibility);
            Assert.Equal(Visibility.Collapsed, mark.UnknownFlagBorder.Visibility);

            mark.CountryCode = "DE";
            Assert.Equal(Visibility.Visible, mark.FlagImage.Visibility);
            Assert.Equal(Visibility.Collapsed, mark.CodeFlagBorder.Visibility);

            mark.HasCountry = false;
            Assert.Equal(Visibility.Visible, mark.UnknownFlagBorder.Visibility);
            Assert.Equal(Visibility.Collapsed, mark.CodeFlagBorder.Visibility);
            Assert.Equal(Visibility.Collapsed, mark.FlagImage.Visibility);
        });
    }

    /// <summary>The box showed the resolved folder: the default while the drive was offline, and leaving the box saved that.</summary>
    [Fact]
    public void AnOfflineBackupFolderIsKeptWhenTheBoxLosesFocus()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToHashSet();
            var offline = $@"{"QRSTUVWXYZ".First(c => !used.Contains(c))}:\Backups";
            var settingsProp = typeof(GimboWall.UI.App).GetProperty("Settings")!;
            var before = settingsProp.GetValue(null);
            var settings = new AppSettings { BackupDirectory = offline };
            settingsProp.SetValue(null, settings);
            try
            {
                var view = new GimboWall.UI.Views.SettingsView();
                view.LoadCurrentSettings();
                Assert.Equal(offline, view.BackupFolderBox.Text);

                view.BackupFolderBox.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
                Assert.Equal(offline, settings.BackupDirectory);
            }
            finally
            {
                settingsProp.SetValue(null, before);
            }
        });
    }

    /// <summary>Shown activated, a notice took the focus from the field being typed in and closed the tray menu.</summary>
    [Fact]
    public void NoticesAppearWithoutTakingTheFocus()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var settingsProp = typeof(GimboWall.UI.App).GetProperty("Settings")!;
            var before = settingsProp.GetValue(null);
            settingsProp.SetValue(null, new AppSettings());
            try
            {
                Assert.False(new GimboWall.UI.Popup.AppInfoToast().ShowActivated);
                Assert.False(new GimboWall.UI.Popup.AutoBlockToast(new ConnectionEvent { AppPath = @"C:\A\a.exe", RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP" }, null).ShowActivated);
            }
            finally
            {
                settingsProp.SetValue(null, before);
            }
        });
    }

    /// <summary>Over the axis or after a period change the tip still showed the last bar's numbers.</summary>
    [Fact]
    public void TheChartTipIsOnlyOnOverABar()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var chart = new GimboWall.UI.Views.TimelineChart();
            Assert.False(ToolTipService.GetIsEnabled(chart));
            ToolTipService.SetIsEnabled(chart, true);
            chart.Buckets = [];
            Assert.False(ToolTipService.GetIsEnabled(chart));
        });
    }

    [Fact]
    public void UpdateNotice_OpenedUnaskedHoldsClicksOffForAMoment()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var release = new UpdateCheckResult(new Version(1, 0), new Version(2, 0), "v2.0",
                "https://github.com/Hiarni/Gimbo-Wall/releases/tag/v2.0",
                "https://github.com/Hiarni/Gimbo-Wall/releases/download/v2.0/Gimbo-Wall-Setup-v2.0.exe",
                "Gimbo-Wall-Setup-v2.0.exe", new string('a', 64), null, true, null, "");
            var unasked = new UpdateNoticeWindow { Topmost = false };
            var asked = new UpdateNoticeWindow { Topmost = false };
            try
            {
                unasked.Render(release, UpdatePhase.Ready, default, false, false, null);
                unasked.Present(-1, PopupPosition.BottomRight, activate: false);
                Assert.False(((UIElement)unasked.Content).IsHitTestVisible);
                Assert.True(unasked.PrimaryButton.IsEnabled);

                asked.Render(release, UpdatePhase.Downloading, new(1, 2), false, false, null);
                asked.Present(-1, PopupPosition.BottomRight, activate: true);
                Assert.True(((UIElement)asked.Content).IsHitTestVisible);
                // The download ends: "Restart" takes the place of "Cancel download".
                asked.Render(release, UpdatePhase.Ready, default, false, false, null);
                Assert.False(((UIElement)asked.Content).IsHitTestVisible);

                var frame = new System.Windows.Threading.DispatcherFrame();
                var wait = new System.Windows.Threading.DispatcherTimer { Interval = PopupWindowHelper.AllowClickDelay + TimeSpan.FromMilliseconds(300) };
                wait.Tick += (_, _) => { wait.Stop(); frame.Continue = false; };
                wait.Start();
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                Assert.True(((UIElement)unasked.Content).IsHitTestVisible);
                Assert.True(((UIElement)asked.Content).IsHitTestVisible);
            }
            finally
            {
                unasked.Close();
                asked.Close();
            }
        });
    }

    [Fact]
    public void UpdateNotice_ShowsLocalizedStagesAndReleaseNotesInEveryTheme()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var previousLanguage = Strings.Current;
            var notice = new UpdateNoticeWindow();
            try
            {
                var release = new UpdateCheckResult(new Version(1, 0), new Version(2, 0), "v2.0",
                    "https://github.com/Hiarni/Gimbo-Wall/releases/tag/v2.0",
                    "https://github.com/Hiarni/Gimbo-Wall/releases/download/v2.0/Gimbo-Wall-Setup-v2.0.exe",
                    "Gimbo-Wall-Setup-v2.0.exe", new string('a', 64), null, true, null, """
                    ### <img src="de.svg" width="18" alt="DE"> Deutsch
                    * **Schnellere** Suche

                    **Setup** (empfohlen): ausführen.

                    ### <img src="gb.svg" width="18" alt="GB"> English
                    * **Faster** searches
                    """);
                var root = notice.CardRoot;

                foreach (var theme in Enum.GetValues<AppTheme>())
                {
                    ThemeManager.Apply(theme);
                    foreach (var language in new[] { Lang.En, Lang.De })
                    {
                        Strings.Current = language;
                        notice.Render(release, UpdatePhase.Available, default, false, false, null);
                        Assert.Equal(Strings.T("UpdateViewGitHub"), notice.GitHubButton.Content);
                        Assert.Equal(Strings.T("UpdateSkipVersion"), notice.SkipButton.Content);
                        Assert.Equal(Strings.T("Later"), notice.LaterButton.Content);
                        Assert.Equal(Strings.T("UpdateNow"), notice.PrimaryButton.Content);
                        Assert.True(notice.PrimaryButton.IsEnabled);
                        Assert.Equal(Visibility.Collapsed, notice.DownloadPanel.Visibility);
                        Assert.Equal(language == Lang.En ? "Faster searches" : "Schnellere Suche",
                            Assert.Single(notice.NotesList.Items.Cast<string>()));

                        notice.Render(release, UpdatePhase.Downloading, new(4_000_000, 8_000_000), false, false, null);
                        Assert.Equal(Strings.T("UpdateDownloadBackground"), notice.LaterButton.Content);
                        Assert.Equal(Strings.T("UpdateCancelDownload"), notice.CancelButton.Content);
                        Assert.Equal(Visibility.Visible, notice.DownloadPanel.Visibility);
                        Assert.Equal(Visibility.Collapsed, notice.PrimaryButton.Visibility);
                        Assert.Equal(50, notice.DownloadProgressBar.Value);
                        Assert.Single(notice.NotesList.Items);

                        notice.Render(release, UpdatePhase.Ready, default, false, false, null);
                        Assert.Equal(Strings.T("UpdateRestart"), notice.PrimaryButton.Content);
                        Assert.Equal(Strings.T("Later"), notice.LaterButton.Content);
                        Assert.Equal(Visibility.Collapsed, notice.CancelButton.Visibility);
                        Assert.Single(notice.NotesList.Items);

                        root.Measure(new Size(480, 600));
                        root.Arrange(new Rect(0, 0, 480, root.DesiredSize.Height));
                        root.UpdateLayout();
                        var surface = Assert.IsType<System.Windows.Media.SolidColorBrush>(root.Background);
                        var expected = System.Windows.Media.ColorConverter.ConvertFromString(ThemeManager.Get(theme).Card);
                        Assert.Equal(expected, surface.Color);
                        Assert.True(notice.PrimaryButton.ActualWidth > 0);
                    }
                }

                notice.Render(release with { AssetSha256 = null, ReleaseNotes = null },
                    UpdatePhase.Available, default, false, false, null);
                Assert.False(notice.PrimaryButton.IsEnabled);
                Assert.Equal(Visibility.Visible, notice.NotesUnavailable.Visibility);
                Assert.Equal(Visibility.Visible, notice.ErrorRow.Visibility);
            }
            finally
            {
                notice.Close();
                Strings.Current = previousLanguage;
                ThemeManager.Apply(AppTheme.GimboWall);
            }
        });
    }

    [Fact]
    public void TrafficMonitorView_AdapterModeBadge_ReflectsSettingAndLanguage()
    {
        RunOnSta(() =>
        {
            Strings.Current = Lang.En;
            var settings = new AppSettings();
            var view = new TrafficMonitorView(settings);

            Assert.Equal(Strings.T("NetworkAdapterAutoShort"), view.AdapterModeBadgeText.Text);

            settings.PreferredNetworkAdapterId = "{adapter-guid}";
            view.UpdateAdapterModeBadge();
            var pinnedEn = view.AdapterModeBadgeText.Text;
            Assert.Equal(Strings.T("NetworkAdapterPinnedShort"), pinnedEn);

            Strings.Current = Lang.De;
            view.RefreshLanguage();
            Assert.Equal(Strings.T("NetworkAdapterPinnedShort"), view.AdapterModeBadgeText.Text);
            Assert.NotEqual(pinnedEn, view.AdapterModeBadgeText.Text);

            settings.PreferredNetworkAdapterId = string.Empty;
            view.UpdateAdapterModeBadge();
            Assert.Equal(Strings.T("NetworkAdapterAutoShort"), view.AdapterModeBadgeText.Text);
        });
    }

    [Fact]
    public void MenuToggleHelper_TogglesAttachedContextMenuCleanly()
    {
        RunOnSta(() =>
        {
            var button = new System.Windows.Controls.Button();
            var menu = new System.Windows.Controls.ContextMenu();
            menu.Items.Add(new System.Windows.Controls.MenuItem { Header = "Item 1" });

            int beforeOpenCalls = 0;
            MenuToggleHelper.Attach(button, menu, beforeOpen: () => beforeOpenCalls++);

            Assert.False(menu.IsOpen);

            MenuToggleHelper.Toggle(button);
            Assert.True(menu.IsOpen);
            Assert.Equal(1, beforeOpenCalls);

            MenuToggleHelper.Toggle(button);
            Assert.False(menu.IsOpen);
            Assert.Equal(1, beforeOpenCalls);

            MenuToggleHelper.Toggle(button);
            Assert.True(menu.IsOpen);
            Assert.Equal(2, beforeOpenCalls);

            menu.IsOpen = false;
        });
    }

    [Fact]
    public void MenuToggleHelper_ArmedExternalDismiss_PreventsImmediateReopen()
    {
        RunOnSta(() =>
        {
            var button = new System.Windows.Controls.Button();
            var menu = new System.Windows.Controls.ContextMenu();
            menu.Items.Add(new System.Windows.Controls.MenuItem { Header = "Item 1" });

            MenuToggleHelper.Attach(button, menu);

            Assert.True(MenuToggleHelper.Toggle(button));
            Assert.True(menu.IsOpen);

            // Simulate WPF MenuBase auto-dismissing the ContextMenu on MouseDown over trigger button
            menu.IsOpen = false;
            MenuToggleHelper.ArmExternalDismissForTest(button);

            // Subsequent MouseUp -> Button.Click must consume suppression and stay closed
            Assert.False(MenuToggleHelper.Toggle(button));
            Assert.False(menu.IsOpen);

            // Next click must reopen cleanly
            Assert.True(MenuToggleHelper.Toggle(button));
            Assert.True(menu.IsOpen);

            menu.IsOpen = false;
        });
    }

    [Fact]
    public void NetworkAdapterMenuHelper_PopulatesAutoAndPreservesSavedSelection()
    {
        RunOnSta(() =>
        {
            Strings.Current = Lang.En;
            var host = new System.Windows.Controls.Grid();
            var menu = new System.Windows.Controls.ContextMenu();
            var settings = new AppSettings
            {
                PreferredNetworkAdapterId = "{missing-test-adapter}",
                PreferredNetworkAdapterName = "Offline Adapter"
            };

            int callbacks = 0;
            NetworkAdapterMenuHelper.Populate(
                host,
                menu.Items,
                settings,
                onSelected: () => callbacks++,
                persistChanges: false);

            var autoItem = Assert.IsType<System.Windows.Controls.MenuItem>(menu.Items[0]);
            Assert.Equal(Strings.T("NetworkAdapterAuto"), autoItem.Header);
            Assert.False(autoItem.IsChecked);

            var savedFallback = menu.Items.OfType<System.Windows.Controls.MenuItem>().Last();
            Assert.True(savedFallback.IsChecked);

            autoItem.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
            Assert.Equal(1, callbacks);
            Assert.Equal(string.Empty, settings.PreferredNetworkAdapterId);
        });
    }

    [Fact]
    public void TrafficGraphControl_PausedBadgeTopOffset_DefaultsAndCanBeConfigured()
    {
        RunOnSta(() =>
        {
            var graph = new TrafficGraphControl();
            Assert.Equal(8.0, graph.PausedBadgeTopOffset);

            graph.PausedBadgeTopOffset = 20.0;
            Assert.Equal(20.0, graph.PausedBadgeTopOffset);

            graph.IsPaused = true;
            graph.Measure(new System.Windows.Size(260, 54));
            graph.Arrange(new System.Windows.Rect(0, 0, 260, 54));
        });
    }

    [Fact]
    public void TrafficMonitorView_OnSpeedUpdated_OffUiThread_DoesNotThrow()
    {
        RunOnSta(() =>
        {
            var view = new TrafficMonitorView(new AppSettings());
            view.Activate();
            try
            {
                var snapshot = new NetworkSpeedSnapshot(12_000, 4_000, 12_000, 4_000, "Test Adapter", true);
                var ex = Record.Exception(() =>
                    Task.Run(() => view.OnSpeedUpdated(snapshot)).GetAwaiter().GetResult());
                Assert.Null(ex);
            }
            finally
            {
                view.Deactivate();
            }
        });
    }
}

