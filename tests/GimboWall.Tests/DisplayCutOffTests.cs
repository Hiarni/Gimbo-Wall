using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.UI;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>Texts and symbols that were cut off or missing, laid out from the real views.</summary>
public class DisplayCutOffTests
{
    [Fact]
    public void BothLiveSpeedsFitTheColumnOfTheRuleList() => PromptStackWindowTests.RunInSta(() =>
    {
        var xaml = Source("MainWindow.xaml");
        var template = Regex.Match(xaml, "<DataTemplate x:Key=\"RuleLastActiveCell\">.*?</DataTemplate>", RegexOptions.Singleline).Value;
        var width = double.Parse(Regex.Match(xaml, "x:Name=\"RulesActivityColumn\" Width=\"(\\d+)\"").Groups[1].Value);
        var busy = new ProcessActivityInfo(ProcessActivityLevel.ActiveAllowed, 1, null, null, DateTime.UtcNow, DateTime.MinValue, 1000 * 1024, 1000 * 1024);
        var cell = new ContentPresenter
        {
            ContentTemplate = (DataTemplate)XamlReader.Parse(template.Replace("x:Key=\"RuleLastActiveCell\"", Namespaces)),
            Content = new { BandwidthSpeedText = AppRuleRow.SpeedText(busy), HasActiveBandwidth = true, LastActiveText = "", ActivityTooltip = "", IsActiveTraffic = true, IsBlockedAttempts = false },
        };
        Layout(cell, width);

        var speed = All<TextBlock>(cell).Single(t => t.Text.Contains('↓'));
        Assert.Contains("↑", speed.Text);
        AssertWhole(speed, cell);
    });

    [Fact]
    public void EveryKindOfNotificationHasItsSymbol() => PromptStackWindowTests.RunInSta(() =>
    {
        var path = Path.Combine(Path.GetTempPath(), $"gimbowall-notif-icons-{Guid.NewGuid():N}.json");
        try
        {
            var view = new NotificationsView();
            view.Initialize(new NotificationStore(path), (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask, () => { }, () => { });
            foreach (var kind in Enum.GetValues<AppNotificationKind>())
            {
                var item = new ContentPresenter
                {
                    ContentTemplate = view.NotifList.ItemTemplate,
                    Content = NotificationItemVm.From(new AppNotification { Kind = kind, AppPath = @"C:\Apps\Demo.exe", AppName = "Demo" }, false),
                };
                Layout(item, 800);
                var symbols = (Panel)VisualTreeHelper.GetParent(All<Image>(item).First());
                Assert.True(symbols.Children.OfType<UIElement>().Count(c => c.Visibility == Visibility.Visible) == 1, kind.ToString());
            }
        }
        finally { File.Delete(path); }
    });

    [Theory]
    [InlineData(Lang.De, "Alt+Shift+W")]
    [InlineData(Lang.En, "Alt+Shift+W")]
    [InlineData(Lang.De, "Ctrl+Alt+Shift+Win+PageDown")]
    public void TheTrayMenuShowsItsTextsWhole(Lang lang, string shortcut) => PromptStackWindowTests.RunInSta(() =>
    {
        var xaml = Regex.Replace(Source("Tray", "TrayContextMenuWindow.xaml"), "\\s(x:Class=\"[^\"]*\"|[A-Za-z]+=\"[A-Za-z]+_[A-Za-z]+\")", "");
        var menu = (Window)XamlReader.Parse(xaml);
        var status = (TextBlock)menu.FindName("ProtectionStatusText");
        var label = (TextBlock)menu.FindName("OpenAppText");
        var keys = (TextBlock)menu.FindName("OpenAppGestureText");
        var before = Strings.Current;
        try
        {
            Strings.Current = lang;
            status.Text = $"{Strings.T("ProtectionActive")} ({Strings.T("FooterSimulated")})";
            label.Text = Strings.T("HideGimboWall");
        }
        finally { Strings.Current = before; }
        keys.Text = GlobalHotkeyService.FormatCompact(shortcut);

        var root = (FrameworkElement)menu.Content;
        menu.Content = null;
        Layout(root, menu.Width);

        Assert.Equal(TextTrimming.None, keys.TextTrimming);
        foreach (var text in new[] { status, label, keys }) AssertWhole(text, root);
        var toggle = (FrameworkElement)menu.FindName("MasterSwitch");
        Assert.True(Bounds(status, root).Right <= Bounds(toggle, root).Left);
        Assert.True(Bounds((FrameworkElement)menu.FindName("MainCardHost"), root).Right <= menu.Width);
    });

    private const string Namespaces = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

    private static string Source(params string[] file) =>
        File.ReadAllText(Path.Combine([StringsTests.RepositoryRoot(), "src", "GimboWall.UI", .. file]));

    private static void Layout(FrameworkElement element, double width)
    {
        element.Measure(new Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(0, 0, width, element.DesiredSize.Height));
        element.UpdateLayout();
    }

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    /// <summary>WPF cuts off by a clip on the element that got too little room: none may cut into the text.</summary>
    private static void AssertWhole(TextBlock text, FrameworkElement root)
    {
        Assert.True(text.ActualWidth > 0);
        for (FrameworkElement? e = text; e != null; e = VisualTreeHelper.GetParent(e) as FrameworkElement)
        {
            if (LayoutInformation.GetLayoutClip(e) is { } clip)
            {
                var at = e == text ? new Rect(text.RenderSize) : text.TransformToAncestor(e).TransformBounds(new Rect(text.RenderSize));
                Assert.True(clip.Bounds.Contains(at), $"„{text.Text}“: {at} in {clip.Bounds}");
            }
            if (e == root) return;
        }
    }

    private static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit) yield return hit;
            foreach (var below in All<T>(child)) yield return below;
        }
    }
}
