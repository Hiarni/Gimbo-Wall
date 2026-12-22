using System.IO;
using System.Runtime.ExceptionServices;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Controls;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class UiFixes203Tests
{
    private static void RunOnSta(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { captured = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (captured != null) ExceptionDispatchInfo.Capture(captured).Throw();
    }

    [Theory]
    [InlineData(60, "60s")]
    [InlineData(300, "5 min")]
    [InlineData(600, "10 min")]
    public void RangeLabel_NamesTheChosenWindow(int seconds, string expected) =>
        Assert.Equal(expected, TrafficMonitorView.RangeLabel(seconds));

    [Fact]
    public void TrafficMonitorView_PeakLabel_NamesTheWindow()
    {
        RunOnSta(() =>
        {
            var view = new TrafficMonitorView(new AppSettings());
            Assert.Contains("(60s)", view.DownPeakLbl.Text);
            Assert.Equal(view.DownPeakLbl.Text, view.UpPeakLbl.Text);
        });
    }

    /// <summary>WPF raises ToolTipOpening only for an element that already has a tooltip: without one the widget's texts never showed.</summary>
    [Fact]
    public void AToolTipOpeningHandlerNeedsAToolTipToOpen()
    {
        var ui = Path.Combine(StringsTests.RepositoryRoot(), "src", "GimboWall.UI");
        var handlers = Directory.EnumerateFiles(ui, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .SelectMany(f => System.Xml.Linq.XDocument.Load(f).Descendants()).Where(e => e.Attribute("ToolTipOpening") != null).ToList();
        Assert.NotEmpty(handlers);
        Assert.All(handlers, e => Assert.NotNull(e.Attribute("ToolTip")));
    }

    /// <summary>Without a frame the keyboard focus is invisible. Prompts take no focus, menu and list items light up on their own.</summary>
    [Fact]
    public void NoStyleHidesTheKeyboardFocus()
    {
        var ui = Path.Combine(StringsTests.RepositoryRoot(), "src", "GimboWall.UI");
        var hidden = Directory.EnumerateFiles(ui, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\") && !f.Contains(@"\Popup\"))
            .SelectMany(f => System.Xml.Linq.XDocument.Load(f).Descendants()
                .Where(e => e.Name.LocalName == "Setter" && (string?)e.Attribute("Property") == "FocusVisualStyle" && (string?)e.Attribute("Value") == "{x:Null}")
                .Select(e => e.Parent!)
                .Where(style => !style.ToString().Contains("IsKeyboardFocus") && !style.ToString().Contains("IsHighlighted"))
                .Where(style => !style.Elements().Any(s => (string?)s.Attribute("Property") is "Focusable" or "IsTabStop" && (string?)s.Attribute("Value") == "False"))
                .Select(style => Path.GetFileName(f) + ": " + style.Attributes().LastOrDefault()));
        Assert.Empty(hidden);
    }

    [Theory]
    [InlineData(ToastBadgeType.Success, false, "AKTIV")]
    [InlineData(ToastBadgeType.Danger, false, "WARNUNG")]
    [InlineData(ToastBadgeType.Success, true, "ONLINE")]
    [InlineData(ToastBadgeType.Danger, true, "OFFLINE")]
    public void OnlyAConnectionNoticeSaysOnlineOrOffline(ToastBadgeType type, bool internet, string expected)
    {
        var before = Strings.Current;
        try
        {
            Strings.Current = Lang.De;
            Assert.Equal(expected, AppInfoToast.BadgeTextFor(type, internet));
        }
        finally { Strings.Current = before; }
    }

    [Fact]
    public void TrafficGraph_SettledFrame_NeedsNoRerender()
    {
        RunOnSta(() =>
        {
            var graph = new TrafficGraphControl { MaxSamples = 10 };
            graph.SwitchTimeframe(10, Array.Empty<TrafficHistoryPoint>(), new NetworkSpeedSnapshot(0, 0, 0, 0, "A", true));
            // Scale settled and no hover: the slide runs on the transform alone.
            Assert.False(graph.OnAnimationFrame(0.1, finished: false));

            graph.UpdateData(Array.Empty<TrafficHistoryPoint>(), new NetworkSpeedSnapshot(10_000_000, 1, 0, 0, "A", true));
            Assert.Equal(11_500_000, graph.CurrentMaxScale, 1);
            Assert.False(graph.OnAnimationFrame(0.1, finished: false));
        });
    }
}
