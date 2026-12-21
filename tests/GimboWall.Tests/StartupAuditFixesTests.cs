using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class StartupAuditFixesTests
{
    private const string Exe = @"C:\Program Files\Gimbo Wall\GimboWall.exe";

    [Fact]
    public void APortableCopyDoesNotTakeTheLogonStartFromTheInstalledOne()
    {
        const string portable = @"C:\Tools\GimboWall\GimboWall.exe";
        const string olderPortable = @"C:\Tools\GimboWall 3.2.3\GimboWall.exe";
        const string oldInstall = @"D:\Apps\Gimbo Wall\GimboWall.exe";
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Exe, @"C:\Program Files\Gimbo Wall\unins000.exe", portable, olderPortable, oldInstall, @"D:\Apps\Gimbo Wall\unins000.exe",
        };
        Assert.True(StartupHelper.KeepsInstalledCopy(Exe, portable, files.Contains));
        Assert.False(StartupHelper.KeepsInstalledCopy(olderPortable, portable, files.Contains)); // an older portable copy gives it up
        Assert.False(StartupHelper.KeepsInstalledCopy(oldInstall, Exe, files.Contains));        // installed copy takes it from an old install
        Assert.False(StartupHelper.KeepsInstalledCopy(Exe, portable, _ => false));              // installed copy deleted: take over
        Assert.False(StartupHelper.KeepsInstalledCopy(Exe.ToUpperInvariant(), Exe, files.Contains)); // its own task
        Assert.False(StartupHelper.KeepsInstalledCopy(null, portable, files.Contains));        // no task yet
    }

    [Fact]
    public void OnlyAnotherProcessOfTheSameExecutableCountsAsRunningInstance()
    {
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, []));                                   // mutex squatted, nobody running
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, [(10, Exe)]));                          // only ourselves
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, [(11, @"C:\Users\x\AppData\GimboWall.exe")])); // same name, other file
        Assert.False(StartupHelper.IsAnotherInstance(Exe, 10, [(11, null)]));                         // path unreadable
        Assert.False(StartupHelper.IsAnotherInstance(null, 10, [(11, Exe)]));
        Assert.True(StartupHelper.IsAnotherInstance(Exe, 10, [(10, Exe), (11, Exe.ToLowerInvariant())]));
    }

    [Fact]
    public void SchtasksFallbackReadsTheDefinitionFromTheProtectedDataFolder()
    {
        var file = ScheduledTask.NewXmlFile();
        Assert.Equal(DataFolderSecurity.DataDirectory, Path.GetDirectoryName(file));
        Assert.NotEqual(ScheduledTask.NewXmlFile(), file);

        Assert.Equal(["/Create", "/TN", "GimboWall", "/XML", file, "/F"], ScheduledTask.CreateArguments("GimboWall", file, asSystem: false));
        Assert.Equal(["/Create", "/TN", "R", "/XML", file, "/F", "/RU", "SYSTEM", "/RL", "HIGHEST"], ScheduledTask.CreateArguments("R", file, asSystem: true));
    }

    [Fact]
    public void AllowAllSkipsCardsOutsideTheViewportEvenWithTwoCards()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var resolved = new List<(string AppPath, PopupDecision Decision)>();
            // Topmost like the real stack: Allow is refused while another program's window lies above it.
            var win = new PromptStackWindow { Opacity = 0 };
            win.CardResolved += (card, decision, _) => resolved.Add((card.Event.AppPath, decision));
            // At the default position (bottom) a new card goes on top: the later one is the first in the list.
            win.AddCard(new ConnectionEvent { AppPath = @"C:\Tests\Hidden.exe", RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP" });
            win.AddCard(new ConnectionEvent { AppPath = @"C:\Tests\Seen.exe", RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP" });
            win.Show();

            // What a large text size on a small screen does: the viewport only fits the first card.
            var first = (FrameworkElement)win.CardsContainer.Children[0];
            win.CardsScrollViewer.MaxHeight = first.ActualHeight + 2;
            win.UpdateLayout();

            win.AllowAllBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            Assert.Contains((@"C:\Tests\Seen.exe", PopupDecision.AllowAlways), resolved);
            Assert.DoesNotContain(resolved, r => r.AppPath == @"C:\Tests\Hidden.exe");
            Assert.Equal(1, win.ActiveCount);
            win.Close();
        });
    }
}
