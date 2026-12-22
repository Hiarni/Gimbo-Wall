using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>Under the pointer the traffic list kept its old values too: a program that stopped still showed its last speed.</summary>
public sealed class TrafficListOrderTests
{
    private static ProcessBandwidthUsage U(string name, double down) => new($@"C:\Apps\{name}.exe", name, down, 0, 0, 0);

    [Fact]
    public void RowsKeepTheirPlacesWhileTheirValuesMove()
    {
        var shown = new[] { U("A", 500), U("B", 300), U("C", 100) };
        var fresh = new[] { U("C", 900), U("A", 200), U("D", 50) };

        var kept = TrafficMonitorView.KeepOrder(shown, fresh);

        Assert.Equal(["A", "B", "C", "D"], kept.Select(k => k.DisplayName));
        Assert.Equal([200d, 0d, 900d, 50d], kept.Select(k => k.DownloadBps));
    }
}
