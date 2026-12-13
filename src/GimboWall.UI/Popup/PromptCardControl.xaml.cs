using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Wfp;
using GimboWall.UI.Services;
using Brush = System.Windows.Media.Brush;
using UserControl = System.Windows.Controls.UserControl;

namespace GimboWall.UI.Popup;

public partial class PromptCardControl : UserControl
{
    private readonly DispatcherTimer _feedbackTimer;
    private readonly CancellationTokenSource _cts = new();
    private AppIdentityInfo _identity;
    private string? _resolvedHost;

    public ConnectionEvent Event { get; }
    public bool IsPreview { get; }
    public event Action<PromptCardControl, PopupDecision>? DecisionMade;

    public PromptCardControl(ConnectionEvent ev, bool isPreview = false)
    {
        InitializeComponent();
        Event = ev;
        IsPreview = isPreview;
        DataContext = this;

        _identity = isPreview
            ? new AppIdentityInfo("DemoApp.exe", "Demo App", "Demo Software", true)
            : AppIdentity.Resolve(ev.AppPath);

        _feedbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            FeedbackLbl.Visibility = Visibility.Collapsed;
        };

        ApplyCopy();
        ApplyIdentity();
        ApplyDirection(ev);
        ApplyEndpoint(ev);
        ApplyButtonRoles(ev.Direction == Direction.Inbound);

        PathLbl.Text = ev.AppPath;
        ScopeLbl.Text = Strings.T("DecisionAppliesToProgram");

        GeoCountry.Updated += OnGeoUpdated;
        Unloaded += (_, _) =>
        {
            GeoCountry.Updated -= OnGeoUpdated;
            _cts.Cancel();
            _cts.Dispose();
            _feedbackTimer.Stop();
        };

        DismissBtn.ToolTip = Strings.T("DismissPromptTooltip");
        SearchBtn.ToolTip = Strings.T("SearchProcessWeb");
        CopyPathBtn.ToolTip = Strings.T("CopyFullPath");
        OpenFolderBtn.ToolTip = Strings.T("OpenExeFolder");

        AutomationProperties.SetName(DismissBtn, Strings.T("DismissPromptTooltip"));
        AutomationProperties.SetName(SearchBtn, Strings.T("SearchProcessWeb"));
        AutomationProperties.SetName(CopyPathBtn, Strings.T("CopyFullPath"));
        AutomationProperties.SetName(OpenFolderBtn, Strings.T("OpenExeFolder"));
        AutomationProperties.SetName(BlockBtn, Strings.T("Block"));
        AutomationProperties.SetName(AllowOnceBtn, Strings.T("AllowOnce"));
        AutomationProperties.SetName(AllowBtn, Strings.T("AllowAlways"));

