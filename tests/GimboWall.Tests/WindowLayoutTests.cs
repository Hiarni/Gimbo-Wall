using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class WindowLayoutTests
{
    /// <summary>Dragged out of the filled state, the window stays under the pointer, at the same share of the title bar.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(960, 480)]
    [InlineData(1900, 950)]
    public void ADraggedFilledWindowStaysUnderThePointer(double pointerX, double expectedOffset)
    {
        var origin = WorkAreaMaximize.DragOrigin(new Rect(100, 20, 1920, 1040), new Point(pointerX, 15), restoredWidth: 960);

        Assert.Equal(20, origin.Y);
        Assert.Equal(expectedOffset, 100 + pointerX - origin.X, 3);
    }

    /// <summary>With the search closed, Tab in a rule list went nowhere. The list is one stop, so Tab leaves it instead of walking every cell.</summary>
    [Fact]
    public void TabLeavesARuleList()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var grid = new System.Windows.Controls.DataGrid { IsReadOnly = true, ItemsSource = new[] { "a", "bb", "ccc" }, Height = 100 };
            System.Windows.Input.KeyboardNavigation.SetTabNavigation(grid, System.Windows.Input.KeyboardNavigationMode.Once);
            var after = new System.Windows.Controls.Button();
            var panel = new System.Windows.Controls.StackPanel();
            panel.Children.Add(grid);
            panel.Children.Add(after);
            var win = new Window { ShowInTaskbar = false, ShowActivated = false, Left = -5000, Top = -5000, Width = 300, Height = 300, Content = panel };
            win.Show();
            win.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            var row = (System.Windows.Controls.DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.True(row.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First)));
            Assert.True(grid.IsKeyboardFocusWithin);

            ((UIElement)System.Windows.Input.Keyboard.FocusedElement).MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));

            Assert.True(after.IsKeyboardFocused);
            win.Close();
        });
    }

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
