using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI.Services;

namespace GimboWall.UI.Popup;

public partial class FirstActivityToast : Window
{
    private static readonly List<FirstActivityToast> _activeToasts = new();
    private readonly DispatcherTimer _autoCloseTimer;

    public ConnectionEvent Event { get; }

    public FirstActivityToast(ConnectionEvent ev)
    {
        InitializeComponent();
        Event = ev;
        DataContext = this;
        Title = Strings.T("WindowFirstActivity");

        SourceInitialized += (_, _) => PopupWindowHelper.ApplyNoActivateChrome(this);
        Loaded += (_, _) => PositionToast();

        TitleLbl.Text = Strings.T("FirstNetworkActivity");
        TimeLbl.Text = Strings.T("Now");
        NewBadgeLbl.Text = Strings.T("NewBadge");
        DescLbl.Text = Strings.T("FirstNetworkActivityDesc", ev.DisplayName);
        CloseBtn.ToolTip = Strings.T("Close");
        AutomationProperties.SetName(CloseBtn, Strings.T("Close"));

        var inbound = ev.Direction == Direction.Inbound;
        var brush = inbound ? "BadgeBlockFgBrush" : "AccentBrush";
        DirectionPillText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, brush);
        DirectionArrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        DirectionPillText.Text = Strings.T(inbound ? "Inbound" : "Outbound");
        DirectionArrow.Data = Geometry.Parse(inbound
            ? "M 5 1.5 L 5 11 M 5 11 L 1.6 6.7 M 5 11 L 8.4 6.7"
            : "M 5 11 L 5 1.5 M 5 1.5 L 1.6 5.8 M 5 1.5 L 8.4 5.8");

        EndpointLbl.Text = NetworkEndpoint.FormatPrimary(ev.Protocol, ev.RemoteAddress, ev.RemotePort);
        PositionToast();

        _autoCloseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5.5)
        };
        _autoCloseTimer.Tick += (_, _) =>
        {
            _autoCloseTimer.Stop();
            CloseToast();
        };
        _autoCloseTimer.Start();

        MouseLeftButtonDown += (_, _) =>
        {
            _autoCloseTimer.Stop();
            CloseToast();
            if (System.Windows.Application.Current.MainWindow is MainWindow mw)
            {
                if (mw.WindowState == WindowState.Minimized) mw.WindowState = WindowState.Normal;
                mw.Show();
                mw.Activate();
            }
        };
    }

    private void PositionToast()
    {
        UpdateLayout();
        PopupWindowHelper.PositionWindow(this, App.Settings.NotificationPosition, App.Settings.NotificationMonitor);
    }

    public static void ShowToast(ConnectionEvent ev)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var toast = new FirstActivityToast(ev);
            _activeToasts.Add(toast);
            toast.Show();
        });
    }

    private void Close_Click(object s, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        CloseToast();
    }

    private void CloseToast()
    {
        _activeToasts.Remove(this);
        try { Close(); } catch { }
    }
}
