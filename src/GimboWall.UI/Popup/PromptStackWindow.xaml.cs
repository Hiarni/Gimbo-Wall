using System.ComponentModel;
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
    private readonly Action _guardBlockButtons;
    /// <summary>Whether the pointer is over the stack; replaceable in tests.</summary>
    internal Func<bool> IsPointerOver;
    /// <summary>The real cursor against the window rect; IsMouseOver lags behind a window that moved under a still pointer.</summary>
    internal Func<bool> IsCursorOverWindow;
    private readonly bool _autoBlockEnabled;
    private readonly int _timeoutSeconds; // 0 = waits until the user decides
    private int _remaining = DefaultTimeoutSeconds;
    private bool _countdownPaused;
    private bool _isClosing;
    private readonly DispatcherTimer _pointerTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private System.Drawing.Point _lastPointer;
    private long _lastPointerMove;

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
        _autoBlockEnabled = AutoBlocksAtTimeout(settings, isPreview);
        _remaining = _timeoutSeconds;

        SourceInitialized += (_, _) => PopupWindowHelper.ApplyNoActivateChrome(this);
        Loaded += OnLoaded;
        MouseLeave += (_, _) => _countdownPaused = false;
        TopBar.MouseLeftButtonDown += Drag_MouseLeftButtonDown;

        ApplyCopy();

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += (_, _) => TickCountdown();
        _guardAllowButtons = PopupWindowHelper.CreateClickGuard(SetAllowButtonsEnabled);
        _guardBlockButtons = PopupWindowHelper.CreateClickGuard(SetBlockButtonsEnabled);
        IsPointerOver = () => IsMouseOver;
        IsCursorOverWindow = () => GetCursorPos(out var p) && PopupWindowHelper.ContainsScreenPoint(this, p.X, p.Y);
        // A window that covered the card and vanished under a still pointer must not turn the next click into "Allow".
        // Moving the pointer in yourself is no such case: the buttons stay usable instead of greying out on every visit.
        _pointerTimer.Tick += (_, _) => SamplePointer();
        _pointerTimer.Start();
        MouseEnter += (_, _) =>
        {
            _countdownPaused = true;
            SamplePointer();
            if (PointerWasStill(_lastPointerMove, Environment.TickCount64)) _guardAllowButtons();
        };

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
            // The bar has the colour of what happens at zero: red when the card then blocks, the accent when it just closes.
            CountdownBar.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, _autoBlockEnabled ? "BadgeBlockFgBrush" : "AccentBrush");
            CountdownBar.Visibility = Visibility.Visible;
            CountdownBadge.ToolTip = Strings.T(_autoBlockEnabled ? "CountdownAutoBlockTooltip" : "CountdownManualTooltip");
            AutomationProperties.SetName(CountdownBadge, Strings.T(_autoBlockEnabled ? "CountdownAutoBlockTooltip" : "CountdownManualTooltip"));
            UpdateCountdownLabel();
        }
    }

    // The top bar or a card's head moves the window; buttons on them handle their own clicks first.
    private void Drag_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        try { DragMove(); } catch { }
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

    public void AddCard(ConnectionEvent ev)
    {
        var card = new PromptCardControl(ev, IsPreview);
        card.DecisionMade += OnCardDecisionMade;
        card.SizeChanged += OnCardSizeChanged;
        card.HeaderBar.MouseLeftButtonDown += Drag_MouseLeftButtonDown;
        _cards.Add(card);
        // Anchored at the bottom the stack grows upward, leaving the older cards and the Block button under the pointer where they were.
        if (App.Settings?.NotificationPosition is null or PopupPosition.BottomLeft or PopupPosition.BottomCenter or PopupPosition.BottomRight)
            CardsContainer.Children.Insert(0, card);
        else CardsContainer.Children.Add(card);
        if (!IsPreview) PopupWindowHelper.FadeIn(card);

        // The first card gets the full time; a later one at least a minute to be read, never a reset for all (at most 20 cards).
        if (!IsPreview)
        {
            _remaining = _cards.Count == 1 ? _timeoutSeconds : Math.Max(_remaining, Math.Min(_timeoutSeconds, 60));
            UpdateCountdownLabel();
        }

        UpdateStackHeader();
        RecalculateLayoutAndPosition();
    }

    private void OnCardDecisionMade(PromptCardControl card, PopupDecision decision)
    {
        RemoveCard(card, decision, timedOut: false);
    }

    /// <summary>A card grew after it appeared (host name, ports, signature, copy feedback): reposition the stack and hold the allow buttons off again.
    /// Deferred, as it fires inside a layout pass.</summary>
    private void OnCardSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Fired by the recalculation itself, which lays the cards out at two widths: each would ask for the next one, without end.
        if (_recalculating || !e.HeightChanged || sender is not PromptCardControl card) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            // Details filling in move the buttons; that only matters while the pointer is over them.
            if (!_isClosing && _cards.Contains(card)) RecalculateLayoutAndPosition(guard: IsMouseOver);
        });
    }

    /// <summary>The pointer counts as still when it has not moved for longer than one sampling step plus slack.</summary>
    internal static bool PointerWasStill(long lastMoveTick, long nowTick) => nowTick - lastMoveTick > 150;

    private void SamplePointer()
    {
        if (!GetCursorPos(out var p)) return;
        var point = new System.Drawing.Point(p.X, p.Y);
        if (point == _lastPointer) return;
        _lastPointer = point;
        _lastPointerMove = Environment.TickCount64;
    }

    private struct CursorPoint { public int X; public int Y; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out CursorPoint point);

    public void RemoveCard(PromptCardControl card, PopupDecision decision, bool timedOut = false)
    {
        card.DecisionMade -= OnCardDecisionMade;
        card.SizeChanged -= OnCardSizeChanged;
        card.HeaderBar.MouseLeftButtonDown -= Drag_MouseLeftButtonDown;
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
        var alone = count == 1;
        foreach (var card in _cards) card.SetPlacement(alone);
        TopBar.Visibility = alone ? Visibility.Collapsed : Visibility.Visible;

        // A lone card is the whole window and carries settings and countdown in its head; from two cards on they go back to the top bar.
        System.Windows.Controls.Panel home = alone ? _cards[0].HeadExtras : TopTools;
        if (count > 0 && SharedTools.Parent != home)
        {
            (SharedTools.Parent as System.Windows.Controls.Panel)?.Children.Remove(SharedTools);
            if (alone) home.Children.Add(SharedTools);
            else TopTools.Children.Insert(1, SharedTools);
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

    private bool _recalculating;

    public void RecalculateLayoutAndPosition(bool guard = true)
    {
        _recalculating = true;
        // Switching the scroll bar off and on again below goes back to the top, away from the card being read.
        var offset = CardsScrollViewer.VerticalOffset;
        try
        {
            FitCards();
            if (offset > 0) CardsScrollViewer.ScrollToVerticalOffset(offset);
        }
        finally { _recalculating = false; }

        // Only cards seen in full are allowed: in a view lower than every card the button could do nothing.
        AllowAllBtn.Visibility = _cards.Any(c => c.ActualHeight <= CardsScrollViewer.ActualHeight + 1) ? Visibility.Visible : Visibility.Collapsed;

        var settings = App.Settings;
        var pos = settings?.NotificationPosition ?? PopupPosition.BottomRight;
        var mon = settings?.NotificationMonitor ?? -1;
        PopupWindowHelper.PositionWindow(this, pos, mon, explicitStackIndex: 0);
        if (!IsPreview) AppInfoToast.MakeRoomForPrompts();

        // Every add, removal or move shifts the cards under the pointer: hold the allow
        // and bulk buttons off for a moment. Block too, but only under the pointer, where another card's Block can slide in.
        // A dragged stack snaps back to the corner here when a card grows: it can land under a pointer that was elsewhere,
        // which IsMouseOver only learns at the next mouse event.
        var underPointer = IsCursorOverWindow();
        if (!guard && !underPointer) return;
        _guardAllowButtons();
        if (IsPointerOver() || underPointer) _guardBlockButtons();
    }

    private void FitCards()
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
            // The viewport opens at the top, so the first cards in display order are the ones shown (the newest when anchored at the bottom).
            foreach (var card in CardsContainer.Children.OfType<PromptCardControl>().Take(MaxVisibleCards))
            {
                card.Measure(new System.Windows.Size(availW, double.PositiveInfinity));
                visibleHeight += card.DesiredSize.Height;
            }
            CardsScrollViewer.MaxHeight = visibleHeight > 100 ? visibleHeight : 450;
        }

        SizeToContent = SizeToContent.Height;
        UpdateLayout();
        UiScale.FitToWorkArea(this, CardsScrollViewer);
    }

    private void SetBlockButtonsEnabled(bool enabled)
    {
        foreach (var card in _cards) card.SetBlockEnabled(enabled);
    }

    private void SetAllowButtonsEnabled(bool enabled)
    {
        AllowAllBtn.IsEnabled = enabled;
        BlockAllBtn.IsEnabled = enabled;
        foreach (var card in _cards) card.SetAllowEnabled(enabled);
    }

    /// <summary>A card counts as seen only when it is fully inside the scroll viewport and on the screen: the stack can be
    /// dragged past the screen's edge, or be left there by a monitor that went away.</summary>
    private bool IsCardFullyVisible(PromptCardControl card)
    {
        if (!card.IsVisible) return false;
        var top = card.TransformToAncestor(CardsScrollViewer).Transform(new System.Windows.Point(0, 0)).Y;
        // A card still sliding in (FadeIn) is drawn a few pixels lower; judge where it lands.
        var slideY = card.RenderTransform is System.Windows.Media.TranslateTransform slide ? slide.Y : 0;
        top -= slideY;
        if (top < -1 || top + card.ActualHeight > CardsScrollViewer.ActualHeight + 1) return false;
        if (IsPreview) return true;

        // Bounds through the whole chain, so the window's text-size scale counts; shifted back by the slide, in card units.
        var inWindow = card.TransformToAncestor(this).TransformBounds(new Rect(0, -slideY, card.ActualWidth, card.ActualHeight));
        var onScreen = new Rect(Left + inWindow.X, Top + inWindow.Y, inWindow.Width, inWindow.Height);
        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        area.Inflate(1, 1);
        return area.Contains(onScreen);
    }

    private void TickCountdown()
    {
        if (_countdownPaused) return;
        _remaining--;
        if (_remaining <= 0)
        {
            // Timed out: auto-block when the user opted in, otherwise close without a
            // verdict so the prompt is shown again on the next connection attempt.
            // Read again now: switched off meanwhile, it no longer blocks. Switched on, it still only closes, as the bar showed.
            var autoBlock = _autoBlockEnabled && AutoBlocksAtTimeout(App.Settings, IsPreview);
            var decision = autoBlock ? PopupDecision.BlockAlways : PopupDecision.Dismiss;
            ResolveAllCards(decision, timedOut: autoBlock, closeWindow: true);
            return;
        }
        UpdateCountdownLabel();
    }

    private void UpdateCountdownLabel()
    {
        var clock = TimeSpan.FromSeconds(Math.Max(0, _remaining)).ToString(@"m\:ss");
        CountdownLbl.Text = clock;
        if (_timeoutSeconds > 0)
        {
            var share = Math.Clamp((double)_remaining / _timeoutSeconds, 0, 1);
            // One second per tick, so the bar slides evenly instead of jumping.
            CountdownScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty,
                new System.Windows.Media.Animation.DoubleAnimation(share, TimeSpan.FromSeconds(SystemParameters.ClientAreaAnimation ? 1 : 0)));
        }
    }

    /// <summary>Whether an unanswered prompt becomes a permanent block when its time runs out.</summary>
    internal static bool AutoBlocksAtTimeout(AppSettings? settings, bool isPreview) =>
        !isPreview && settings is { PopupAutoBlockEnabled: true } && AppSettings.NormalizePromptTimeout(settings.PopupAutoBlockSeconds) > 0;

    /// <summary>True (and the user told why) when another program's window lies over the stack: it could paint a false name or signature over a card
    /// while clicks pass through to the real button. Blocking stays possible.</summary>
    internal bool RefuseCoveredAllow() => !IsPreview && PopupWindowHelper.RefuseWhenCovered(this);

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
        _pointerTimer.Stop();
        base.OnClosed(e);
        if (_activePreview == this)
        {
            _previewTimer?.Stop();
            _previewTimer = null;
            _activePreview = null;
        }
    }
}
