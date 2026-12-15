using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.UI.Popup;

public partial class PromptStackWindow : Window
{
    private const int DefaultTimeoutSeconds = 300;
    private const int MaxVisibleCards = 2;

    private static PromptStackWindow? _activePreview;
    private static DispatcherTimer? _previewTimer;

    private readonly List<PromptCardControl> _cards = new();
    private readonly DispatcherTimer _countdownTimer;
    private readonly Action _guardAllowButtons;
    private readonly bool _autoBlockEnabled;
    private readonly int _timeoutSeconds; // 0 = waits until the user decides
    private int _remaining = DefaultTimeoutSeconds;
    private bool _countdownPaused;
    private bool _isClosing;

    public bool IsPreview { get; }
    public int ActiveCount => _cards.Count;
    public event Action<PromptCardControl, PopupDecision, bool>? CardResolved;

    public PromptStackWindow(bool isPreview = false)
    {
        InitializeComponent();
        IsPreview = isPreview;
        DataContext = this;
        Title = Strings.T("WindowNetworkPrompts");

        var settings = App.Settings;
        _timeoutSeconds = AppSettings.NormalizePromptTimeout(settings?.PopupAutoBlockSeconds ?? DefaultTimeoutSeconds);
        _autoBlockEnabled = !isPreview && _timeoutSeconds > 0 && (settings?.PopupAutoBlockEnabled ?? false);
        _remaining = _timeoutSeconds;

        SourceInitialized += (_, _) => PopupWindowHelper.ApplyNoActivateChrome(this);
        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
        MouseLeave += (_, _) => _countdownPaused = false;
        TopBar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
        };

        ApplyCopy();

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += (_, _) => TickCountdown();
        _guardAllowButtons = PopupWindowHelper.CreateClickGuard(SetAllowButtonsEnabled);
        // A window that covered the card and vanished under the pointer must not turn the next click into "Allow".
        MouseEnter += (_, _) => { _countdownPaused = true; _guardAllowButtons(); };