        Loaded += (_, _) =>
        {
            if (!IsPreview)
            {
                _ = ResolveHostAsync(Event);
                if (ev.Direction != Direction.Inbound) _ = ShowListeningPortsAsync(ev.ProcessId);
            }
        };
    }

    /// <summary>Also open inbound for an outbound request; only offered when the program listens.</summary>
    public bool AlsoInbound => AlsoInboundChk.IsChecked == true;

    private void ApplyCopy()
    {
        BlockBtn.Content = Strings.T("Block");
        AllowOnceBtn.Content = Strings.T("AllowOnce");
        AllowOnceBtn.ToolTip = Strings.T("AllowOnceTooltip");
        AllowBtn.Content = Strings.T("AllowAlways");
        InboundWarnLbl.Text = Strings.T("InboundWarning") + " " + Strings.T("InboundOnlyThisDirection");
        NoListenLbl.Text = Strings.T("NoInboundListening");
        AlsoInboundChk.Content = Strings.T("AlsoAllowInbound");
    }

    private async Task ShowListeningPortsAsync(int pid)
    {
        // Nothing is claimed about a process that cannot be checked.
        if (pid <= 0) return;
        try
        {
            var ports = await Task.Run(() =>
                ProcessIdentity.GetImagePath(pid) == null ? null : ProcessIdentity.GetListeningPorts(pid)).ConfigureAwait(true);
            if (ports == null || !IsLoaded) return;

            var shown = string.Join(", ", ports.Take(4).Select(p => $"{p.Protocol} {p.Port}"));
            if (ports.Count > 4) shown += $", +{ports.Count - 4}";
            ApplyListening(ports.Count, shown);
            // The card grew under the pointer: reposition the stack and hold the allow buttons off.
            (Window.GetWindow(this) as PromptStackWindow)?.RecalculateLayoutAndPosition();
        }
        catch { }
    }

    private void ApplyListening(int count, string shown)
    {
        _listens = count > 0;
        NoListenRow.Visibility = _listens ? Visibility.Collapsed : Visibility.Visible;
        ListenWarn.Visibility = AlsoInboundChk.Visibility = _listens ? Visibility.Visible : Visibility.Collapsed;
        if (_listens) ListenWarnLbl.Text = Strings.T("ListensForInbound", shown);
        UpdateRecommendation();
    }

    private bool _trusted;
    private bool _listens;

    private void ApplyIdentity()
    {
        var inbound = Event.Direction == Direction.Inbound;
        TitleLbl.Text = Strings.T(inbound ? "AppWantsInbound" : "AppWantsToConnect", _identity.ProductName);

        // Green only for a verified signature, embedded or from a signed Windows catalog.
        _trusted = _identity.IsSigned;
        if (_identity.IsSigned && !string.IsNullOrEmpty(_identity.Publisher))
            PublisherLbl.Text = Strings.T("SignedBy", _identity.Publisher!);
        else if (_identity.IsSigned)
            PublisherLbl.Text = Strings.T("Signed");
        else
            PublisherLbl.Text = Strings.T("NoValidSignature");
        SetState(SigIcon, null, _trusted);
        PublisherLbl.SetResourceReference(TextBlock.ForegroundProperty, _trusted ? "TextBrush" : "BadgeWarnFgBrush");
        UpdateRecommendation();
    }

    private void UpdateRecommendation()
    {
        var harmless = _trusted && !_listens && Event.Direction != Direction.Inbound;
        RecommendLbl.Text = Strings.T(harmless ? "PromptLooksFine" : "PromptLookCloser");
        SetState(RecommendIcon, RecommendLbl, harmless);
    }

    /// <summary>Green check or orange warning, from the theme brushes so every design follows.</summary>
    private void SetState(System.Windows.Shapes.Path icon, TextBlock? label, bool ok)
    {
        var brush = ok ? "BadgeAllowFgBrush" : "BadgeWarnFgBrush";
        icon.Data = (Geometry)FindResource(ok ? "CheckGeo" : "WarnGeo");
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        label?.SetResourceReference(TextBlock.ForegroundProperty, brush);
    }

    private void ApplyDirection(ConnectionEvent ev)
    {
        var inbound = ev.Direction == Direction.Inbound;
        var brush = inbound ? "BadgeBlockFgBrush" : "AccentBrush";
        DirectionPillText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        DirectionArrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        DirectionPillText.Text = Strings.T(inbound ? "Inbound" : "Outbound");
        DirectionArrow.Data = Geometry.Parse(inbound
            ? "M 5 1.5 L 5 11 M 5 11 L 1.6 6.7 M 5 11 L 8.4 6.7"
            : "M 5 11 L 5 1.5 M 5 1.5 L 1.6 5.8 M 5 1.5 L 8.4 5.8");
        InboundWarn.Visibility = inbound ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyEndpoint(ConnectionEvent ev, string? host = null)
    {
        DetailLbl.Text = NetworkEndpoint.FormatPrimary(ev.Protocol, ev.RemoteAddress, ev.RemotePort, host);
        MetaLbl.Text = NetworkEndpoint.FormatSecondary(ev.RemoteAddress, ev.ProcessId, host != null);
        var geo = GeoCountry.Lookup(ev.RemoteAddress);
        CountryMark.Apply(geo);
        CountryLbl.Text = geo.Kind == GeoKind.Unknown ? "" : CountryDisplay.Label(geo);
        CountryLbl.Visibility = string.IsNullOrEmpty(CountryLbl.Text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyButtonRoles(bool inbound)
    {
        if (inbound)
        {
            BlockBtn.Style = (Style)FindResource("PopupDangerButton");
            AllowBtn.Style = (Style)FindResource("PopupBlockButton");
            AllowBtn.Foreground = (Brush)FindResource("TextBrush");
        }
        else
        {
            BlockBtn.Style = (Style)FindResource("PopupBlockButton");
            AllowBtn.Style = (Style)FindResource("PopupPrimaryButton");
        }
    }

    private void OnGeoUpdated()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!IsLoaded) return;
            ApplyEndpoint(Event, _resolvedHost);
        });
    }

    private async Task ResolveHostAsync(ConnectionEvent ev)
    {
        try
        {
            var host = await NetworkEndpoint.TryResolveHostAsync(ev.RemoteAddress, _cts.Token).ConfigureAwait(true);
            if (host == null || !IsLoaded) return;
            _resolvedHost = host;
            ApplyEndpoint(ev, host);
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private void Allow_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.AllowAlways);
    private void AllowOnce_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.AllowOnce);
    private void Block_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.BlockAlways);
    private void Dismiss_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.Dismiss);

    /// <summary>Allow buttons are held off while the card moves, so a click meant for another card cannot land here.</summary>
    internal void SetAllowEnabled(bool enabled)
    {
        AllowBtn.IsEnabled = enabled;
        AllowOnceBtn.IsEnabled = enabled;
    }

    private bool _isHandlingDecision;

    public void TriggerDecision(PopupDecision decision)
    {
        if (_isHandlingDecision) return;
        _isHandlingDecision = true;
        IsEnabled = false;
        DecisionMade?.Invoke(this, decision);
    }

    private void Search_Click(object s, RoutedEventArgs e)
    {
        try
        {
            var q = _identity.FileName;
            if (!string.IsNullOrEmpty(_identity.Publisher))
                q = $"\"{_identity.FileName}\" {_identity.Publisher}";
            else if (!string.IsNullOrEmpty(_identity.ProductName) &&
                     !_identity.ProductName.Equals(_identity.FileName, StringComparison.OrdinalIgnoreCase))
                q = $"\"{_identity.FileName}\" {_identity.ProductName}";

            Process.Start(new ProcessStartInfo("https://www.google.com/search?q=" + Uri.EscapeDataString(q))
            {
                UseShellExecute = true
            });
        }
        catch { }
    }

    private void CopyPath_Click(object s, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(Event.AppPath);
            ShowFeedback(Strings.T("CopiedToClipboard"));
        }
        catch { }
    }

    private void OpenFolder_Click(object s, RoutedEventArgs e)
    {
        try
        {
            var path = Event.AppPath;
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
                return;
            }
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
                return;
            }
            ShowFeedback(Strings.T("FolderOpenFailed"));
        }
        catch
        {
            ShowFeedback(Strings.T("FolderOpenFailed"));
        }
    }

    private void ShowFeedback(string text)
    {
        FeedbackLbl.Text = text;
        FeedbackLbl.Visibility = Visibility.Visible;
        _feedbackTimer.Stop();
        _feedbackTimer.Start();
    }
}
