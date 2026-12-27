using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace GimboWall.UI.Services;

/// <summary>
/// The "Text size" setting. Every window's content gets one shared LayoutTransform
/// (resource <see cref="ResourceKey"/>, also used by the ContextMenu and ToolTip styles),
/// and the window grows with it: fixed widths and minimum sizes are multiplied, capped
/// to the work area, so the content keeps the room it has at 100 %.
/// </summary>
internal static class UiScale
{
    internal const string ResourceKey = "UiScaleTransform";

    /// <summary>The values a window had before scaling (Base) and what this class set (Applied).</summary>
    private static readonly ConditionalWeakTable<Window, Dictionary<DependencyProperty, (double Base, double Applied)>> Sizes = new();

    public static double Factor { get; internal set; } = 1.0;

    public static void Initialize(double factor)
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => { if (sender is Window w) ApplyTo(w, recenter: true); }));
        Set(factor);
    }

    /// <summary>Applies a new factor to the shared transform and every open window.</summary>
    public static void Set(double factor)
    {
        Factor = factor;
        var transform = new ScaleTransform(factor, factor);
        transform.Freeze();
        System.Windows.Application.Current.Resources[ResourceKey] = transform;
        foreach (Window w in System.Windows.Application.Current.Windows)
            if (w.IsLoaded) ApplyTo(w, recenter: false);
    }

    /// <summary>Scales the window's content and sizes. Safe to call again: a size the window's own code set in between becomes its new unscaled value.</summary>
    public static void ApplyTo(Window window, bool recenter = false)
    {
        if (window.Content is not FrameworkElement root) return;
        root.SetResourceReference(FrameworkElement.LayoutTransformProperty, ResourceKey);

        var oldW = window.ActualWidth;
        var oldH = window.ActualHeight;
        var area = WorkAreaMaximize.GetWorkAreaDip(window);
        var sizes = Sizes.GetOrCreateValue(window);
        Scale(window, sizes, FrameworkElement.MinWidthProperty, area.Width);
        Scale(window, sizes, FrameworkElement.MinHeightProperty, area.Height);
        // Fixed-width windows that size their height to the content (dialogs, toasts, prompts, tray menu, widget).
        if (window.SizeToContent == SizeToContent.Height)
            Scale(window, sizes, FrameworkElement.WidthProperty, area.Width);

        if (!window.IsVisible || window.WindowState != WindowState.Normal) return;
        if (WorkAreaMaximize.IsFilled(window))
        {
            WorkAreaMaximize.Fill(window);
            return;
        }

        window.UpdateLayout();
        if (recenter && window.WindowStartupLocation != WindowStartupLocation.Manual)
        {
            window.Left -= (window.ActualWidth - oldW) / 2;
            window.Top -= (window.ActualHeight - oldH) / 2;
        }

        if (window.SizeToContent == SizeToContent.Manual)
        {
            WindowLayoutPersistence.KeepOnCurrentWorkArea(window);
        }
        else if (!double.IsNaN(window.Left) && !double.IsNaN(window.Top))
        {
            // Position only: setting Height here would switch SizeToContent off.
            window.Left = Math.Max(area.Left, Math.Min(window.Left, area.Right - window.ActualWidth));
            window.Top = Math.Max(area.Top, Math.Min(window.Top, area.Bottom - window.ActualHeight));
        }
    }

    /// <summary>Large text can make a stack of cards taller than the screen: shrink its scroll area until the window fits. Call after the window's own layout pass.</summary>
    public static void FitToWorkArea(Window window, System.Windows.Controls.ScrollViewer scroller)
    {
        // Windows caps the window near the screen's height; what sticks out below shows only in the scroll area.
        // The second pass then takes off what lies under it.
        for (var pass = 0; pass < 2; pass++)
        {
            var scrollerEnd = scroller.TranslatePoint(new System.Windows.Point(0, scroller.ActualHeight), window).Y;
            var excess = Math.Max(window.ActualHeight, scrollerEnd) - WorkAreaMaximize.GetWorkAreaDip(window).Height;
            if (excess <= 0 || scroller.ActualHeight <= 0) return;
            scroller.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
            scroller.MaxHeight = Math.Max(80, scroller.ActualHeight - excess / Factor);
            window.UpdateLayout();
        }
    }

    private static void Scale(Window window, Dictionary<DependencyProperty, (double Base, double Applied)> sizes, DependencyProperty property, double cap)
    {
        var current = (double)window.GetValue(property);
        if (double.IsNaN(current) || current <= 0) return;
        var unscaled = sizes.TryGetValue(property, out var known) && known.Applied == current ? known.Base : current;
        var value = Math.Min(unscaled * Factor, Math.Max(cap, unscaled)); // never below the size the window has at 100 %
        sizes[property] = (unscaled, value);
        if (value != current) window.SetValue(property, value);
    }
}
