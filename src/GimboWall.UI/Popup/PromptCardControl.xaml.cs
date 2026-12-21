using System.Collections.Concurrent;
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
using GimboWall.Service.Engine;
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

    /// <summary>Host names found by reverse lookup, by address, so the next prompt for the same server shows its name at once.</summary>
    private static readonly ConcurrentDictionary<string, string> HostCache = new();

    public ConnectionEvent Event { get; }
    public bool IsPreview { get; }
    public event Action<PromptCardControl, PopupDecision>? DecisionMade;

    public PromptCardControl(ConnectionEvent ev, bool isPreview = false)
    {
        InitializeComponent();
        Event = ev;
        IsPreview = isPreview;
        DataContext = this;

        // The signature check hashes the whole file: it runs in the background (Loaded), the card shows "checking" until then.
        _identity = isPreview
            ? new AppIdentityInfo("DemoApp.exe", "Demo App", "Demo Software", true)
            : new AppIdentityInfo(AppIdentity.DisplayFileName(ev.AppPath), AppIdentity.ResolveName(ev.AppPath), null, false);
        _identityChecked = _listenChecked = isPreview;
        _listenPending = !isPreview && ev.Direction != Direction.Inbound;

        _feedbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
        _feedbackTimer.Tick += (_, _) =>
        {
            _feedbackTimer.Stop();
            FeedbackLbl.Visibility = Visibility.Collapsed;
        };

        ApplyCopy();
        ApplyIdentity();
        ApplyDirection(ev);
        _resolvedHost = HostCache.GetValueOrDefault(ev.RemoteAddress ?? "");
        ApplyEndpoint(ev, _resolvedHost);
        ApplyButtonRoles(ev.Direction == Direction.Inbound);

        PathLbl.Text = AppIdentity.ShowPath(ev.AppPath);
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
                _ = ResolveIdentityAsync(ev.AppPath);
                if (_resolvedHost == null) _ = ResolveHostAsync(Event);
                if (ev.Direction != Direction.Inbound) _ = ShowListeningPortsAsync(ev);
                _ = ShowTargetKnownAsync(ev);
            }
        };
    }

    private async Task ResolveIdentityAsync(string appPath)
    {
        // Resolve never throws; a file it cannot read comes back unsigned.
        var identity = await Task.Run(() => AppIdentity.Resolve(appPath)).ConfigureAwait(true);
        if (!IsLoaded) return;
        _identity = identity;
        _identityChecked = true;
        ApplyIdentity();

        if (identity is not { IsSigned: true, Publisher: { Length: > 0 } publisher } || PromptManager.Instance.Firewall is not { } fw) return;
        var names = await Task.Run(() => PromptHints.SamePublisherAllowed(fw.Store.All, appPath, publisher)).ConfigureAwait(true);
        if (!IsLoaded || names == null) return;
        SamePublisherLbl.Text = Strings.T("PromptSamePublisherAllowed", names);
        SamePublisherRow.Visibility = Visibility.Visible;
    }

    private async Task ShowTargetKnownAsync(ConnectionEvent ev)
    {
        if (string.IsNullOrEmpty(ev.RemoteAddress)) return;
        // The first read of a large log takes a moment, so it never holds up the card.
        var count = await Task.Run(() => PromptHints.OtherAppsReached(ConnectionLogReader.Refresh(), ev.RemoteAddress, ev.AppPath)).ConfigureAwait(true);
        if (!IsLoaded || count == 0) return;
        TargetKnownLbl.Text = count == 1 ? Strings.T("PromptTargetReachedOne") : Strings.T("PromptTargetReachedMany", count);
        TargetKnownRow.Visibility = Visibility.Visible;
    }

    /// <summary>Also open inbound for an outbound request; only offered when the program listens.</summary>
    public bool AlsoInbound => AlsoInboundChk.IsChecked == true;

    /// <summary>Alone the card is the whole window, with a rounded head; in a stack a line on top splits it from the card above.</summary>
    public void SetPlacement(bool alone)
    {
        CardRoot.BorderThickness = alone ? new Thickness(0) : new Thickness(0, 1, 0, 0);
        HeadTint.CornerRadius = alone ? new CornerRadius(11, 11, 0, 0) : new CornerRadius(0);
    }

    private void ApplyCopy()
    {
        BlockBtn.Content = Strings.T("Block");
        AllowOnceBtn.Content = Strings.T("AllowOnce");
        AllowOnceBtn.ToolTip = Strings.T("AllowOnceUntilClosedTooltip");
        AllowBtn.Content = Strings.T("AllowAlways");
        InboundWarnLbl.Text = Strings.T("InboundWarning") + " " + Strings.T("InboundOnlyThisDirection");
        NoListenLbl.Text = Strings.T("NoInboundListening");
        AlsoInboundChk.Content = Strings.T("AlsoAllowInbound");
        foreach (var row in Rows.Children.OfType<Grid>())
            if (row.Children.OfType<TextBlock>().FirstOrDefault() is { Tag: string key } label) label.Text = Strings.T(key);
    }

    private async Task ShowListeningPortsAsync(ConnectionEvent ev)
    {
        var pid = ev.ProcessId;
        List<(string Protocol, int Port)>? ports = null;
        try
        {
            // Nothing is claimed about a process that cannot be checked, or whose PID now belongs to another program.
            if (pid > 0)
                ports = await Task.Run(() => IsSameProgram(ProcessIdentity.GetImagePath(pid), ev.AppPath)
                    ? ProcessIdentity.GetListeningPorts(pid) : null).ConfigureAwait(true);
        }
        catch { }
        if (!IsLoaded) return;
        _listenPending = false;
        if (ports == null)
        {
            UpdateRecommendation();
            return;
        }

        var shown = string.Join(", ", ports.Take(4).Select(p => $"{p.Protocol} {p.Port}"));
        if (ports.Count > 4) shown += $", +{ports.Count - 4}";
        ApplyListening(ports.Count, shown);
    }

    private static bool IsSameProgram(string? imagePath, string appPath)
    {
        try
        {
            return imagePath != null && AppRule.Normalize(imagePath) == AppRule.Normalize(appPath);
        }
        catch
        {
            return false;
        }
    }

    private void ApplyListening(int count, string shown)
    {
        _listenChecked = true;
        _listens = count > 0;
        NoListenRow.Visibility = _listens ? Visibility.Collapsed : Visibility.Visible;
        ListenWarn.Visibility = AlsoInboundChk.Visibility = _listens ? Visibility.Visible : Visibility.Collapsed;
        if (_listens) ListenWarnLbl.Text = Strings.T("ListensForInbound", shown);
        UpdateRecommendation();
    }

    private bool _trusted;
    private bool _listens;
    private bool _identityChecked;
    private bool _listenChecked;
    private bool _listenPending;

    private void ApplyIdentity()
    {
        var inbound = Event.Direction == Direction.Inbound;
        AppNameLbl.Text = _identity.ProductName;
        AppNameLbl.ToolTip = _identity.ProductName;
        TitleLbl.Text = Strings.T(inbound ? "PromptWantsInbound" : "PromptWantsOnline");

        // Green only for a verified signature, embedded or from a signed Windows catalog.
        _trusted = _identityChecked && _identity.IsSigned;
        if (!_identityChecked)
            PublisherLbl.Text = Strings.T("PromptCheckingSignature");
        else if (_identity.IsSigned && !string.IsNullOrEmpty(_identity.Publisher))
            PublisherLbl.Text = Strings.T("SignedBy", _identity.Publisher!);
        else if (_identity.IsSigned)
            PublisherLbl.Text = Strings.T("Signed");
        else
            PublisherLbl.Text = Strings.T("NoValidSignature");
        SetState(SigIcon, null, _identityChecked ? _trusted : null);
        PublisherLbl.SetResourceReference(TextBlock.ForegroundProperty,
            !_identityChecked ? "SubTextBrush" : _trusted ? "TextBrush" : "BadgeWarnFgBrush");
        UpdateRecommendation();
    }

    private void UpdateRecommendation()
    {
        if (!_identityChecked || _listenPending)
        {
            RecommendLbl.Text = Strings.T("PromptStillChecking");
            SetState(RecommendIcon, RecommendLbl, null);
            return;
        }
        // An outbound request looks fine only once its ports were checked and it does not listen.
        var harmless = _trusted && _listenChecked && !_listens && Event.Direction != Direction.Inbound;
        RecommendLbl.Text = Strings.T(harmless ? "PromptLooksFine" : "PromptLookCloser");
        SetState(RecommendIcon, RecommendLbl, harmless);
        // Outbound only (inbound keeps its warning roles): green when all checks passed, plain when the card says look closer.
        if (Event.Direction != Direction.Inbound)
            AllowBtn.Style = (Style)FindResource(harmless ? "PopupAllowButton" : "PopupSecondaryButton");
    }

    /// <summary>Green check, orange warning or a neutral "still checking", from the theme brushes so every design follows.</summary>
    private void SetState(System.Windows.Shapes.Path icon, TextBlock? label, bool? ok)
    {
        var brush = ok switch { true => "BadgeAllowFgBrush", false => "BadgeWarnFgBrush", null => "SubTextBrush" };
        icon.Data = (Geometry)FindResource(ok switch { true => "CheckGeo", false => "WarnGeo", null => "InfoGeo" });
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        label?.SetResourceReference(TextBlock.ForegroundProperty, brush);
    }

    private void ApplyDirection(ConnectionEvent ev)
    {
        var inbound = ev.Direction == Direction.Inbound;
        var brush = inbound ? "BadgeBlockFgBrush" : "AccentBrush";
        DirectionPillText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        DirectionArrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        HeadTint.SetResourceReference(Border.BackgroundProperty, brush);
        DirectionPillText.Text = Strings.T(inbound ? "Inbound" : "Outbound");
        DirectionArrow.Data = Geometry.Parse(inbound
            ? "M 5 1.5 L 5 11 M 5 11 L 1.6 6.7 M 5 11 L 8.4 6.7"
            : "M 5 11 L 5 1.5 M 5 1.5 L 1.6 5.8 M 5 1.5 L 8.4 5.8");
        InboundWarn.Visibility = inbound ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyEndpoint(ConnectionEvent ev, string? host = null)
    {
        TargetLbl.Text = HostNames.Label(host, ev.RemoteAddress);
        TargetLbl.ToolTip = TargetLbl.Text;
        // An event without a process (PID 0) shows no "PID 0".
        DetailLbl.Text = $"{NetworkEndpoint.ServiceLabel(ev.Protocol, ev.RemotePort)} · Port {ev.RemotePort}"
            + (ev.ProcessId > 0 ? $" · PID {ev.ProcessId}" : "");
        var geo = GeoCountry.Lookup(ev.RemoteAddress);
        CountryMark.Apply(geo);
        CountryLbl.Text = geo.Kind == GeoKind.Unknown ? "" : CountryDisplay.Label(geo);
        CountryRow.Visibility = string.IsNullOrEmpty(CountryLbl.Text) ? Visibility.Collapsed : Visibility.Visible;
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
            if (host == null) return;
            if (HostCache.Count > 1000) HostCache.Clear(); // shortcut: whole-cache reset instead of LRU, fine for prompt volumes
            HostCache[ev.RemoteAddress] = host;
            if (!IsLoaded) return;
            _resolvedHost = host;
            ApplyEndpoint(ev, host);
        }
        catch (OperationCanceledException) { }
        catch { }
    }

    private void Allow_Click(object s, RoutedEventArgs e) { if (!Covered()) TriggerDecision(PopupDecision.AllowAlways); }
    private void AllowOnce_Click(object s, RoutedEventArgs e) { if (!Covered()) TriggerDecision(PopupDecision.AllowOnce); }
    private bool Covered() => Window.GetWindow(this) is PromptStackWindow stack && stack.RefuseCoveredAllow();
    private void Block_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.BlockAlways);
    private void Dismiss_Click(object s, RoutedEventArgs e) => TriggerDecision(PopupDecision.Dismiss);

    /// <summary>Allow buttons are held off while the card moves, so a click meant for another card cannot land here.</summary>
    internal void SetAllowEnabled(bool enabled)
    {
        AllowBtn.IsEnabled = enabled;
        AllowOnceBtn.IsEnabled = enabled;
    }

    internal void SetBlockEnabled(bool enabled) => BlockBtn.IsEnabled = enabled;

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
        var q = _identity.FileName;
        if (!string.IsNullOrEmpty(_identity.Publisher))
            q = $"\"{_identity.FileName}\" {_identity.Publisher}";
        else if (!string.IsNullOrEmpty(_identity.ProductName) &&
                 !_identity.ProductName.Equals(_identity.FileName, StringComparison.OrdinalIgnoreCase))
            q = $"\"{_identity.FileName}\" {_identity.ProductName}";

        ShellOpen.Url("https://www.google.com/search?q=" + Uri.EscapeDataString(q));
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
                ShellOpen.Explorer($"/select,\"{path}\"");
                return;
            }
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                ShellOpen.Explorer($"\"{dir}\"");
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
