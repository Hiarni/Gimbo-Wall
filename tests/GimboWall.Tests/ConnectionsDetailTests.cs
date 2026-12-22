using System.Windows;
using System.Windows.Controls.Primitives;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>The detail panel below the connections log always follows the selection.</summary>
public class ConnectionsDetailTests
{
    [Fact]
    public void CloseHidesThePanelEvenWhenTheSelectionIsAlreadyGone()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var view = new ConnectionsLogView();
            // What reopening from the tray left behind: the list was replaced, the panel still shows the old entry.
            view.DetailPanel.Visibility = Visibility.Visible;
            Assert.Null(view.LogGrid.SelectedItem);

            view.DetailCloseBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal(Visibility.Collapsed, view.DetailPanel.Visibility);

            view.DetailPanel.Visibility = Visibility.Visible;
            view.SyncDetails();
            Assert.Equal(Visibility.Collapsed, view.DetailPanel.Visibility);
        });
    }

    /// <summary>A sort landing while the row menu was open recycled the row for another program: "Block app" blocked that one.</summary>
    [Fact]
    public void TheRowMenuActsOnTheProgramItWasOpenedOn()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var view = new ConnectionsLogView();
            LogItem Item(string path) => new() { Entry = new GimboWall.Service.Engine.ConnectionLogEntry { AppPath = path, DisplayName = path } };
            var a = Item(@"C:\A.exe");
            var menu = new System.Windows.Controls.ContextMenu { DataContext = a };
            for (int i = 0; i < 8; i++) menu.Items.Add(new System.Windows.Controls.MenuItem());
            view.LogRowMenu_Opened(menu, new RoutedEventArgs());

            // The recycled row now shows another program.
            menu.DataContext = Item(@"C:\B.exe");
            Assert.Same(a, view.ItemOf(menu.Items[1]));
        });
    }
}
