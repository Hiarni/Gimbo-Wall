using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class UiScaleTests
{
    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(1.3, 1.3)]
    [InlineData(1.05, 1.05)]
    [InlineData(1.45, 1.45)]
    [InlineData(1.5, 1.5)]
    [InlineData(1.23, 1.25)]
    [InlineData(2.0, 1.0)]
    [InlineData(0.0, 1.0)]
    [InlineData(0.99, 1.0)]
    public void TextSizeStaysBetween100And150PercentInStepsOf5(double stored, double expected)
    {
        var restored = JsonSerializer.Deserialize<AppSettings>($$"""{"UiScale":{{stored.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}""")!;
        var live = new AppSettings();
        live.ApplyRestoredPreferences(restored);
        Assert.Equal(expected, live.UiScale);
    }

    [Fact]
    public void AWindowGrowsWithTheTextAndAWidthItsCodeSetsCountsAsTheNewBase()
    {
        Exception? failure = null;
        var t = new Thread(() =>
        {
            try
            {
                var w = new Window { Content = new Border(), SizeToContent = SizeToContent.Height, Width = 400, MinHeight = 100 };
                UiScale.Factor = 1.5;
                UiScale.ApplyTo(w);
                Assert.Equal(600, w.Width);
                Assert.Equal(150, w.MinHeight);
                UiScale.ApplyTo(w); // applying twice does not scale twice
                Assert.Equal(600, w.Width);
                w.Width = 300; // e.g. UpdateNoticeWindow narrowing itself for a small screen
                UiScale.ApplyTo(w);
                Assert.Equal(450, w.Width);
                UiScale.Factor = 1.0;
                UiScale.ApplyTo(w);
                Assert.Equal(300, w.Width);
                Assert.Equal(100, w.MinHeight);
            }
            catch (Exception ex) { failure = ex; }
            finally { UiScale.Factor = 1.0; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (failure != null) throw failure;
    }
}
