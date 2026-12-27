using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ComboBox = System.Windows.Controls.ComboBox;

namespace GimboWall.UI.Controls;

/// <summary>A closed drop-down that has the focus takes the mouse wheel and changes its value: scrolling on after picking the
/// number of backups went on changing it. The wheel scrolls the page there, for every ComboBox of the app.</summary>
internal static class ComboBoxWheel
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPreviewMouseWheel));
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ComboBox { IsDropDownOpen: false } box) return;
        e.Handled = true;
        (VisualTreeHelper.GetParent(box) as UIElement)?.RaiseEvent(
            new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = box });
    }
}
