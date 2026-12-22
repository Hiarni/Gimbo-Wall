using System.Runtime.ExceptionServices;
using GimboWall.Common.Settings;
using GimboWall.UI.Controls;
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
