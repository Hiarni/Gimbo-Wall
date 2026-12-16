using System.Windows;
using GimboWall.Common.Models;
using GimboWall.UI.Popup;
using Xunit;

namespace GimboWall.Tests;

public class PromptStackChromeTests
{
    private static ConnectionEvent Ev(string app) => new() { AppPath = app, RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP" };

    [Fact]
    public void LoneCardCarriesSettingsAndCountdownAndTheTopBarComesBackFromTwoCards()
    {
        PromptStackWindowTests.RunInSta(() =>
        {
            var win = new PromptStackWindow();
            win.AddCard(Ev(@"C:\Tests\One.exe"));
            var first = (PromptCardControl)win.CardsContainer.Children[0];
            Assert.Equal(Visibility.Collapsed, win.TopBar.Visibility);
            Assert.Same(first.HeadExtras, win.SharedTools.Parent);

            win.AddCard(Ev(@"C:\Tests\Two.exe"));
            Assert.Equal(Visibility.Visible, win.TopBar.Visibility);
            Assert.Same(win.TopTools, win.SharedTools.Parent);
            Assert.Equal(1, win.TopTools.Children.IndexOf(win.SharedTools));
            Assert.Equal(new Thickness(0, 1, 0, 0), first.CardRoot.BorderThickness);

            // The first card leaves: the remaining one is alone again and takes the tools.
            win.RemoveCard(first, PopupDecision.None);
            var second = (PromptCardControl)win.CardsContainer.Children[0];
            Assert.Equal(Visibility.Collapsed, win.TopBar.Visibility);
            Assert.Same(second.HeadExtras, win.SharedTools.Parent);
            Assert.Equal(new Thickness(0), second.CardRoot.BorderThickness);
            win.Close();
        });
    }
}
