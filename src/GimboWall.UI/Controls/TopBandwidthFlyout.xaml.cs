using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.UI.Services;
using GimboWall.UI.Views;
using UserControl = System.Windows.Controls.UserControl;
using Button = System.Windows.Controls.Button;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace GimboWall.UI.Controls;

public partial class TopBandwidthFlyout : UserControl
{
    public event Action<string>? QuickBlockRequested;
    public event Action? ShowHistoryRequested;

    private readonly DispatcherTimer _refreshTimer;

    public TopBandwidthFlyout()
    {
        InitializeComponent();
        RefreshLanguage();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _refreshTimer.Tick += (_, _) =>
        {
            if (!RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
        };

        FlyoutPopup.Opened += (_, _) =>
        {
            if (!RenderStabilityManager.Instance.IsRenderPaused) UpdateData();
            _refreshTimer.Start();
        };

        FlyoutPopup.Closed += (_, _) =>
        {
            _refreshTimer.Stop();
            if (Mouse.LeftButton == MouseButtonState.Pressed && FlyoutPopup.PlacementTarget is { } target
                && new Rect(target.RenderSize).Contains(Mouse.GetPosition(target)))
                _closedByPress = true;
        };
    }

    /// <summary>The press on the trigger closed the popup already; the release of that same click must not open it again.</summary>
    internal bool _closedByPress;

    public void Toggle(UIElement placementTarget)
    {
        FlyoutPopup.PlacementTarget = placementTarget;
        placementTarget.MouseLeave -= ForgetPress;
        placementTarget.MouseLeave += ForgetPress;
        if (_closedByPress)
        {
            _closedByPress = false;
            return;
        }
        FlyoutPopup.IsOpen = !FlyoutPopup.IsOpen;
    }

    private void ForgetPress(object sender, MouseEventArgs e) => _closedByPress = false;

    public void Close()
    {
        FlyoutPopup.IsOpen = false;
    }

    public void RefreshLanguage()
    {
        FlyoutTitle.Text = Strings.T("BandwidthTitle");
        FlyoutSubTitle.Text = Strings.T("BandwidthTopProcesses");
        EmptyStateText.Text = Strings.T("BandwidthNoTraffic");
        FooterText.Text = Strings.T("BandwidthFooter");
        HistoryBtn.Content = Strings.T("BandwidthHistory");
    }

    private void UpdateData()
    {
        // Rows are re-sorted by bandwidth every second: under the pointer they keep their places, a click could block the wrong program.
        if (!ConsumersList.IsMouseCaptureWithin)
        {
            var top = ProcessBandwidthService.Instance.GetTopConsumers(6);
            if (ConsumersList.IsMouseOver && ConsumersList.ItemsSource is IReadOnlyList<ProcessBandwidthUsage> shown)
                top = TrafficMonitorView.KeepOrder(shown, top).Take(shown.Count).ToList();
            ConsumersList.ItemsSource = top;

            bool hasItems = top.Count > 0;
            ConsumersList.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
            EmptyStateBorder.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        }

        var snapshot = NetworkSpeedService.Instance.CurrentSnapshot;
        TotalThroughputText.Text = $"↓ {NetworkSpeedService.FormatSpeed(snapshot.DownloadBps)}  ↑ {NetworkSpeedService.FormatSpeed(snapshot.UploadBps)}";
    }

    private void QuickBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string appPath } btn && !string.IsNullOrWhiteSpace(appPath) &&
            TrafficMonitorView.ConfirmBlock(Window.GetWindow(this), appPath, (btn.DataContext as ProcessBandwidthUsage)?.DisplayName))
        {
            QuickBlockRequested?.Invoke(appPath);
            UpdateData();
        }
    }

    private void HistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        Close();
        ShowHistoryRequested?.Invoke();
    }
}
