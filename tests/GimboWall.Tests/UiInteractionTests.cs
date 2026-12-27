using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI;
using GimboWall.UI.Controls;
using GimboWall.UI.Converters;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;
using GimboWall.UI.Views;
using ComboBox = System.Windows.Controls.ComboBox;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;

namespace GimboWall.Tests;

public class UiInteractionTests
{
    private static void Pump(DispatcherPriority until = DispatcherPriority.Background) =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, until);

    private static ConnectionEvent Ev(string path) => new()
    {
        AppPath = path, RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP", Direction = Direction.Outbound, ProcessId = 4242
    };

    private static PromptStackWindow Stack(int cards)
    {
        var win = new PromptStackWindow { Topmost = false, Opacity = 0, ShowActivated = false };
        for (int i = 0; i < cards; i++) win.AddCard(Ev($@"C:\Tests\Card{i}.exe"));
        win.Show();
        Pump();
        return win;
    }

    /// <summary>Two cards taller than any screen, their height depending on the width as with wrapped text.</summary>
    private static PromptStackWindow TallStack(int words = 5000)
    {
        var win = Stack(2);
        foreach (var card in win.CardsContainer.Children.OfType<PromptCardControl>())
        {
            card.ScopeLbl.Visibility = Visibility.Visible;
            card.ScopeLbl.Text = string.Join(' ', Enumerable.Repeat("w", words));
        }
        win.UpdateLayout();
        return win;
    }

    /// <summary>Two passes at two widths each fired SizeChanged, which asked for the next recalculation: the window froze.</summary>
    [Fact]
    public void ACardResizedByTheRecalculationDoesNotAskForAnother()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var win = TallStack();
            var card = win.CardsContainer.Children.OfType<PromptCardControl>().First();
            var resized = 0;
            // Past the limit the texts go, so the endless case ends too.
            card.SizeChanged += (_, _) =>
            {
                if (++resized <= 40) return;
                foreach (var c in win.CardsContainer.Children.OfType<PromptCardControl>()) c.ScopeLbl.Text = "";
            };
            win.RecalculateLayoutAndPosition();
            Pump(DispatcherPriority.ContextIdle);
            Assert.InRange(resized, 1, 10);
            win.DismissAll();
        });
    }

    /// <summary>The guard must only hold during the recalculation: a card that grows later still puts the stack back in its corner.</summary>
    [Fact]
    public void ACardThatGrowsLaterPlacesTheStackAgain()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var win = Stack(1);
            Pump(DispatcherPriority.ContextIdle);
            var bottom = win.Top + win.ActualHeight;
            var card = win.CardsContainer.Children.OfType<PromptCardControl>().First();
            card.Height = card.ActualHeight + 80;
            Pump(DispatcherPriority.ContextIdle);
            Assert.Equal(bottom, win.Top + win.ActualHeight, 2.0);
            win.DismissAll();
        });
    }

    /// <summary>Windows caps a window near the screen's height: the scroll area then stuck out below, with the lower card's buttons.</summary>
    [Fact]
    public void AStackTallerThanTheScreenEndsInsideTheWindow()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var win = TallStack();
            win.RecalculateLayoutAndPosition();
            var end = win.CardsScrollViewer.TranslatePoint(new Point(0, win.CardsScrollViewer.ActualHeight), win).Y;
            Assert.InRange(end, 1, win.ActualHeight + 1);
            win.DismissAll();
        });
    }

    /// <summary>A card that grew later pushed the stack into the warning beside it, which stayed where it was.</summary>
    [Fact]
    public void AnUrgentNoticeIsPlacedAgainWhenThePromptGrows()
    {
        WithSettings(() =>
        {
            var toast = new AppInfoToast { Opacity = 0, ShowActivated = false };
            toast.AddOrUpdateItem("Publisher", "x", @"C:\b.exe", ToastBadgeType.Danger, internet: false, urgent: true);
            toast.Show();
            var win = Stack(1);
            AppInfoToast._activeWindow = toast;
            try
            {
                var place = toast.Left;
                toast.Left = place - 200;
                win.RecalculateLayoutAndPosition();
                Assert.Equal(place, toast.Left, 1.0);
            }
            finally
            {
                AppInfoToast._activeWindow = null;
                toast.Close();
                win.DismissAll();
            }
        });
    }

    /// <summary>Copying a path on the lower card must not throw the reader back to the top.</summary>
    [Fact]
    public void ARecalculatedStackStaysWhereItWasScrolledTo()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            // Taller than the work area, yet lower than the height Windows caps: the scroll bar goes off and on again.
            var win = TallStack(words: 1700);
            Pump(DispatcherPriority.ContextIdle);
            win.CardsScrollViewer.ScrollToVerticalOffset(100);
            win.UpdateLayout();
            var before = win.CardsScrollViewer.VerticalOffset;
            Assert.Equal(100, before);
            win.RecalculateLayoutAndPosition();
            win.UpdateLayout();
            Assert.Equal(before, win.CardsScrollViewer.VerticalOffset, 1);
            win.DismissAll();
        });
    }

    private static void WithSettings(Action action)
    {
        var property = typeof(App).GetProperty(nameof(App.Settings))!;
        var before = App.Settings;
        PromptStackWindowTests.RunInSta(() =>
        {
            property.SetValue(null, new GimboWall.Common.Settings.AppSettings());
            try { action(); }
            finally { property.SetValue(null, before); }
        });
    }

    [Fact]
    public void AnUrgentNoticeStaysWhenAPromptOpens()
    {
        WithSettings(() =>
        {
            var toast = new AppInfoToast { Opacity = 0, ShowActivated = false };
            toast.AddOrUpdateItem("Version", "x", @"C:\a.exe", ToastBadgeType.Info, internet: false);
            toast.AddOrUpdateItem("Publisher", "x", @"C:\b.exe", ToastBadgeType.Danger, internet: false, urgent: true);
            toast.Show();
            toast.CloseUnlessUrgent();
            Assert.True(toast.IsVisible);
            Assert.Single(toast.CardsContainer.Children);
            toast.Close();

            var plain = new AppInfoToast { Opacity = 0, ShowActivated = false };
            plain.AddOrUpdateItem("Version", "x", @"C:\a.exe", ToastBadgeType.Info, internet: false);
            plain.Show();
            plain.CloseUnlessUrgent();
            Pump();
            Assert.False(plain.IsVisible);
        });
    }

    [Fact]
    public void TheNewestNoticeIsInViewPastTheSecond()
    {
        WithSettings(() =>
        {
            var toast = new AppInfoToast { Opacity = 0, ShowActivated = false };
            toast.AddOrUpdateItem("One", "x", @"C:\a.exe", ToastBadgeType.Info, internet: false);
            toast.Show();
            toast.AddOrUpdateItem("Two", "x", @"C:\b.exe", ToastBadgeType.Info, internet: false);
            toast.AddOrUpdateItem("Three", "x", @"C:\c.exe", ToastBadgeType.Danger, internet: false);
            Pump();
            var last = (FrameworkElement)toast.CardsContainer.Children[2];
            var top = last.TransformToAncestor(toast.CardsScrollViewer).Transform(new Point()).Y;
            // The card slides in by a few pixels.
            Assert.InRange(top + last.ActualHeight, 1, toast.CardsScrollViewer.ActualHeight + 20);
            toast.Close();
        });
    }

    [Fact]
    public void OnlyTheProgramNameOfANoticeIsBold()
    {
        Assert.Equal(-1, AppInfoToast.NameEnd("Git ist nicht mehr von ACME signiert (jetzt: Unsigniert)."));
        Assert.Equal(4, AppInfoToast.NameEnd("Git: Version 2 (neu)"));
        Assert.Equal(3, AppInfoToast.NameEnd("Git version changed from 1 to 2"));
    }

    [Fact]
    public void TimeAgoCountsRealTimeAcrossAClockChange()
    {
        var then = new DateTime(2026, 10, 25, 0, 50, 0, DateTimeKind.Utc); // 02:50 summer time
        Assert.Equal(Strings.T("NotifMinutesAgo", 20), NotificationItemVm.FormatRelative(then, then.AddMinutes(20)));
        Assert.Equal(Strings.T("NotifHoursAgo", 2), NotificationItemVm.FormatRelative(then, then.AddHours(2)));
    }

    /// <summary>Scrolling on after picking a value went on changing it, once per wheel step.</summary>
    [Fact]
    public void TheWheelOverAClosedDropDownScrollsThePageInstead()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            ComboBoxWheel.Register();
            var box = new ComboBox { ItemsSource = new[] { "10", "20", "30" }, SelectedIndex = 0 };
            var scroller = new ScrollViewer { Content = new StackPanel { Children = { box, new Border { Height = 2000 } } }, Height = 200 };
            var win = new Window { Content = scroller, Width = 300, Height = 250, Opacity = 0, AllowsTransparency = true, WindowStyle = WindowStyle.None };
            win.Show();
            box.Focus();
            Pump(DispatcherPriority.ContextIdle); // getting the focus scrolls the box into view first
            win.UpdateLayout();
            var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
            box.RaiseEvent(wheel);
            Assert.True(wheel.Handled);
            Pump(DispatcherPriority.ContextIdle);
            win.UpdateLayout();
            Assert.Equal(0, box.SelectedIndex);
            Assert.True(scroller.VerticalOffset > 0);
            win.Close();
        });
    }

    [Fact]
    public void TheRowInUseKeepsTheKeyboardWhenTheTrafficListIsRebuilt()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            static ProcessBandwidthUsage U(string n, double down) => new($@"C:\Apps\{n}.exe", n, down, 0, 0, 0);
            var view = new TrafficMonitorView();
            var win = new Window { Content = view, Width = 1000, Height = 800, Opacity = 0, AllowsTransparency = true, WindowStyle = WindowStyle.None };
            win.Show();
            win.Activate();
            view.ConsumersList.Visibility = Visibility.Visible;
            view.ShowRows([U("A", 900), U("B", 500)]);
            view.UpdateLayout();
            var button = Buttons(view.ConsumersList).First(b => b.Tag as string == @"C:\Apps\B.exe");
            button.Focus();
            if (!view.ConsumersList.IsKeyboardFocusWithin) { win.Close(); return; } // no desktop focus in this session

            view.ShowRows([U("B", 900), U("A", 100)]);
            Assert.NotSame(button, Keyboard.FocusedElement);
            Assert.Equal(@"C:\Apps\B.exe", Assert.IsType<Button>(Keyboard.FocusedElement).Tag);
            win.Close();
        });

        static IEnumerable<Button> Buttons(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is Button b) yield return b;
                foreach (var x in Buttons(c)) yield return x;
            }
        }
    }

    [Fact]
    public void ALookupStillRunningDoesNotOpenAClosedDetailPanelAgain()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var view = new ConnectionsLogView();
            var version = typeof(ConnectionsLogView).GetField("_detailVersion", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var before = (int)version.GetValue(view)!;
            view.SyncDetails();
            Assert.NotEqual(before, (int)version.GetValue(view)!);
            // The grid's own copy left out most columns and threw while the clipboard was in use.
            Assert.False(ApplicationCommands.Copy.CanExecute(null, view.LogGrid));
        });
    }

    /// <summary>One rule covers a whole Store package: the row stayed grey while another program of the package was loading.</summary>
    [Fact]
    public void ARuleRowShowsTheActivityOfItsWholePackage()
    {
        const string rule = @"C:\Program Files\WindowsApps\Gimbo.RowTest_1.0.0.0_x64__8wekyb3d8bbwe\A.exe";
        const string other = @"C:\Program Files\WindowsApps\Gimbo.RowTest_2.0.0.0_x64__8wekyb3d8bbwe\B.exe";
        Assert.Equal(ProcessActivityLevel.Idle, ProcessTrafficTracker.Instance.GetActivity(rule).Level);
        ProcessTrafficTracker.Instance.RecordActivity(other, "203.0.113.5", 443);
        Assert.Equal(ProcessActivityLevel.ActiveAllowed, ProcessTrafficTracker.Instance.GetActivity(rule).Level);
        Assert.Equal(ProcessActivityLevel.Idle, ProcessTrafficTracker.Instance.GetActivity(@"C:\Apps\Unrelated.exe").Level);

        var sum = ProcessBandwidthService.Sum(rule, [new(rule, "A", 100, 1, 10, 20), new(other, "B", 200, 2, 30, 40)])!;
        Assert.Equal((rule, 300d, 3d, 40L, 60L), (sum.AppPath, sum.DownloadBps, sum.UploadBps, sum.TotalBytesIn, sum.TotalBytesOut));
    }

    [Fact]
    public void AnIconMissingAtFirstShowsOnceTheFileIsThere()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gw-icon-{Guid.NewGuid():N}.exe");
        var converter = new PathToIconConverter();
        try
        {
            Assert.Null(converter.Convert(path, typeof(ImageSource), null!, null!));
            File.Copy(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"), path);
            Assert.NotNull(converter.Convert(path, typeof(ImageSource), null!, null!));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ThePressThatClosedTheFlyoutDoesNotOpenItAgain()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var flyout = new TopBandwidthFlyout();
            var target = new Border();
            flyout._closedByPress = true;
            flyout.Toggle(target);
            Assert.False(flyout.FlyoutPopup.IsOpen);
            Assert.False(flyout._closedByPress);
        });
    }

    [Fact]
    public void SmallDisplayRules()
    {
        Assert.Equal([2, 2, 2, 4, 4, 6], new long[] { 0, 1, 2, 3, 4, 5 }.Select(TimelineChart.ScaleTop));

        var usage = new ProcessBandwidthUsage("C:\\x\\rechnung\u202Efdp.exe", "x", 0, 0, 0, 0);
        Assert.DoesNotContain('\u202E', usage.ShownPath);

        Assert.Null(new StatItem().TooltipText);

        PromptStackWindowTests.RunInSta(() =>
        {
            Assert.True(MainWindow.ActsOnItsOwn(new CountryFlagMark()));
            Assert.False(MainWindow.ActsOnItsOwn(new Border()));
            Assert.True(new ConfirmDialog("t", "m", "OK", null!, ConfirmIconType.Warning).OkBtn.IsCancel);

            var chart = new LiveTrafficGraphProbe();
            chart.PauseMidway();
            Assert.Equal(chart.Graph.CurrentMaxScale, chart.Graph.RenderedMaxScale);
        });
    }

    private sealed class LiveTrafficGraphProbe
    {
        public TrafficGraphControl Graph { get; } = new();
        public void PauseMidway()
        {
            typeof(TrafficGraphControl).GetField("_targetMax", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(Graph, 1e7);
            Graph.IsPaused = true;
        }
    }

    [Fact]
    public void TextsFollowTheLanguageAndTheDay()
    {
        var before = Strings.Current;
        try
        {
            Strings.Current = Lang.De;
            Assert.Equal("Strg+5 / Strg+,", KeyboardShortcuts.Localized("Ctrl+5 / Ctrl+,"));
            Assert.Equal("Entf", KeyboardShortcuts.Localized("Del"));
            var at = new DateTime(2026, 12, 20, 14, 30, 0);
            Assert.DoesNotContain("20.12", SettingsView.LastCheckedText(at, at.AddHours(1)));
            Assert.Contains("20.12", SettingsView.LastCheckedText(at, at.AddDays(7)));
            Strings.Current = Lang.En;
            Assert.Equal("Del", KeyboardShortcuts.Localized("Del"));
        }
        finally { Strings.Current = before; }
    }
}
