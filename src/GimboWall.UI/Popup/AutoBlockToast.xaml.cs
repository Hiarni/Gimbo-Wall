using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI.Services;

namespace GimboWall.UI.Popup;

public partial class AutoBlockToast : Window
{
    private static readonly List<AutoBlockToast> _active = new();
    private readonly DispatcherTimer _autoCloseTimer;
    private readonly Action? _onUndo;
    private readonly Action _guardUndo;

    public ConnectionEvent Event { get; }

    public AutoBlockToast(ConnectionEvent ev, Action? onUndo)
    {
        InitializeComponent();
        _guardUndo = PopupWindowHelper.CreateClickGuard(enabled => UndoBtn.IsEnabled = enabled);
        Event = ev;
        _onUndo = onUndo;
        DataContext = this;
        Title = Strings.T("WindowAutoBlocked");

        SourceInitialized += (_, _) => PopupWindowHelper.ApplyNoActivateChrome(this);
        Loaded += (_, _) => { PositionToast(); if (Content is FrameworkElement root) PopupWindowHelper.FadeIn(root); };

        var name = ev.DisplayName;
        TitleLbl.Text = Strings.T("AutoBlockedTitle");
        BadgeLbl.Text = Strings.T("AutoBlockedBadge");
        DescLbl.Text = Strings.T("AutoBlockedDesc", name);
        UndoBtn.Content = Strings.T("AutoBlockedUndo");
        CloseBtn.ToolTip = Strings.T("Close");
        AutomationProperties.SetName(CloseBtn, Strings.T("Close"));
        AutomationProperties.SetName(UndoBtn, Strings.T("AutoBlockedUndo"));

        PositionToast();

        _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        _autoCloseTimer.Tick += (_, _) =>
        {
            _autoCloseTimer.Stop();
            CloseToast();
        };
        _autoCloseTimer.Start();

        MouseEnter += (_, _) => _autoCloseTimer.Stop();
        MouseLeave += (_, _) =>
        {
            _autoCloseTimer.Stop();
            _autoCloseTimer.Start();
        };
        MouseLeftButtonDown += OnBodyClick;
    }

    private void PositionToast()
    {
        UpdateLayout();
        PopupWindowHelper.PositionWindow(this, App.Settings.NotificationPosition, App.Settings.NotificationMonitor);
        // The toast may appear right under the pointer: "allow this program" waits a moment.
        _guardUndo();
    }

    public static void ShowToast(ConnectionEvent ev, Action? onUndo = null)
    {
        if (Common.Settings.AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings))
            return;

        System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
        {
            if (Common.Settings.AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings))
                return;
            if (PopupWindowHelper.HasOpenPermissionPopup()) return;
            // A burst of timeouts: the rest stays in the notifications list instead of a wall of windows.
            if (_active.Count >= 3) return;
            var toast = new AutoBlockToast(ev, onUndo);
            _active.Add(toast);
            toast.Show();
        });
    }

    public static void CloseAll()
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(() =>
        {
            foreach (var toast in _active.ToList())
                toast.CloseToast();
        });
    }

    private void OnBodyClick(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        // While the click guard has it greyed out, WPF hands a click on the button to the card behind it.
        if (new Rect(UndoBtn.RenderSize).Contains(e.GetPosition(UndoBtn))) return;
        _autoCloseTimer.Stop();
        CloseToast();
        OpenNotifications();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        // Closed first: the allow asks in a modal dialog the topmost toast would sit on.
        CloseToast();
        try { _onUndo?.Invoke(); } catch { }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        CloseToast();
    }

    private void CloseToast()
    {
        _active.Remove(this);
        try { Close(); } catch { }
    }

    private static void OpenNotifications()
    {
        if (System.Windows.Application.Current.MainWindow is not MainWindow mw) return;
        mw.ShowNotifications();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is System.Windows.Controls.Button) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }
}
