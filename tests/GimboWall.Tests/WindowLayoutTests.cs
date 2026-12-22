using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class WindowLayoutTests
{
    /// <summary>Started into the tray, the hidden window skipped the fill: it opened at normal size and was saved as not maximized.</summary>
    [Fact]
    public void AWindowStillHiddenInTheTrayIsMaximizedToo()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen!;
            var settings = new AppSettings
            {
                MainWindowBoundsSaved = true,
                MainWindowMonitor = screen.DeviceName,
                MainWindowLeft = screen.WorkingArea.Left + 10,
                MainWindowTop = screen.WorkingArea.Top + 10,
                MainWindowWidth = 800,
                MainWindowHeight = 600,
                MainWindowMaximized = true,
            };
            var win = new Window { ShowInTaskbar = false, MinWidth = 200, MinHeight = 200 };
            new WindowInteropHelper(win).EnsureHandle();

            WindowLayoutPersistence.Restore(win, settings);
            win.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

            Assert.False(win.IsVisible);
            Assert.True(WorkAreaMaximize.IsFilled(win));
            win.Close();
        });
    }
}
