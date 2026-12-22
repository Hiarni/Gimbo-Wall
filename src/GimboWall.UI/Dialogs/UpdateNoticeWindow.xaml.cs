using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace GimboWall.UI.Dialogs;

internal enum UpdatePhase { Available, Downloading, Ready }

public partial class UpdateNoticeWindow : Window
{
    private int _monitorIndex = -1;
    private PopupPosition _position;
    private bool _positionQueued;
    private UpdateCheckResult? _release;
    private UpdatePhase _phase;
    private UpdateDownloadProgress _progress;
    private bool _cancelling;
    private bool _installing;
    private string? _error;

    internal event Action? OpenReleaseRequested;
    internal event Action? SkipRequested;
    internal event Action? CancelDownloadRequested;
    internal event Func<Task>? PrimaryRequested;

    private readonly Action _guardClicks;

    public UpdateNoticeWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => PositionAtMonitorEdge();
        // Hit testing, not IsEnabled: RefreshLocalization owns the buttons' enabled state.
        _guardClicks = PopupWindowHelper.CreateClickGuard(enabled => ((UIElement)Content).IsHitTestVisible = enabled);
    }

    internal void Present(int monitorIndex, PopupPosition position, bool activate)
    {
        _monitorIndex = monitorIndex;
        _position = position;
        var screens = PopupWindowHelper.GetSortedScreens();
        if (monitorIndex >= 0 && monitorIndex < screens.Length)
        {
            var screen = screens[monitorIndex];
            var (scaleX, scaleY) = PopupWindowHelper.GetMonitorScale(screen);
            Width = Math.Min(564, Math.Max(1, screen.WorkingArea.Width / scaleX - 16));
            MaxHeight = Math.Max(1, screen.WorkingArea.Height / scaleY - 16);
            UiScale.ApplyTo(this); // the width above is the 100 % width
        }

        if (!IsVisible)
        {
            Opacity = 0;
            PopupWindowHelper.PositionWindow(this, _position, _monitorIndex);
            // Unasked it opens in the prompts' corner, its "Restart" where a card's "Allow" was: a click meant for that is held off.
            if (!activate) _guardClicks();
            Show();
        }
        UpdateLayout();
        PopupWindowHelper.PositionWindow(this, _position, _monitorIndex);
        Opacity = 1;
        if (activate)
        {
            Activate();
            LaterButton.Focus();
        }
    }

    private void PositionAtMonitorEdge()
    {
        if (!IsVisible || _positionQueued) return;
        _positionQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            _positionQueued = false;
            if (IsVisible)
                PopupWindowHelper.PositionWindow(this, _position, _monitorIndex);
        });
    }

    internal void Render(UpdateCheckResult release, UpdatePhase phase, UpdateDownloadProgress progress,
        bool cancelling, bool installing, string? error)
    {
        _release = release;
        // "Cancel download" and "Update now"/"Restart" share the right-hand slot: a click meant for the one must not hit the other.
        if (IsVisible && phase != _phase) _guardClicks();
        _phase = phase;
        _progress = progress;
        _cancelling = cancelling;
        _installing = installing;
        _error = error;
        RefreshLocalization();
    }

    internal void RefreshLocalization()
    {
        if (_release is not { } release) return;
        bool available = _phase == UpdatePhase.Available;
        bool downloading = _phase == UpdatePhase.Downloading;
        Title = StageTitle.Text = Strings.T(_phase switch
        {
            UpdatePhase.Downloading => _cancelling ? "UpdateCancelling" : "UpdateDownloadingTitle",
            UpdatePhase.Ready => "UpdateReady",
            _ => "UpdateAvailableTitle"
        });
        // Green once the download is in and its checksum matched (VerifyDownloadAsync), the accent before.
        HeadTint.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty,
            _phase == UpdatePhase.Ready ? "BadgeAllowFgBrush" : "AccentBrush");
        VersionLabel.Text = _phase == UpdatePhase.Ready
            ? Strings.T("UpdateReadyDetail", release.LatestVersionLabel)
            : $"{UpdateService.GetCurrentVersionLabel()} → {release.LatestVersionLabel}" + (release.PublishedAt is { } published
                ? $" · {published.ToLocalTime().ToString("d", Views.LogStats.UiCulture)}" : "");

        NotesTitle.Text = Strings.T("UpdateHighlights");
        var notes = ReleaseNotes.Peek(release.ReleaseNotes, Strings.Current);
        NotesList.ItemsSource = notes;
        NotesUnavailable.Text = Strings.T("UpdateNotesUnavailable");
        NotesUnavailable.Visibility = VisibleWhen(notes.Length == 0);
        var fixes = notes.Length == 0 ? 0 : ReleaseNotes.FixCount(release.ReleaseNotes, Strings.Current);
        MoreFixesText.Text = fixes == 1 ? Strings.T("UpdateMoreFix") : Strings.T("UpdateMoreFixes", fixes);
        MoreFixesText.Visibility = VisibleWhen(fixes > 0);
        var error = _error ?? (available ? release.PackageError : null);
        ErrorText.Text = error is null ? "" : Strings.T(error);
        ErrorRow.Visibility = VisibleWhen(error is not null);

        GitHubButton.Content = Strings.T("UpdateViewGitHub");
        GitHubButton.Visibility = VisibleWhen(available);
        GitHubButton.IsEnabled = UpdateService.IsGitHubUrl(release.ReleaseUrl);
        SkipButton.Content = Strings.T("UpdateSkipVersion");
        SkipButton.Visibility = VisibleWhen(available);
        LaterButton.Content = Strings.T(downloading ? "UpdateDownloadBackground" : "Later");
        CancelButton.Content = Strings.T("UpdateCancelDownload");
        CancelButton.Visibility = VisibleWhen(downloading);
        CancelButton.IsEnabled = !_cancelling;
        PrimaryButton.Content = Strings.T(available ? "UpdateNow" :
            string.Equals(Path.GetExtension(release.AssetName), ".zip", StringComparison.OrdinalIgnoreCase)
                ? "UpdateOpenDownloadFolder" : "UpdateRestart");
        PrimaryButton.Visibility = VisibleWhen(!downloading);
        PrimaryButton.IsEnabled = !_installing && (!available || release.PackageError is null);
        var dismiss = Strings.T(downloading ? "UpdateDownloadBackground" : "Close");
        DismissButton.ToolTip = dismiss;
        AutomationProperties.SetName(DismissButton, dismiss);
        DownloadPanel.Visibility = VisibleWhen(downloading);
        if (downloading) RenderProgress(_progress);
    }

    internal void RenderProgress(UpdateDownloadProgress progress)
    {
        _progress = progress;
        var label = Strings.T("UpdateDownloadProgress");
        var culture = Views.LogStats.UiCulture;
        string Mb(long bytes) => (bytes / 1_000_000d).ToString("0.0", culture) + " MB";
        bool known = progress.Total is > 0;
        var percent = known ? Math.Min(100, 100d * progress.Downloaded / progress.Total!.Value) : 0;
        ProgressText.Text = known ? Strings.T("UpdateDownloadedOf", Mb(progress.Downloaded), Mb(progress.Total!.Value)) : Mb(progress.Downloaded);
        PercentText.Text = known ? $"{Math.Floor(percent).ToString(culture)} %" : "";
        AutomationProperties.SetName(DownloadProgressBar, label);
        DownloadProgressBar.IsIndeterminate = !known;
        DownloadProgressBar.Value = percent;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Close();
    }

    private void GitHub_Click(object sender, RoutedEventArgs e) => OpenReleaseRequested?.Invoke();
    private void Skip_Click(object sender, RoutedEventArgs e) => SkipRequested?.Invoke();
    private void Cancel_Click(object sender, RoutedEventArgs e) => CancelDownloadRequested?.Invoke();
    private void Dismiss_Click(object sender, RoutedEventArgs e) => Close();

    private async void Primary_Click(object sender, RoutedEventArgs e)
    {
        if (PrimaryRequested is { } action) await action();
    }

    private static Visibility VisibleWhen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