        if (IsPreview)
        {
            SettingsBtn.Visibility = Visibility.Collapsed;
            CountdownBadge.Visibility = Visibility.Collapsed;
        }
        else if (_timeoutSeconds == 0)
        {
            CountdownBadge.Visibility = Visibility.Collapsed;
        }
        else
        {
            CountdownBadge.ToolTip = Strings.T(_autoBlockEnabled ? "CountdownAutoBlockTooltip" : "CountdownManualTooltip");
            AutomationProperties.SetName(CountdownBadge, Strings.T(_autoBlockEnabled ? "CountdownAutoBlockTooltip" : "CountdownManualTooltip"));
            UpdateCountdownLabel();
        }
    }

    private void ApplyCopy()
    {
        HeaderTitleLbl.Text = Strings.T("PromptStackTitle");
        AllowAllBtn.Content = Strings.T("AllowAllAlways");
        BlockAllBtn.Content = Strings.T("BlockAllPrompts");
        SettingsBtn.ToolTip = Strings.T("Settings");
        DismissAllBtn.ToolTip = Strings.T("DismissAllTooltip");
        AutomationProperties.SetName(SettingsBtn, Strings.T("Settings"));
        AutomationProperties.SetName(DismissAllBtn, Strings.T("DismissAllTooltip"));
        AutomationProperties.SetName(AllowAllBtn, Strings.T("AllowAllAlways"));
        AutomationProperties.SetName(BlockAllBtn, Strings.T("BlockAllPrompts"));
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RecalculateLayoutAndPosition();
        if (IsPreview) return;
        if (!_countdownTimer.IsEnabled && _timeoutSeconds > 0)
            _countdownTimer.Start();
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Escape) return;
        e.Handled = true;
        DismissAll();
    }

    public void AddCard(ConnectionEvent ev)
    {
        var card = new PromptCardControl(ev, IsPreview);
        card.DecisionMade += OnCardDecisionMade;
        card.SizeChanged += OnCardSizeChanged;
        _cards.Add(card);
        CardsContainer.Children.Add(card);

        // The countdown starts with the first card only: else a new card every few seconds would keep all of them from ever timing out.
        if (!IsPreview && _cards.Count == 1)
        {
            _remaining = _timeoutSeconds;
            UpdateCountdownLabel();
        }

        UpdateStackHeader();
        RecalculateLayoutAndPosition();
    }

    private void OnCardDecisionMade(PromptCardControl card, PopupDecision decision)
    {
        RemoveCard(card, decision, timedOut: false);
    }

    /// <summary>
    /// A card grows after it appeared (host name, listening ports, signature, copy feedback):
    /// reposition the stack and hold the allow buttons off again. Deferred, as it fires inside a layout pass.
    /// </summary>
    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.HeightChanged || sender is not PromptCardControl card) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!_isClosing && _cards.Contains(card)) RecalculateLayoutAndPosition();
        });
    }

    public void RemoveCard(PromptCardControl card, PopupDecision decision, bool timedOut = false)
    {
        card.DecisionMade -= OnCardDecisionMade;
        card.SizeChanged -= OnCardSizeChanged;
        _cards.Remove(card);
        CardsContainer.Children.Remove(card);

        CardResolved?.Invoke(card, decision, timedOut);

        if (_cards.Count == 0)
        {
            _countdownTimer.Stop();
            if (!_isClosing)
            {
                _isClosing = true;
                Close();
            }
            return;
        }

        UpdateStackHeader();
        RecalculateLayoutAndPosition();
    }

    private void UpdateStackHeader()
    {
        var count = _cards.Count;
        for (int i = 0; i < count; i++)
        {
            _cards[i].Margin = i < count - 1 ? new Thickness(0, 0, 0, 8) : new Thickness(0);
        }

        if (count > 1)
        {
            CountBadge.Visibility = Visibility.Visible;
            CountBadgeLbl.Text = count.ToString();
            BulkActionsPanel.Visibility = Visibility.Visible;
        }
        else
        {
            CountBadge.Visibility = Visibility.Collapsed;
            BulkActionsPanel.Visibility = Visibility.Collapsed;
        }
    }

    public void RecalculateLayoutAndPosition()
    {
        if (_cards.Count <= MaxVisibleCards)
        {
            CardsScrollViewer.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Disabled;
            CardsScrollViewer.MaxHeight = double.PositiveInfinity;
            CardsScrollViewer.Padding = new Thickness(0);
        }
        else
        {
            CardsScrollViewer.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
            CardsScrollViewer.Padding = new Thickness(0, 0, 4, 0);

            double availW = CardsScrollViewer.ActualWidth > 10 ? CardsScrollViewer.ActualWidth - 18 : 480;
            double visibleHeight = 0;
            for (int i = 0; i < MaxVisibleCards && i < _cards.Count; i++)
            {
                _cards[i].Measure(new System.Windows.Size(availW, double.PositiveInfinity));
                visibleHeight += _cards[i].DesiredSize.Height;
            }
            CardsScrollViewer.MaxHeight = visibleHeight > 100 ? visibleHeight : 450;
        }

        SizeToContent = SizeToContent.Height;
        UpdateLayout();
        UiScale.FitToWorkArea(this, CardsScrollViewer);

        var settings = App.Settings;
        var pos = settings?.NotificationPosition ?? PopupPosition.BottomRight;
        var mon = settings?.NotificationMonitor ?? -1;
        PopupWindowHelper.PositionWindow(this, pos, mon, explicitStackIndex: 0);

        // Every add, removal or move shifts the cards under the pointer: hold the allow
        // and bulk buttons off for a moment. Blocking a single card stays instant.
        _guardAllowButtons();
    }

    private void SetAllowButtonsEnabled(bool enabled)
    {
        AllowAllBtn.IsEnabled = enabled;
        BlockAllBtn.IsEnabled = enabled;
        foreach (var card in _cards) card.SetAllowEnabled(enabled);
    }

    /// <summary>A card counts as seen only when it is fully inside the scroll viewport.</summary>
    private bool IsCardFullyVisible(PromptCardControl card)
    {
        if (!card.IsVisible) return false;
        var top = card.TransformToAncestor(CardsScrollViewer).Transform(new System.Windows.Point(0, 0)).Y;
        return top >= -1 && top + card.ActualHeight <= CardsScrollViewer.ActualHeight + 1;
    }

    private void TickCountdown()
    {
        if (_countdownPaused) return;
        _remaining--;
        if (_remaining <= 0)
        {
            // Timed out: auto-block when the user opted in, otherwise close without a
            // verdict so the prompt is shown again on the next connection attempt.
            var decision = _autoBlockEnabled ? PopupDecision.BlockAlways : PopupDecision.Dismiss;
            ResolveAllCards(decision, timedOut: _autoBlockEnabled, closeWindow: true);
            return;
        }
        UpdateCountdownLabel();
    }

    private void UpdateCountdownLabel()
    {
        var clock = TimeSpan.FromSeconds(Math.Max(0, _remaining)).ToString(@"m\:ss");
        CountdownLbl.Text = clock;
    }

    /// <summary>
    /// True (and the user told why) when a window of another program lies over the stack: it could paint a false name or
    /// signature over a card while clicks pass through to the real button. Blocking stays possible.
    /// </summary>
    internal bool RefuseCoveredAllow()
    {
        if (IsPreview || CoveringProgram() is not { } other) return false;
        var dlg = new Dialogs.ConfirmDialog(Strings.T("PromptCoveredTitle"), Strings.T("PromptCovered", other), Strings.T("Ok"),
            iconType: Dialogs.ConfirmIconType.Warning) { Owner = this, Topmost = true };
        dlg.ShowDialog();
        return true;
    }

    private string? CoveringProgram()
    {
        var own = new WindowInteropHelper(this).Handle;
        if (own == IntPtr.Zero || !GetWindowRect(own, out var mine)) return null;
        var h = own;
        for (var i = 0; i < 1000 && (h = GetWindow(h, GwHwndPrev)) != IntPtr.Zero; i++)
        {
            if (!IsWindowVisible(h) || !GetWindowRect(h, out var r)) continue;
            if (r.Right <= mine.Left || r.Left >= mine.Right || r.Bottom <= mine.Top || r.Top >= mine.Bottom) continue;
            if (DwmGetWindowAttribute(h, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0) continue; // another desktop
            GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId) continue;
            try { using var p = Process.GetProcessById((int)pid); return p.ProcessName; } catch { return pid.ToString(); }
        }
        return null;
    }

    private const uint GwHwndPrev = 3;
    private const int DwmwaCloaked = 14;
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);

    private void AllowAll_Click(object sender, RoutedEventArgs e)
    {
        if (RefuseCoveredAllow()) return;
        // Only what the user can see is allowed; cards scrolled out of view keep waiting.
        var visible = _cards.Where(IsCardFullyVisible).ToList();
        if (visible.Count == _cards.Count)
        {
            ResolveAllCards(PopupDecision.AllowAlways, timedOut: false, closeWindow: true);
            return;
        }
        foreach (var card in visible) card.TriggerDecision(PopupDecision.AllowAlways);
    }

    private void BlockAll_Click(object sender, RoutedEventArgs e)
    {
        ResolveAllCards(PopupDecision.BlockAlways, timedOut: false, closeWindow: true);
    }

    private void DismissAll_Click(object sender, RoutedEventArgs e) => DismissAll();

    public void DismissAll()
    {
        ResolveAllCards(PopupDecision.Dismiss, timedOut: false, closeWindow: true);
        if (IsPreview)
        {
            DismissPreview();
        }
    }

    private void ResolveAllCards(PopupDecision decision, bool timedOut, bool closeWindow)
    {
        _countdownTimer.Stop();
        var list = _cards.ToList();
        _cards.Clear();
        CardsContainer.Children.Clear();

        if (closeWindow && !_isClosing)
        {
            _isClosing = true;
            Close();
        }

        foreach (var card in list)
        {
            card.DecisionMade -= OnCardDecisionMade;
            card.SizeChanged -= OnCardSizeChanged;
            CardResolved?.Invoke(card, decision, timedOut);
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current.MainWindow is not MainWindow mw)
            return;
        var wasTop = Topmost;
        Topmost = false;
        try { mw.OpenSettings(); }
        finally { Topmost = wasTop; }
    }

    public static void ShowPreview(PopupPosition position, int monitorIndex)
    {
        DismissPreview();

        var ev = new ConnectionEvent
        {
            AppPath = @"C:\Program Files\Demo\DemoApp.exe",
            RemoteAddress = "142.250.190.46",
            RemotePort = 443,
            Protocol = "TCP",
            Direction = Direction.Outbound,
            ProcessId = 1337
        };

        var win = new PromptStackWindow(isPreview: true);
        _activePreview = win;
        win.AddCard(ev);
        win.Show();

        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _previewTimer.Tick += (_, _) => DismissPreview();
        _previewTimer.Start();
    }

    public static void DismissPreview()
    {
        if (_previewTimer != null)
        {
            _previewTimer.Stop();
            _previewTimer = null;
        }
        if (_activePreview != null)
        {
            try { _activePreview.Close(); } catch { }
            _activePreview = null;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isClosing)
        {
            _isClosing = true;
            if (_cards.Count > 0)
            {
                ResolveAllCards(PopupDecision.Dismiss, timedOut: false, closeWindow: false);
            }
            else
            {
                _countdownTimer.Stop();
            }
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosing = true;
        _countdownTimer.Stop();
        base.OnClosed(e);
        if (_activePreview == this)
        {
            _previewTimer?.Stop();
            _previewTimer = null;
            _activePreview = null;
        }
    }
}
