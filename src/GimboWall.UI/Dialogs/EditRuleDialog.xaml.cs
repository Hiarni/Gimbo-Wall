using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;
using GimboWall.UI.Views;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;

namespace GimboWall.UI.Dialogs;

public partial class EditRuleDialog : Window
{
    public string AppPath { get; }
    public string DisplayName { get; }
    public Verdict InboundVerdict { get; private set; }
    public Verdict OutboundVerdict { get; private set; }
    public GeoResult Geo { get; }
    public string? CountryCode => Geo.Iso2;
    public bool HasCountry => Geo.HasCountry;
    public string CountryLabel => CountryDisplay.Label(Geo);
    public IReadOnlyList<string>? RecentCountries { get; }
    /// <summary>The dialog closed to show the program's connections; the owner opens them.</summary>
    public bool ShowConnectionsRequested { get; private set; }

    private DateTime _lastAttentionTime = DateTime.MinValue;

    public void TriggerAttention()
    {
        ModalAttentionHelper.Trigger(this, OuterBorder, WindowScale, WindowGlow, ref _lastAttentionTime);
    }

    public EditRuleDialog(AppRule rule, GeoResult? geo = null, IReadOnlyList<string>? recentCountries = null)
    {
        AppPath = rule.AppPath;
        DisplayName = rule.DisplayName;
        InboundVerdict = rule.EffectiveInboundVerdict;
        OutboundVerdict = rule.EffectiveOutboundVerdict;
        Geo = geo ?? GeoResult.Unknown;
        RecentCountries = recentCountries;

        InitializeComponent();
        Icon = AppIconHelper.CreateShieldImageSource(64);
        GimboWallWindowChrome.Apply(this, 12);
        Title = Strings.T("WindowEditRule");

        AppNameLbl.Text = DisplayName;
        AppPathLbl.Text = GimboWall.Common.AppIdentity.ShowPath(AppPath);
        AppPathLbl.ToolTip = AppPathLbl.Text;

        CountryFlag.CountryCode = CountryCode ?? "";
        CountryFlag.HasCountry = HasCountry;
        CountryNameLbl.Text = CountryLabel;
        // No connection seen yet: say nothing rather than "unknown place" with a map icon.
        CountryBadge.Visibility = Geo.Kind == GeoKind.Unknown ? Visibility.Collapsed : Visibility.Visible;
        if (RecentCountries != null && RecentCountries.Count > 1)
        {
            var others = RecentCountries.Where(c => !string.Equals(c, CountryCode, StringComparison.OrdinalIgnoreCase)).ToList();
            CountryBadge.ToolTip = others.Count > 0
                ? $"{CountryLabel}\n{Strings.T("RecentCountries")}: {string.Join(", ", others)}"
                : CountryLabel;
        }
        else
        {
            CountryBadge.ToolTip = CountryLabel;
        }

        PopulateOptions();
        RefreshLanguage();
        ShowDetails(rule);
        Loaded += async (_, _) =>
        {
            UiScale.FitToWorkArea(this, ContentScroller);
            await ShowActivityAsync();
        };
    }

