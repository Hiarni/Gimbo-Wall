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

    [Fact]
    public void TrafficGraph_SettledFrame_NeedsNoRerender()
    {
        RunOnSta(() =>
        {
            var graph = new TrafficGraphControl { MaxSamples = 10 };
            graph.SwitchTimeframe(10, Array.Empty<TrafficHistoryPoint>(), new NetworkSpeedSnapshot(0, 0, 0, 0, "A", true));
            // Scale settled and no hover: the slide runs on the transform alone.
            Assert.False(graph.OnAnimationFrame(0.1, finished: false));

            graph.ExternalMaxScale = 10_000_000;
            graph.UpdateData(Array.Empty<TrafficHistoryPoint>(), new NetworkSpeedSnapshot(1, 1, 0, 0, "A", true));
            Assert.Equal(10_000_000, graph.CurrentMaxScale);
            Assert.False(graph.OnAnimationFrame(0.1, finished: false));
        });
    }
}
