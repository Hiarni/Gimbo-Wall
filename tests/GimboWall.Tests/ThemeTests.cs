using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimboWall.Common.Settings;
using GimboWall.UI.Controls;
using GimboWall.UI.Services;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class ThemeTests
{
    [Fact]
    public void WarmIsReadable()
    {
        var p = ThemeManager.Get(AppTheme.Warm);
        var grounds = new[] { p.Bg, p.Card, p.CardSecondary, p.HeaderBg, p.GridAlt, p.SelectionBg, p.InputBg };
        foreach (var ground in grounds)
            foreach (var text in new[] { p.Text, p.SubText, p.Accent })
                Assert.True(Contrast(text, ground) >= 4.5, $"{text} on {ground}: {Contrast(text, ground):0.00}");
        Assert.True(Contrast(p.AccentFg, p.Accent) >= 4.5);
        Assert.True(Contrast(p.BadgeAllowFg, p.BadgeAllowBg) >= 4.5);
        Assert.True(Contrast(p.BadgeBlockFg, p.BadgeBlockBg) >= 4.5);
        Assert.True(Contrast(p.BadgeWarnFg, p.BadgeWarnBg) >= 4.5);
    }

    /// <summary>The settings page marks the card of the active theme; a theme without one could be neither seen nor chosen again.</summary>
    [Fact]
    public void EveryThemeHasItsCard() => PromptStackWindowTests.RunInSta(() =>
    {
        var prop = typeof(GimboWall.UI.App).GetProperty("Settings")!;
        var before = prop.GetValue(null);
        try
        {
            foreach (var theme in Enum.GetValues<AppTheme>())
            {
                prop.SetValue(null, new AppSettings { Theme = theme });
                var view = new SettingsView();
                view.LoadCurrentSettings();
                var cards = ((Panel)view.WarmCard.Parent).Children.OfType<ThemeCard>().ToList();
                Assert.Equal(theme, Assert.Single(cards, c => c.IsChecked == true).ThemeMode);
                Assert.Equal(Enum.GetValues<AppTheme>(), cards.Select(c => c.ThemeMode));
            }
        }
        finally { prop.SetValue(null, before); }
    });

    /// <summary>The smallest window with the largest text leaves about 445 units for the cards.</summary>
    [Fact]
    public void NoCardIsCutOffWhenThereIsLittleRoom() => PromptStackWindowTests.RunInSta(() =>
    {
        var prop = typeof(GimboWall.UI.App).GetProperty("Settings")!;
        var before = prop.GetValue(null);
        try
        {
            prop.SetValue(null, new AppSettings());
            var cards = (Panel)new SettingsView().WarmCard.Parent;
            ((Panel)cards.Parent).Children.Remove(cards);
            var room = new Border { Child = cards }; // measured only inside a tree
            room.Measure(new Size(445, double.PositiveInfinity));
            room.Arrange(new Rect(0, 0, 445, room.DesiredSize.Height));
            foreach (ThemeCard card in cards.Children)
            {
                var at = card.TransformToAncestor(room).TransformBounds(new Rect(card.RenderSize));
                Assert.True(at.Width > 0);
                Assert.InRange(at.Left, 0, 445);
                Assert.InRange(at.Right, 0, 445);
            }
        }
        finally { prop.SetValue(null, before); }
    });

    private static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(string hex)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        static double Part(byte v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
    }
}
