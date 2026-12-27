using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GimboWall.Common.Settings;
using FormsScreen = System.Windows.Forms.Screen;

namespace GimboWall.UI.Services;

internal static class WindowLayoutPersistence
{
    public static void Restore(Window window, AppSettings settings)
    {
        if (!settings.MainWindowBoundsSaved)
        {
            CenterOnCurrentMonitor(window, Rect.Empty);
            return;
        }

        try
        {
            window.WindowState = WindowState.Normal;
            var savedBounds = new Rect(
                settings.MainWindowLeft,
                settings.MainWindowTop,
                settings.MainWindowWidth,
                settings.MainWindowHeight);

            if (IsValid(savedBounds) && HasMonitor(settings.MainWindowMonitor))
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (settings.MainWindowInPixels && hwnd != IntPtr.Zero)
                {
                    // Moved in pixels first, as the widget: the size in DIPs then follows the saved monitor's scaling.
                    PopupWindowHelper.MoveWindowPhysical(hwnd, (int)Math.Round(savedBounds.Left), (int)Math.Round(savedBounds.Top));
                }
                else
                {
                    // Saved by an older version, in DIPs of its monitor.
                    window.Left = savedBounds.Left;
                    window.Top = savedBounds.Top;
                }
                window.Width = savedBounds.Width;
                window.Height = savedBounds.Height;
            }
            else
            {
                CenterOnCurrentMonitor(window, savedBounds);
            }

            window.UpdateLayout();
            KeepOnCurrentWorkArea(window);

            if (settings.MainWindowMaximized)
            {
                // Also on a window still hidden in the tray: it has its handle, and a skipped fill would be saved as not maximized.
                window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => WorkAreaMaximize.Fill(window)));
            }
        }
        catch
        {
            // Invalid or stale settings must never prevent the main window from opening.
        }
    }

    public static void Save(Window window, AppSettings settings)
    {
        try
        {
            var bounds = WorkAreaMaximize.GetRestoreBounds(window);
            if (!IsValid(bounds))
                return;
            // Filled and moved to another screen (Win+Shift+arrow), the normal place is still on the old one and the next start would fill that.
            if (WorkAreaMaximize.IsFilled(window)) bounds = MoveInto(bounds, WorkAreaMaximize.GetWorkAreaDip(window));

            var handle = new WindowInteropHelper(window).Handle;
            var screen = handle != IntPtr.Zero
                ? FormsScreen.FromHandle(handle)
                : FormsScreen.PrimaryScreen;
            if (screen == null)
                return;

            // DIPs of this monitor turned into its pixels, so the next start, on the primary, reads them right.
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
            settings.MainWindowBoundsSaved = true;
            settings.MainWindowMonitor = screen.DeviceName;
            settings.MainWindowLeft = bounds.Left * dpi.DpiScaleX;
            settings.MainWindowTop = bounds.Top * dpi.DpiScaleY;
            settings.MainWindowInPixels = true;
            settings.MainWindowWidth = bounds.Width;
            settings.MainWindowHeight = bounds.Height;
            settings.MainWindowMaximized =
                WorkAreaMaximize.IsFilled(window) || window.WindowState == WindowState.Maximized;
        }
        catch
        {
            // Window shutdown should not fail because layout persistence is unavailable.
        }
    }

    internal static Rect MoveInto(Rect bounds, Rect area)
    {
        var (width, height) = (Math.Min(bounds.Width, area.Width), Math.Min(bounds.Height, area.Height));
        return new Rect(Math.Clamp(bounds.Left, area.Left, area.Right - width), Math.Clamp(bounds.Top, area.Top, area.Bottom - height), width, height);
    }

    private static bool HasMonitor(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            return true;

        try
        {
            return FormsScreen.AllScreens.Any(s =>
                s.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    public static void CenterOnCurrentMonitor(Window window, Rect savedBounds)
    {
        var area = WorkAreaMaximize.GetWorkAreaDip(window);
        var width = IsFinitePositive(savedBounds.Width)
            ? Math.Min(savedBounds.Width, area.Width)
            : Math.Min(window.Width, area.Width);
        var height = IsFinitePositive(savedBounds.Height)
            ? Math.Min(savedBounds.Height, area.Height)
            : Math.Min(window.Height, area.Height);

        window.Width = Math.Max(window.MinWidth, width);
        window.Height = Math.Max(window.MinHeight, height);
        window.Left = area.Left + (area.Width - window.Width) / 2;
        window.Top = area.Top + (area.Height - window.Height) / 2;
    }

    public static void KeepOnCurrentWorkArea(Window window)
    {
        var area = WorkAreaMaximize.GetWorkAreaDip(window);
        window.Width = Math.Max(window.MinWidth, Math.Min(window.Width, area.Width));
        window.Height = Math.Max(window.MinHeight, Math.Min(window.Height, area.Height));
        window.Left = Math.Max(area.Left, Math.Min(window.Left, area.Right - window.Width));
        window.Top = Math.Max(area.Top, Math.Min(window.Top, area.Bottom - window.Height));
    }

    private static bool IsValid(Rect bounds) =>
        IsFinitePositive(bounds.Width) &&
        IsFinitePositive(bounds.Height) &&
        double.IsFinite(bounds.Left) &&
        double.IsFinite(bounds.Top);

    private static bool IsFinitePositive(double value) =>
        double.IsFinite(value) && value > 0;
}
