using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using GimboWall.Common.I18n;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

/// <summary>The connections log could be sorted, but its header never said by which column.</summary>
public sealed class LogSortArrowTests
{
    [Fact]
    public void TheSortedColumnShowsItsArrowAndTheCountryHasRoomForIt() => PromptStackWindowTests.RunInSta(() =>
    {
        var before = Strings.Current;
        try
        {
            Strings.Current = Lang.En; // "Country" is the widest name in the narrowest column
            var view = new ConnectionsLogView();
            var host = new Grid { Width = 900, Height = 600 };
            host.Resources.Add(typeof(DataGridColumnHeader), HeaderStyle());
            host.Children.Add(view);
            host.Measure(new Size(900, 600));
            host.Arrange(new Rect(0, 0, 900, 600));

            Assert.Equal("", Arrow(view).Text);
            view.ColCountry.SortDirection = ListSortDirection.Ascending;
            host.UpdateLayout();
            Assert.Equal(" ▾", Arrow(view).Text);
            var row = (StackPanel)VisualTreeHelper.GetParent(Arrow(view));
            Assert.Null(LayoutInformation.GetLayoutClip(row));

            view.ColCountry.SortDirection = ListSortDirection.Descending;
            host.UpdateLayout();
            Assert.Equal(" ▴", Arrow(view).Text);
        }
        finally { Strings.Current = before; }
    });

    private static TextBlock Arrow(ConnectionsLogView view)
    {
        var header = Find<DataGridColumnHeader>(view.LogGrid, h => h.Column == view.ColCountry)!;
        return (TextBlock)header.Template.FindName("SortArrow", header);
    }

    private static T? Find<T>(DependencyObject parent, Func<T, bool> match) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t && match(t)) return t;
            if (Find(child, match) is { } found) return found;
        }
        return null;
    }

    /// <summary>The style as the main window hands it down; the window itself is not built in tests.</summary>
    private static object HeaderStyle()
    {
        var xaml = File.ReadAllText(Path.Combine(StringsTests.RepositoryRoot(), "src", "GimboWall.UI", "MainWindow.xaml"));
        var start = xaml.IndexOf("<Style TargetType=\"DataGridColumnHeader\">", StringComparison.Ordinal);
        var style = xaml[start..(xaml.IndexOf("</Style>", start, StringComparison.Ordinal) + "</Style>".Length)];
        return XamlReader.Parse(style.Insert("<Style".Length,
            " xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\""));
    }
}
