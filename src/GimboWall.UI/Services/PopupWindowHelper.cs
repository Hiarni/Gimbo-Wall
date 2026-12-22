using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using GimboWall.Common.Settings;
using GimboWall.UI.Popup;

namespace GimboWall.UI.Services;

public static class PopupWindowHelper
{
    /// <summary>Click-jacking guard: a popup appearing or moving under the pointer must not take a click meant for what was there, so its allow buttons wait this long.</summary>
    internal static readonly TimeSpan AllowClickDelay = TimeSpan.FromMilliseconds(800);

    /// <summary>A new card glides in (150 ms) instead of popping up; skipped when Windows has animations turned off.</summary>
    internal static void FadeIn(FrameworkElement element)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var duration = TimeSpan.FromMilliseconds(150);
        var ease = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var move = new System.Windows.Media.TranslateTransform();
        element.RenderTransform = move;
        // FillBehavior.Stop: once done the element is back on its own values, nothing stays animated.
        element.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, duration)
            { EasingFunction = ease, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
        move.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(8, 0, duration)
            { EasingFunction = ease, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
    }

    /// <summary>Disables the buttons via <paramref name="setEnabled"/> and enables them again after <see cref="AllowClickDelay"/>; calling it again restarts the wait.</summary>
    internal static Action CreateClickGuard(Action<bool> setEnabled)
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = AllowClickDelay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            setEnabled(true);
        };
        return () =>
        {
            setEnabled(false);
            timer.Stop();
            timer.Start();
        };
    }

    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int GWL_EXSTYLE = -20;

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MDT_EFFECTIVE_DPI = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongA")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongA")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    /// <summary>
    /// True (and the user told why) when a window of another program lies over <paramref name="window"/>: it could paint a
    /// false name, path or signature over it while clicks pass through to the real button. Used before every allow.
    /// </summary>
    internal static bool RefuseWhenCovered(Window window)
    {
        if (CoveringProgram(window) is not { } other) return false;
        new Dialogs.ConfirmDialog(GimboWall.Common.I18n.Strings.T("PromptCoveredTitle"), GimboWall.Common.I18n.Strings.T("PromptCovered", other),
            GimboWall.Common.I18n.Strings.T("Ok"), iconType: Dialogs.ConfirmIconType.Warning) { Owner = window, Topmost = window.Topmost }.ShowDialog();
        return true;
    }

    /// <summary>A window of another program lies over it. Topmost ones (taskbar, tray overflow, always-on-top tools) do not count.
    /// On another virtual desktop it counts as covered: it is not in front of the user.</summary>
    internal static bool IsCoveredByNormalWindow(Window window)
    {
        var own = new WindowInteropHelper(window).Handle;
        return own != IntPtr.Zero && DwmGetWindowAttribute(own, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0
            || CoveringProgram(window, skipTopmost: true) != null;
    }

    /// <summary>The visible frame: a normal window's rect includes invisible resize borders of about 8 px, which reach onto the
    /// next screen when maximized or onto the neighbour when snapped.</summary>
    private static bool VisibleBounds(IntPtr h, out RECT r)
        => DwmGetWindowAttribute(h, DwmwaExtendedFrameBounds, out r, Marshal.SizeOf<RECT>()) == 0 || GetWindowRect(h, out r);

    private static string? CoveringProgram(Window window, bool skipTopmost = false)
    {
        var own = new WindowInteropHelper(window).Handle;
        if (own == IntPtr.Zero || !GetWindowRect(own, out var mine)) return null;
        var h = own;
        for (var i = 0; i < 1000 && (h = GetWindow(h, GwHwndPrev)) != IntPtr.Zero; i++)
        {
            if (!IsWindowVisible(h) || !VisibleBounds(h, out var r)) continue;
            if (skipTopmost && (GetWindowLongPtr(h, GwlExStyle).ToInt64() & WsExTopmost) != 0) continue;
            if (r.Right <= mine.Left || r.Left >= mine.Right || r.Bottom <= mine.Top || r.Top >= mine.Bottom) continue;
            if (DwmGetWindowAttribute(h, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0) continue; // another desktop
            GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId) continue;
            try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); return p.ProcessName; } catch { return pid.ToString(); }
        }
        return null;
    }

    private const uint GwHwndPrev = 3;
    private const int GwlExStyle = -20;
    private const long WsExTopmost = 0x8;
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    private const int DwmwaCloaked = 14;
    private const int DwmwaExtendedFrameBounds = 9;
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(System.Drawing.Point pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    public static Screen[] GetSortedScreens()
    {
        return Screen.AllScreens
            .OrderByDescending(s => s.Primary)
            .ThenBy(s => s.Bounds.X)
            .ThenBy(s => s.Bounds.Y)
            .ToArray();
    }

    public static void ApplyNoActivateChrome(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            exStyle |= WS_EX_NOACTIVATE;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }
        catch { }
    }

    /// <summary>Windows placed once: on "automatic" they open on the screen with the pointer and stay on theirs when they grow.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, object> Placed = [];

    public static void PositionWindow(Window window, PopupPosition position, int monitorIndex = -1, int? explicitStackIndex = null)
    {
        var screens = GetSortedScreens();
        var stays = window.IsVisible && Placed.TryGetValue(window, out _);
        var screen = (monitorIndex >= 0 && monitorIndex < screens.Length)
            ? screens[monitorIndex]
            : ((stays ? Screen.FromHandle(new WindowInteropHelper(window).Handle) : Screen.FromPoint(Cursor.Position)) ?? screens.FirstOrDefault());
        if (screen == null) return;

        var phys = screen.WorkingArea;
        var (scaleX, scaleY) = GetMonitorScale(screen);
        // Each notification embeds a 20 DIP transparent shadow buffer, so -14 DIPs between outer HWNDs keeps a 26 DIP visible card gap.
        int gapPx = (int)Math.Round(-14 * scaleY);
        var hwnd = new WindowInteropHelper(window).Handle;

        if (hwnd != IntPtr.Zero)
        {
            EnsureWindowOnMonitorContext(window, hwnd, screen);

            var (physW, physH) = GetPhysicalWindowSize(window, hwnd, scaleX, scaleY);
            int stackOffsetPx = ComputeStackOffsetPx(window, screen, phys, physW, physH, gapPx, scaleX, scaleY, position, explicitStackIndex);
            var (leftPx, topPx) = ComputeTargetPhysicalOrigin(phys, physW, physH, scaleX, scaleY, position, stackOffsetPx);

            MoveWindowPhysical(hwnd, leftPx, topPx);
            // Only now: where WPF opened the window before the first move is not always the screen meant (mixed scaling).
            Placed.TryAdd(window, window);
            return;
        }

        // Before Show() creates the HWND, map the target physical coordinates using primary/system DPI
        // so the window is created directly on the target monitor without flashing at primary defaults.
        var (dipW, dipH) = GetDipWindowSize(window);
        int prePhysW = (int)Math.Round(dipW * scaleX);
        int prePhysH = (int)Math.Round(dipH * scaleY);
        int preStackOffsetPx = ComputeStackOffsetPx(window, screen, phys, prePhysW, prePhysH, gapPx, scaleX, scaleY, position, explicitStackIndex);
        var (preLeftPx, preTopPx) = ComputeTargetPhysicalOrigin(phys, prePhysW, prePhysH, scaleX, scaleY, position, preStackOffsetPx);

        ApplyPreShowLogicalPosition(window, preLeftPx, preTopPx);
    }

    internal static (int LeftPx, int TopPx) ComputeTargetPhysicalOrigin(
        System.Drawing.Rectangle physWorkArea,
        int windowWidthPx,
        int windowHeightPx,
        double scaleX,
        double scaleY,
        PopupPosition position,
        int stackOffsetPx)
    {
        if (scaleX <= 0) scaleX = 1.0;
        if (scaleY <= 0) scaleY = 1.0;

        // Visible card sits inset by a 20 DIP shadow buffer; 8 DIP outer margin places the visible card 28 DIPs from work-area edges.
        int marginX = (int)Math.Round(8 * scaleX);
        int marginY = (int)Math.Round(8 * scaleY);

        int leftPx;
        int topPx;

        switch (position)
        {
            case PopupPosition.TopLeft:
                leftPx = physWorkArea.Left + marginX;
                topPx = physWorkArea.Top + marginY + stackOffsetPx;
                break;

            case PopupPosition.TopCenter:
                leftPx = physWorkArea.Left + (physWorkArea.Width - windowWidthPx) / 2;
                topPx = physWorkArea.Top + marginY + stackOffsetPx;
                break;

            case PopupPosition.TopRight:
                leftPx = physWorkArea.Right - windowWidthPx - marginX;
                topPx = physWorkArea.Top + marginY + stackOffsetPx;
                break;

            case PopupPosition.Left:
                leftPx = physWorkArea.Left + marginX;
                topPx = physWorkArea.Top + (physWorkArea.Height - windowHeightPx) / 2 + stackOffsetPx;
                break;

            case PopupPosition.Right:
                leftPx = physWorkArea.Right - windowWidthPx - marginX;
                topPx = physWorkArea.Top + (physWorkArea.Height - windowHeightPx) / 2 + stackOffsetPx;
                break;

            case PopupPosition.BottomLeft:
                leftPx = physWorkArea.Left + marginX;
                topPx = physWorkArea.Bottom - windowHeightPx - marginY - stackOffsetPx;
                break;

            case PopupPosition.BottomCenter:
                leftPx = physWorkArea.Left + (physWorkArea.Width - windowWidthPx) / 2;
                topPx = physWorkArea.Bottom - windowHeightPx - marginY - stackOffsetPx;
                break;

            case PopupPosition.BottomRight:
            default:
                leftPx = physWorkArea.Right - windowWidthPx - marginX;
                topPx = physWorkArea.Bottom - windowHeightPx - marginY - stackOffsetPx;
                break;
        }

        leftPx = Math.Clamp(leftPx, physWorkArea.Left, Math.Max(physWorkArea.Left, physWorkArea.Right - windowWidthPx));
        topPx = Math.Clamp(topPx, physWorkArea.Top, Math.Max(physWorkArea.Top, physWorkArea.Bottom - windowHeightPx));
        return (leftPx, topPx);
    }

    internal static void EnsureWindowOnMonitorContext(Window window, IntPtr hwnd, Screen screen)
    {
        var currentScreen = Screen.FromHandle(hwnd);
        if (!string.Equals(currentScreen.DeviceName, screen.DeviceName, StringComparison.OrdinalIgnoreCase))
        {
            // Move onto the target monitor first so Windows switches DPI context before measuring size.
            var phys = screen.WorkingArea;
            SetWindowPos(hwnd, IntPtr.Zero, phys.X, phys.Y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOZORDER);
            window.UpdateLayout();
        }
    }

    internal static bool TryGetWindowOrigin(IntPtr hwnd, out int leftPx, out int topPx)
    {
        leftPx = topPx = 0;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect)) return false;
        (leftPx, topPx) = (rect.Left, rect.Top);
        return true;
    }

    internal static void MoveWindowPhysical(IntPtr hwnd, int leftPx, int topPx)
    {
        SetWindowPos(hwnd, IntPtr.Zero, leftPx, topPx, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOZORDER);
    }

    internal static void SetWindowPosPhysical(IntPtr hwnd, int leftPx, int topPx, int widthPx, int heightPx)
    {
        SetWindowPos(hwnd, IntPtr.Zero, leftPx, topPx, widthPx, heightPx, SWP_NOACTIVATE | SWP_NOZORDER);
    }

    internal static void ApplyPreShowLogicalPosition(Window window, int physLeftPx, int physTopPx)
    {
        var (preScaleX, preScaleY) = GetPreShowDpiScale(window);
        window.Left = physLeftPx / preScaleX;
        window.Top = physTopPx / preScaleY;
    }

    internal static (double Width, double Height) GetDipWindowSize(Window window, double defaultHeight = 280)
    {
        double width = window.ActualWidth > 1 ? window.ActualWidth
            : (window.Width > 0 ? window.Width : 516);
        double height = window.ActualHeight > 1 ? window.ActualHeight
            : (window.Height > 0 ? window.Height
            : (window.DesiredSize.Height > 1 ? window.DesiredSize.Height : defaultHeight));
        return (width, height);
    }

    /// <summary>Physical screen point inside the window's frame; false before it has a handle.</summary>
    internal static bool ContainsScreenPoint(Window window, int x, int y)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        return hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rc) && x >= rc.Left && x < rc.Right && y >= rc.Top && y < rc.Bottom;
    }

    internal static (int WidthPx, int HeightPx) GetPhysicalWindowSize(Window window, IntPtr hwnd, double scaleX, double scaleY, double defaultHeight = 280)
    {
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rc) && rc.Right > rc.Left && rc.Bottom > rc.Top)
        {
            return (rc.Right - rc.Left, rc.Bottom - rc.Top);
        }

        var (dipW, dipH) = GetDipWindowSize(window, defaultHeight);
        return ((int)Math.Round(dipW * scaleX), (int)Math.Round(dipH * scaleY));
    }

    private static int ComputeStackOffsetPx(
        Window currentWindow,
        Screen targetScreen,
        System.Drawing.Rectangle physWorkArea,
        int currentPhysWidth,
        int currentPhysHeight,
        int gapPx,
        double targetScaleX,
        double targetScaleY,
        PopupPosition position,
        int? explicitStackIndex)
    {
        if (explicitStackIndex.HasValue)
        {
            return explicitStackIndex.Value * (currentPhysHeight + gapPx);
        }

        var existing = System.Windows.Application.Current?.Windows
            .OfType<Window>()
            .Where(w => w != currentWindow && w.IsVisible && (
                (w is PromptStackWindow psw && !psw.IsPreview) ||
                w is AppInfoToast ||
                w is AutoBlockToast ||
                w is Dialogs.UpdateNoticeWindow))
            .ToList();

        if (existing == null || existing.Count == 0) return 0;

        var rects = new List<System.Drawing.Rectangle>();
        foreach (var w in existing)
        {
            var wHwnd = new WindowInteropHelper(w).Handle;
            if (wHwnd == IntPtr.Zero || !GetWindowRect(wHwnd, out var rc) || rc.Bottom <= rc.Top) continue;
            if (!string.Equals(Screen.FromHandle(wHwnd).DeviceName, targetScreen.DeviceName, StringComparison.OrdinalIgnoreCase)) continue;
            rects.Add(System.Drawing.Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom));
        }

        var (left, topAtNoOffset) = ComputeTargetPhysicalOrigin(physWorkArea, currentPhysWidth, currentPhysHeight, targetScaleX, targetScaleY, position, 0);
        bool stacksUp = position is PopupPosition.BottomLeft or PopupPosition.BottomCenter or PopupPosition.BottomRight;
        return FirstFreeOffset(rects, left, currentPhysWidth, topAtNoOffset, currentPhysHeight, gapPx, stacksUp);
    }

    /// <summary>The first free place from the corner. Only windows in the way count: a dragged prompt stack or a toast left
    /// in the other corner does not push a new one to the far edge, and a place freed near the corner is used again.</summary>
    internal static int FirstFreeOffset(IReadOnlyList<System.Drawing.Rectangle> existing, int left, int width, int topAtNoOffset, int height, int gapPx, bool stacksUp)
    {
        int offset = 0;
        for (var moved = true; moved;)
        {
            moved = false;
            int top = stacksUp ? topAtNoOffset - offset : topAtNoOffset + offset;
            foreach (var rc in existing)
            {
                bool inTheWay = rc.Left < left + width && left < rc.Right && rc.Top < top + height + gapPx && top < rc.Bottom + gapPx;
                if (!inTheWay) continue;
                // Strictly further out each time, so the loop ends.
                offset = stacksUp ? topAtNoOffset + height + gapPx - rc.Top : rc.Bottom + gapPx - topAtNoOffset;
                moved = true;
                break;
            }
        }
        return offset;
    }

    internal static (double ScaleX, double ScaleY) GetMonitorScale(Screen screen)
    {
        try
        {
            var area = screen.WorkingArea;
            var sample = new System.Drawing.Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
            var hmon = MonitorFromPoint(sample, MONITOR_DEFAULTTONEAREST);
            if (hmon != IntPtr.Zero &&
                GetDpiForMonitor(hmon, MDT_EFFECTIVE_DPI, out uint dpiX, out uint dpiY) == 0 &&
                dpiX > 0 && dpiY > 0)
            {
                return (dpiX / 96.0, dpiY / 96.0);
            }
        }
        catch { }

        return (1.0, 1.0);
    }

    internal static (double ScaleX, double ScaleY) GetPreShowDpiScale(Window window)
    {
        try
        {
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
            if (dpi.DpiScaleX > 0 && dpi.DpiScaleY > 0)
            {
                return (dpi.DpiScaleX, dpi.DpiScaleY);
            }
        }
        catch { }

        var primary = Screen.PrimaryScreen;
        return primary != null ? GetMonitorScale(primary) : (1.0, 1.0);
    }

    public static bool HasOpenPermissionPopup()
    {
        try
        {
            if (PromptManager.Instance.HasOpenPrompts()) return true;
            return System.Windows.Application.Current?.Windows
                .OfType<PromptStackWindow>()
                .Any(p => p.IsVisible && !p.IsPreview) == true;
        }
        catch
        {
            return false;
        }
    }
}