    private async Task ShowActivityAsync()
    {
        try
        {
            var path = AppPath;
            var now = DateTime.Now;
            var (days, total, blocked, last) = await Task.Run(() => LogStats.AppWeek(ConnectionLogReader.Refresh(), path, now));
            if (last == null)
            {
                ActivityChart.Visibility = Visibility.Collapsed;
                ActivityLbl.Text = Strings.T("RuleActivityNone");
                return;
            }
            ActivityChart.Buckets = days;
            ActivityChart.Visibility = Visibility.Visible;
            var culture = LogStats.UiCulture;
            var target = HostNames.Display(last.RemoteAddress);
            ActivityLbl.Text = Strings.T(total == 1 ? "RuleActivityWeekOne" : "RuleActivityWeekMany", total.ToString("N0", culture), blocked.ToString("N0", culture))
                + " · " + Strings.T("RuleActivityLast", target, LogStats.Ago(last.Timestamp, now));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"EditRuleDialog: {ex.Message}");
            ActivityChart.Visibility = Visibility.Collapsed;
            ActivityLbl.Text = "–";
        }
    }

    private void AllConnections_Click(object sender, RoutedEventArgs e)
    {
        ShowConnectionsRequested = true;
        DialogResult = false;
        Close();
    }

    private void ShowDetails(AppRule rule)
    {
        AddDetail("RuleCreated", rule.CreatedAt.ToLocalTime().ToString("g", LogStats.UiCulture));
        var publisher = AddDetail("RulePublisher", rule.LastKnownSigner is { } signer ? signer + " ✓" : Strings.T("PromptCheckingSignature"));
        if (rule.LastKnownSigner == null)
        {
            // The check hashes the whole file, so the dialog opens first.
            Loaded += async (_, _) =>
            {
                var sig = await Task.Run(() => AppIdentity.TryGetSignature(rule.AppPath));
                publisher.Text = sig is { Signed: true, Publisher: { Length: > 0 } name } ? name + " ✓"
                    : sig is { Signed: false } ? Strings.T("Unsigned") : "–";
                publisher.ToolTip = publisher.Text;
            };
        }
        if (rule.LastKnownVersion is { Length: > 0 } version) AddDetail("RuleVersion", version);
        if (rule.PackageFamilyName is { Length: > 0 } package) AddDetail("RulePackage", package);
        if (rule.ExpiresUtc is { } end)
            AddDetail("RuleTimedUntil", $"{end.ToLocalTime().ToString("g", LogStats.UiCulture)} · {AfterExpiryText(rule)}");
    }

    /// <summary>What a time-limited allow goes back to when it runs out.</summary>
    internal static string AfterExpiryText(AppRule rule)
    {
        if (rule is not { PreviousInboundVerdict: { } inbound, PreviousOutboundVerdict: { } outbound })
            return Strings.T("RuleAfterExpiryAsk");
        // Ask is a direction never decided: blocked until it asks.
        var key = (inbound == Verdict.Ask ? Verdict.Block : inbound, outbound == Verdict.Ask ? Verdict.Block : outbound) switch
        {
            (Verdict.Allow, Verdict.Allow) => "PresetBoth",
            (Verdict.Block, Verdict.Allow) => "DirectionOutboundOnly",
            (Verdict.Allow, Verdict.Block) => "DirectionInboundOnly",
            _ => "DirectionNone"
        };
        return Strings.T("RuleAfterExpiry", Strings.T(key));
    }

    private TextBlock AddDetail(string labelKey, string value)
    {
        var row = DetailsGrid.RowDefinitions.Count;
        DetailsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var label = new TextBlock { Text = Strings.T(labelKey), Margin = new Thickness(0, 1, 14, 1) };
        label.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        var text = new TextBlock { Text = value, ToolTip = value, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 1) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        Grid.SetRow(label, row);
        Grid.SetRow(text, row);
        Grid.SetColumn(text, 1);
        DetailsGrid.Children.Add(label);
        DetailsGrid.Children.Add(text);
        return text;
    }

    private void PopulateOptions()
    {
        IncomingBox.Items.Clear();
        IncomingBox.Items.Add(new ComboBoxItem { Content = Strings.T("Allow"), Tag = Verdict.Allow });
        IncomingBox.Items.Add(new ComboBoxItem { Content = Strings.T("Block"), Tag = Verdict.Block });

        OutgoingBox.Items.Clear();
        OutgoingBox.Items.Add(new ComboBoxItem { Content = Strings.T("Allow"), Tag = Verdict.Allow });
        OutgoingBox.Items.Add(new ComboBoxItem { Content = Strings.T("Block"), Tag = Verdict.Block });

        SelectVerdict(IncomingBox, InboundVerdict);
        SelectVerdict(OutgoingBox, OutboundVerdict);
    }

    private static void SelectVerdict(ComboBox box, Verdict verdict)
    {
        foreach (var item in box.Items)
        {
            if (item is ComboBoxItem cbi && cbi.Tag is Verdict v && v == verdict)
            {
                box.SelectedItem = cbi;
                return;
            }
        }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private void RefreshLanguage()
    {
        Title = $"Gimbo Wall · {Strings.T("EditRuleTitle")}";
        DialogTitleLbl.Text = Strings.T("EditRuleTitle");
        DialogSubtitleLbl.Text = Strings.T("EditRuleSubtitle");
        IncomingTitleLbl.Text = Strings.T("IncomingTraffic");
        IncomingDescLbl.Text = Strings.T("IncomingTrafficDesc");
        OutgoingTitleLbl.Text = Strings.T("OutgoingTraffic");
        OutgoingDescLbl.Text = Strings.T("OutgoingTrafficDesc");
        PresetClientBtn.Content = Strings.T("PresetClient");
        PresetBothBtn.Content = Strings.T("PresetBoth");
        PresetBlockBtn.Content = Strings.T("PresetBlock");
        DetailsTitleLbl.Text = Strings.T("RuleDetails");
        ActivityTitleLbl.Text = Strings.T("RuleActivity");
        AllConnectionsBtn.Content = Strings.T("LogShowAll");
        SaveBtn.Content = Strings.T("Save");
        CancelBtn.Content = Strings.T("Cancel");
    }

    private void PresetClient_Click(object sender, RoutedEventArgs e)
    {
        SelectVerdict(IncomingBox, Verdict.Block);
        SelectVerdict(OutgoingBox, Verdict.Allow);
    }

    private void PresetBoth_Click(object sender, RoutedEventArgs e)
    {
        SelectVerdict(IncomingBox, Verdict.Allow);
        SelectVerdict(OutgoingBox, Verdict.Allow);
    }

    private void PresetBlock_Click(object sender, RoutedEventArgs e)
    {
        SelectVerdict(IncomingBox, Verdict.Block);
        SelectVerdict(OutgoingBox, Verdict.Block);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (IncomingBox.SelectedItem is ComboBoxItem inItem && inItem.Tag is Verdict inV)
            InboundVerdict = inV;
        if (OutgoingBox.SelectedItem is ComboBoxItem outItem && outItem.Tag is Verdict outV)
            OutboundVerdict = outV;

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
