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
}
