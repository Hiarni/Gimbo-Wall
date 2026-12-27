using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Converters;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>Copying to a NAS ran at full speed on the adapter and had no row in the list: the Windows kernel sends it.</summary>
public sealed class SystemTrafficTests
{
    private static ProcessBandwidthUsage Row(string path) => new(path, "Name", 5000, 0, 0, 0);

    [Fact]
    public void TheKernelCountsAsSystemAndTheIdleProcessNot()
    {
        Assert.Equal("System", ProcessBandwidthService.Instance.TracePath(4));
        Assert.Null(ProcessBandwidthService.Instance.TracePath(0));
        Assert.Equal(Environment.ProcessPath, ProcessBandwidthService.Instance.TracePath(Environment.ProcessId), ignoreCase: true);
    }

    [Fact]
    public void TheSystemRowExplainsItselfAndOffersNoBlock()
    {
        Assert.Equal(Strings.T("TrafficSystemNote"), Row("System").ShownPath);
        Assert.Equal(@"C:\Apps\A.exe", Row(@"C:\Apps\A.exe").ShownPath);
        Assert.NotNull(new PathToIconConverter().Convert("System", typeof(object), null!, CultureInfo.InvariantCulture));

        var button = new AppBlockedVisibilityConverter { Invert = true };
        Assert.Equal(Visibility.Collapsed, button.Convert("System", typeof(Visibility), null!, CultureInfo.InvariantCulture));
        Assert.Equal(Visibility.Visible, button.Convert(@"C:\Apps\A.exe", typeof(Visibility), null!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void TheSystemRowHasNoFileInItsMenu() => PromptStackWindowTests.RunInSta(() =>
    {
        var view = new TrafficMonitorView(new AppSettings());
        var menu = (ContextMenu)view.FindResource("TrafficItemContextMenu");
        int Files(string path)
        {
            menu.PlacementTarget = new Border { DataContext = Row(path) };
            view.ContextMenu_Opened(menu, new RoutedEventArgs());
            return menu.Items.OfType<MenuItem>().Count(i => i.Tag is "file" && i.Visibility == Visibility.Visible);
        }
        Assert.Equal(0, Files("System"));
        Assert.Equal(2, Files(@"C:\Apps\A.exe"));
    });
}
