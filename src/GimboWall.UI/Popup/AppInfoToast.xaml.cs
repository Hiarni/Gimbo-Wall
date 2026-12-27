using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using GimboWall.Common.I18n;
using GimboWall.UI.Converters;
using GimboWall.UI.Services;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using Path = System.IO.Path;
using WpfPath = System.Windows.Shapes.Path;

namespace GimboWall.UI.Popup;

public enum ToastBadgeType
{
    Info,
    Success,
    Warning,
    Danger
}

public partial class AppInfoToast : Window
{
    private const int MaxVisibleCards = 2;

    internal static AppInfoToast? _activeWindow;
    private static readonly PathToIconConverter IconConv = new();

    private sealed class ToastCardEntry
    {
        public required string Title { get; set; }
        public required string Message { get; set; }
        public string? AppPath { get; set; }
        public ToastBadgeType BadgeType { get; set; }
        /// <summary>About the connection itself: ONLINE/OFFLINE with the Wi-Fi sign.</summary>
        public bool Internet { get; set; }
        /// <summary>A warning reported nowhere else: it stays when a prompt opens.</summary>
        public bool Urgent { get; set; }
        public required Border CardRoot { get; init; }
        public required Border CardBadgeBorder { get; init; }
        public required TextBlock CardBadgeLbl { get; init; }
        public required TextBlock CardTitleLbl { get; init; }
        public required Grid IconHost { get; init; }
        public required Border HeadTint { get; init; }
        public required StackPanel HeadExtras { get; init; }
        public required TextBlock DescLbl { get; init; }
        public required StackPanel ActionsPanel { get; init; }
        public required Border PathBox { get; init; }
        public required TextBlock PathLbl { get; init; }
        public required Button CopyPathBtn { get; init; }
    }

    private readonly List<ToastCardEntry> _items = new();
    private readonly DispatcherTimer _autoCloseTimer;

    public AppInfoToast()
    {
        InitializeComponent();
        Title = Strings.T("WindowNotification");

        SourceInitialized += (_, _) => PopupWindowHelper.ApplyNoActivateChrome(this);
        Loaded += (_, _) => RecalculateLayoutAndPosition();

        TopBar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
        };

        CloseBtn.ToolTip = Strings.T("Close");
        AutomationProperties.SetName(CloseBtn, Strings.T("Close"));
        SettingsBtn.ToolTip = Strings.T("Settings");
        AutomationProperties.SetName(SettingsBtn, Strings.T("Settings"));

        _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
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
    }

    public void AddOrUpdateItem(string title, string message, string? appPath, ToastBadgeType badgeType, bool internet, bool urgent = false)
    {
        var normalizedTitle = string.IsNullOrWhiteSpace(title) ? Strings.T("AppInfoMonitor") : title;

        // If an item for the same app and title is already in the stack, update it in place
        var existing = !string.IsNullOrWhiteSpace(appPath)
            ? _items.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(x.AppPath) &&
                string.Equals(x.AppPath, appPath, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.Title, normalizedTitle, StringComparison.OrdinalIgnoreCase))
            : _items.FirstOrDefault(x =>
                string.IsNullOrWhiteSpace(x.AppPath) &&
                string.Equals(x.Title, normalizedTitle, StringComparison.OrdinalIgnoreCase));

        var entry = existing;
        if (existing != null)
        {
            existing.Title = normalizedTitle;
            existing.Message = message;
            existing.AppPath = appPath;
            existing.BadgeType = badgeType;
            existing.Internet = internet;
            PopulateCardEntry(existing);
        }
        else
        {
            entry = CreateCardEntry(normalizedTitle, message, appPath, badgeType, internet);
            _items.Add(entry);
            CardsContainer.Children.Add(entry.CardRoot);
            PopupWindowHelper.FadeIn(entry.CardRoot);
        }

        entry!.Urgent |= urgent;

        // Reset countdown timer so user has full time to read newly arrived notification; not under a resting pointer,
        // whose MouseLeave starts it again.
        _autoCloseTimer.Stop();
        if (!IsMouseOver) _autoCloseTimer.Start();

        UpdateStackChrome();
        RecalculateLayoutAndPosition();
        // Past two notices the newest sits below the fold and closed unseen. Not under the pointer, where cards must not move.
        if (!IsMouseOver) entry.CardRoot.BringIntoView();
    }

    private ToastCardEntry CreateCardEntry(string title, string message, string? appPath, ToastBadgeType badgeType, bool internet)
    {
        // No chrome of its own: the window is the surface (see UpdateStackChrome).
        var cardRoot = new Border
        {
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        cardRoot.SetResourceReference(Border.BorderBrushProperty, "BorderLightBrush");

        var outerGrid = new Grid();
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        outerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Card header: badge, title and dismiss; a lone notice also carries the settings button here.
        var cardHeaderRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        cardHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cardHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cardHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cardBadgeBorder = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 1.5, 6, 1.5),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var cardBadgeLbl = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        cardBadgeBorder.Child = cardBadgeLbl;
        Grid.SetColumn(cardBadgeBorder, 0);
        cardHeaderRow.Children.Add(cardBadgeBorder);

        var cardTitleLbl = new TextBlock
        {
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        cardTitleLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        Grid.SetColumn(cardTitleLbl, 1);
        cardHeaderRow.Children.Add(cardTitleLbl);

        var cardDismissBtn = new Button
        {
            Style = (Style)FindResource("ToastHeaderBtn"),
            Width = 22,
            Height = 22,
            ToolTip = Strings.T("Close")
        };
        AutomationProperties.SetName(cardDismissBtn, Strings.T("Close"));
        var dismissPath = new WpfPath
        {
            Data = Geometry.Parse("M 1 1 L 9 9 M 9 1 L 1 9"),
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 8.5,
            Height = 8.5,
            Stretch = Stretch.Uniform
        };
        dismissPath.SetResourceReference(Shape.StrokeProperty, "SubTextBrush");
        cardDismissBtn.Content = dismissPath;
        var headExtras = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var cardTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        cardTools.Children.Add(headExtras);
        cardTools.Children.Add(cardDismissBtn);
        Grid.SetColumn(cardTools, 2);
        cardHeaderRow.Children.Add(cardTools);

        // Head band like the prompt card: tinted by the kind of notice, fading into the card.
        var head = new Grid();
        var headTint = new Border { Style = (Style)FindResource("PopupHeadTint") };
        head.Children.Add(headTint);
        var headStack = new StackPanel { Margin = new Thickness(16, 12, 10, 14) };
        head.Children.Add(headStack);
        headStack.Children.Add(cardHeaderRow);
        outerGrid.Children.Add(head);

        // Main card body: icon, message and quiet tools like the prompt card; the path goes into the check box.
        var bodyGrid = new Grid();
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bodyGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var iconHost = new Grid
        {
            Width = 48,
            Height = 48,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 0)
        };
        bodyGrid.Children.Add(iconHost);

        var descLbl = new TextBlock
        {
            FontSize = 13,
            FontWeight = FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        descLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        Grid.SetColumn(descLbl, 1);
        bodyGrid.Children.Add(descLbl);

        var actionsStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 0)
        };
        var searchBtn = CreateActionIconButton(
            "M6,1.2 C3.4,1.2 1.2,3.4 1.2,6 C1.2,8.6 3.4,10.8 6,10.8 C7.1,10.8 8.1,10.4 8.9,9.8 L11.1,12 L12,11.1 L9.8,8.9 C10.4,8.1 10.8,7.1 10.8,6 C10.8,3.4 8.6,1.2 6,1.2 Z M6,2.6 A3.4,3.4 0 1 0 6,9.4 A3.4,3.4 0 1 0 6,2.6 Z",
            Strings.T("SearchOnline"));
        var copyPathBtn = CreateActionIconButton(
            "M4.2,3.4 H9.6 V9.2 H4.2 Z M6.2,1.6 H11.6 V7.4 H10.2 V3 H6.2 Z",
            Strings.T("CopyPath"));
        var openFolderBtn = CreateActionIconButton(
            "M1,3 L1,10 L11,10 L11,5 L6.2,5 L5.2,3 Z",
            Strings.T("OpenFolder"));
        actionsStack.Children.Add(searchBtn);
        actionsStack.Children.Add(copyPathBtn);
        actionsStack.Children.Add(openFolderBtn);
        Grid.SetColumn(actionsStack, 2);
        bodyGrid.Children.Add(actionsStack);

        var pathBox = new Border { Style = (Style)FindResource("PopupCheckPanel"), Margin = new Thickness(16, 0, 16, 14) };
        var pathRow = new Grid();
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathRow.Children.Add(new WpfPath
        {
            Style = (Style)FindResource("PopupStateIcon"),
            Data = (Geometry)FindResource("FolderGeo")
        });
        var pathLbl = new TextBlock
        {
            Style = (Style)FindResource("PopupCheckText"),
            FontSize = 10.5,
            Margin = new Thickness(0, 1, 0, 0)
        };
        pathLbl.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        Grid.SetColumn(pathLbl, 1);
        pathRow.Children.Add(pathLbl);
        pathBox.Child = pathRow;
        Grid.SetRow(pathBox, 1);
        outerGrid.Children.Add(pathBox);

        headStack.Children.Add(bodyGrid);
        cardRoot.Child = outerGrid;

        var entry = new ToastCardEntry
        {
            Title = title,
            Message = message,
            AppPath = appPath,
            BadgeType = badgeType,
            Internet = internet,
            CardRoot = cardRoot,
            CardBadgeBorder = cardBadgeBorder,
            CardBadgeLbl = cardBadgeLbl,
            CardTitleLbl = cardTitleLbl,
            IconHost = iconHost,
            HeadTint = headTint,
            HeadExtras = headExtras,
            DescLbl = descLbl,
            ActionsPanel = actionsStack,
            PathBox = pathBox,
            PathLbl = pathLbl,
            CopyPathBtn = copyPathBtn
        };

        cardDismissBtn.Click += (_, e) =>
        {
            e.Handled = true;
            RemoveCardEntry(entry);
        };
        searchBtn.Click += (_, e) =>
        {
            e.Handled = true;
            SearchProcess(entry.AppPath);
        };
        copyPathBtn.Click += (_, e) =>
        {
            e.Handled = true;
            CopyProcessPath(entry);
        };
        openFolderBtn.Click += (_, e) =>
        {
            e.Handled = true;
            _ = ShellFolderHelper.RevealAsync(entry.AppPath);
        };
        cardRoot.MouseLeftButtonDown += OnBodyClick;

        PopulateCardEntry(entry);
        return entry;
    }

    private Button CreateActionIconButton(string pathData, string tooltip)
    {
        var btn = new Button
        {
            Style = (Style)FindResource("PopupGhostButton"),
            ToolTip = tooltip
        };
        AutomationProperties.SetName(btn, tooltip);
        var path = new WpfPath
        {
            Data = Geometry.Parse(pathData),
            Stretch = Stretch.Uniform,
            Width = 11,
            Height = 11
        };
        path.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding(nameof(Button.Foreground)) { Source = btn });
        btn.Content = path;
        return btn;
    }

    private void PopulateCardEntry(ToastCardEntry entry)
    {
        entry.CardTitleLbl.Text = entry.Title;
        ApplyBadgeToElements(entry.CardBadgeBorder, entry.CardBadgeLbl, entry.BadgeType, entry.Internet);
        PopulateIconHost(entry.IconHost, entry.AppPath, entry.BadgeType, entry.Internet);
        FormatDescriptionText(entry.DescLbl, entry.Message);

        var hasPath = !string.IsNullOrWhiteSpace(entry.AppPath);
        entry.ActionsPanel.Visibility = entry.PathBox.Visibility = hasPath ? Visibility.Visible : Visibility.Collapsed;
        entry.HeadTint.SetResourceReference(Border.BackgroundProperty, AccentFor(entry.BadgeType));
        if (hasPath)
        {
            entry.PathLbl.Text = GimboWall.Common.AppIdentity.ShowPath(entry.AppPath!);
            entry.CopyPathBtn.ToolTip = Strings.T("CopyPath");
        }
    }

    private void FormatDescriptionText(TextBlock descLbl, string message)
    {
        descLbl.Inlines.Clear();
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        var textBrush = (Brush)FindResource("TextBrush");
        var subTextBrush = (Brush)FindResource("SubTextBrush");

        var splitIdx = NameEnd(message);
        if (splitIdx > 0)
        {
            descLbl.Inlines.Add(new Bold(new Run(message[..splitIdx])) { Foreground = textBrush });
            descLbl.Inlines.Add(new Run(message[splitIdx..]) { Foreground = subTextBrush });
        }
        else
        {
            descLbl.Text = message;
        }
    }

    /// <summary>Where the program's name at the start of a message ends, -1 if it cannot be told.</summary>
    internal static int NameEnd(string message)
    {
        // Match either "App: details" (German) or "App version changed..." / "App executable changed." (English).
        var colon = message.IndexOf(':');
        // "Git is no longer signed by ACME (now: Unsigned)": that colon ends no name.
        if (colon is > 0 and < 45 && !message[..colon].Contains('(')) return colon + 1;
        foreach (var marker in new[] { " version changed", " executable changed" })
            if (message.IndexOf(marker, StringComparison.OrdinalIgnoreCase) is > 0 and var at) return at;
        return -1;
    }

    private void RemoveCardEntry(ToastCardEntry entry)
    {
        _items.Remove(entry);
        CardsContainer.Children.Remove(entry.CardRoot);

        if (_items.Count == 0)
        {
            _autoCloseTimer.Stop();
            CloseToast();
            return;
        }

        UpdateStackChrome();
        RecalculateLayoutAndPosition();
    }

    private void UpdateStackChrome()
    {
        int count = _items.Count;
        if (count == 0) return;

        var alone = count == 1;
        foreach (var item in _items)
        {
            // Alone the notice is the whole window: its tint follows the rounded corners (all four without a path box).
            // In a stack a line on top splits it from the notice above.
            item.CardRoot.BorderThickness = alone ? new Thickness(0) : new Thickness(0, 1, 0, 0);
            item.HeadTint.CornerRadius = !alone ? new CornerRadius(0)
                : item.PathBox.Visibility == Visibility.Visible ? new CornerRadius(11, 11, 0, 0) : new CornerRadius(11);
        }
        TopBar.Visibility = alone ? Visibility.Collapsed : Visibility.Visible;

        System.Windows.Controls.Panel home = alone ? _items[0].HeadExtras : TopTools;
        if (SettingsBtn.Parent != home)
        {
            (SettingsBtn.Parent as System.Windows.Controls.Panel)?.Children.Remove(SettingsBtn);
            home.Children.Insert(0, SettingsBtn);
        }

        if (alone) return;
        bool sameTitle = _items.All(x => string.Equals(x.Title, _items[0].Title, StringComparison.OrdinalIgnoreCase));
        TitleLbl.Text = sameTitle ? _items[0].Title : Strings.T("AppInfoMonitor");
        CountBadgeLbl.Text = count.ToString();
    }

    public void RecalculateLayoutAndPosition()
    {
        if (_items.Count <= MaxVisibleCards)
        {
            CardsScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            CardsScrollViewer.MaxHeight = double.PositiveInfinity;
            CardsScrollViewer.Padding = new Thickness(0);
        }
        else
        {
            CardsScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            CardsScrollViewer.Padding = new Thickness(0, 0, 4, 0);

            double availW = CardsScrollViewer.ActualWidth > 10 ? CardsScrollViewer.ActualWidth - 18 : 380;
            double visibleHeight = 0;
            for (int i = 0; i < MaxVisibleCards && i < _items.Count; i++)
            {
                _items[i].CardRoot.Measure(new System.Windows.Size(availW, double.PositiveInfinity));
                visibleHeight += _items[i].CardRoot.DesiredSize.Height;
            }
            CardsScrollViewer.MaxHeight = visibleHeight > 60 ? visibleHeight : 230;
        }

        SizeToContent = SizeToContent.Height;
        UpdateLayout();
        UiScale.FitToWorkArea(this, CardsScrollViewer);
        PopupWindowHelper.PositionWindow(this, App.Settings.NotificationPosition, App.Settings.NotificationMonitor);
    }

    private static void ApplyBadgeToElements(Border badgeBorder, TextBlock badgeLbl, ToastBadgeType type, bool internet)
    {
        badgeLbl.Text = BadgeTextFor(type, internet);
        switch (type)
        {
            case ToastBadgeType.Success:
                badgeBorder.SetResourceReference(Border.BackgroundProperty, "BadgeAllowBgBrush");
                badgeBorder.SetResourceReference(Border.BorderBrushProperty, "BadgeAllowFgBrush");
                badgeLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeAllowFgBrush");
                break;
            case ToastBadgeType.Danger:
                badgeBorder.SetResourceReference(Border.BackgroundProperty, "BadgeBlockBgBrush");
                badgeBorder.SetResourceReference(Border.BorderBrushProperty, "BadgeBlockFgBrush");
                badgeLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeBlockFgBrush");
                break;
            case ToastBadgeType.Warning:
                badgeBorder.SetResourceReference(Border.BackgroundProperty, "BadgeWarnBgBrush");
                badgeBorder.SetResourceReference(Border.BorderBrushProperty, "BadgeWarnFgBrush");
                badgeLbl.SetResourceReference(TextBlock.ForegroundProperty, "BadgeWarnFgBrush");
                break;
            case ToastBadgeType.Info:
            default:
                badgeBorder.SetResourceReference(Border.BackgroundProperty, "SelectionBgBrush");
                badgeBorder.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                badgeLbl.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                break;
        }
    }

    internal static string BadgeTextFor(ToastBadgeType type, bool internet) => type switch
    {
        ToastBadgeType.Success => internet ? "ONLINE" : Strings.Current == Lang.De ? "AKTIV" : "ACTIVE",
        ToastBadgeType.Danger => internet ? "OFFLINE" : Strings.Current == Lang.De ? "WARNUNG" : "WARNING",
        ToastBadgeType.Warning => Strings.Current == Lang.De ? "HINWEIS" : "WARN",
        _ => "INFO"
    };

    private static string AccentFor(ToastBadgeType type) => type switch
    {
        ToastBadgeType.Success => "BadgeAllowFgBrush",
        ToastBadgeType.Danger => "BadgeBlockFgBrush",
        ToastBadgeType.Warning => "BadgeWarnFgBrush",
        _ => "AccentBrush"
    };

    private const string WifiSign = "M 12,19 L 12,19.01 M 8.5,15.5 C 10.5,13.8 13.5,13.8 15.5,15.5 M 5.5,12 C 9.2,8.5 14.8,8.5 18.5,12 M 2.5,8.5 C 8,3.5 16,3.5 21.5,8.5";
    private const string ShieldSign = "M 12,2 L 4,5 L 4,11 C 4,16.5 7.5,21.3 12,22.5 C 16.5,21.3 20,16.5 20,11 L 20,5 Z";

    private static void PopulateIconHost(Grid iconHost, string? appPath, ToastBadgeType type, bool internet)
    {
        iconHost.Children.Clear();
        // Round bubble in the colour of the notice, like the head band.
        var bubble = new Border { CornerRadius = new CornerRadius(24) };
        bubble.SetResourceReference(Border.BackgroundProperty, type switch
        {
            ToastBadgeType.Success => "BadgeAllowBgBrush",
            ToastBadgeType.Danger => "BadgeBlockBgBrush",
            ToastBadgeType.Warning => "BadgeWarnBgBrush",
            _ => "SelectionBgBrush"
        });
        iconHost.Children.Add(bubble);

        if (!string.IsNullOrWhiteSpace(appPath))
        {
            var icon = IconConv.Convert(appPath, typeof(ImageSource), null!, null!) as ImageSource;
            if (icon != null)
            {
                var img = new Image
                {
                    Width = 30,
                    Height = 30,
                    Source = icon
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                iconHost.Children.Add(img);
                return;
            }
        }

        WpfPath vectorIcon;
        switch (type)
        {
            case ToastBadgeType.Danger:
                vectorIcon = new WpfPath
                {
                    Data = Geometry.Parse(internet ? WifiSign + " M 3,3 L 21,21" : ShieldSign + " M 12,7 L 12,13 M 12,16 L 12,17"),
                    StrokeThickness = 1.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 24,
                    Height = 24,
                    Fill = System.Windows.Media.Brushes.Transparent
                };
                vectorIcon.SetResourceReference(Shape.StrokeProperty, "BadgeBlockFgBrush");
                break;
            case ToastBadgeType.Success:
                vectorIcon = new WpfPath
                {
                    Data = Geometry.Parse(internet ? WifiSign : ShieldSign + " M 8.5,12 L 11,14.5 L 15.5,9.5"),
                    StrokeThickness = 1.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 24,
                    Height = 24,
                    Fill = System.Windows.Media.Brushes.Transparent
                };
                vectorIcon.SetResourceReference(Shape.StrokeProperty, "BadgeAllowFgBrush");
                break;
            case ToastBadgeType.Warning:
                vectorIcon = new WpfPath
                {
                    Data = Geometry.Parse(ShieldSign + " M 12,7 L 12,13 M 12,16 L 12,17"),
                    StrokeThickness = 1.4,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 24,
                    Height = 24,
                    Fill = System.Windows.Media.Brushes.Transparent
                };
                vectorIcon.SetResourceReference(Shape.StrokeProperty, "BadgeWarnFgBrush");
                break;
            default:
                vectorIcon = new WpfPath
                {
                    Data = Geometry.Parse("M 12 2 C 6.48 2 2 6.48 2 12 C 2 17.52 6.48 22 12 22 C 17.52 22 22 17.52 22 12 C 22 6.48 17.52 2 12 2 Z M 12 7 A 1.25 1.25 0 1 1 12 9.5 A 1.25 1.25 0 1 1 12 7 Z M 11 11 L 13 11 L 13 17 L 11 17 Z"),
                    Stretch = Stretch.Uniform,
                    Width = 24,
                    Height = 24
                };
                vectorIcon.SetResourceReference(Shape.FillProperty, "AccentBrush");
                break;
        }

        iconHost.Children.Add(vectorIcon);
    }

    public static void ShowToast(string title, string message, string? appPath = null, ToastBadgeType badgeType = ToastBadgeType.Info, bool internet = false, bool bypassPause = false)
    {
        if (Common.Settings.AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings, bypassPause))
            return;

        var app = System.Windows.Application.Current;
        if (app == null) return;

        app.Dispatcher.BeginInvoke(() =>
        {
            if (Common.Settings.AppSettings.ShouldSuppressRegularFloatingAlert(App.Settings, bypassPause))
                return;
            // It would cover a prompt card's name while its allow buttons work (the cover check skips own windows); the entry stays in the list.
            // Urgent ones (a failed restore, no tray) are reported nowhere else and still show.
            if (!bypassPause && PopupWindowHelper.HasOpenPermissionPopup()) return;
            // IsLoaded is still false right after Show, so only the reference decides.
            if (_activeWindow == null)
            {
                _activeWindow = new AppInfoToast();
                _activeWindow.Closed += (sender, _) =>
                {
                    if (ReferenceEquals(_activeWindow, sender))
                        _activeWindow = null;
                };
                _activeWindow.AddOrUpdateItem(title, message, appPath, badgeType, internet, bypassPause);
                _activeWindow.Show();
            }
            else
            {
                _activeWindow.AddOrUpdateItem(title, message, appPath, badgeType, internet, bypassPause);
            }
        });
    }

    /// <param name="keepUrgent">For a prompt that opens: urgent warnings stay, moved next to it.</param>
    public static void CloseAll(bool keepUrgent = false)
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;
        app.Dispatcher.BeginInvoke(() =>
        {
            if (keepUrgent) _activeWindow?.CloseUnlessUrgent();
            else _activeWindow?.CloseToast();
        });
    }

    /// <summary>The prompt stack grew or moved: an urgent warning beside it makes room.</summary>
    internal static void MakeRoomForPrompts()
    {
        if (_activeWindow is { IsVisible: true } toast && toast.CheckAccess()) toast.RecalculateLayoutAndPosition();
    }

    internal void CloseUnlessUrgent()
    {
        if (!_items.Any(i => i.Urgent))
        {
            CloseToast();
            return;
        }
        foreach (var item in _items.Where(i => !i.Urgent).ToList()) RemoveCardEntry(item);
        RecalculateLayoutAndPosition();
    }

    private void OnBodyClick(object sender, MouseButtonEventArgs e)
    {
        if (FindParent<Button>(e.OriginalSource as DependencyObject) != null) return;
        _autoCloseTimer.Stop();
        CloseToast();
        OpenNotifications();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        CloseToast();
        if (System.Windows.Application.Current.MainWindow is MainWindow mw)
        {
            mw.Dispatcher.Invoke(() => mw.OpenSettings());
        }
    }

    private static void SearchProcess(string? appPath)
    {
        if (string.IsNullOrWhiteSpace(appPath)) return;
        ShellOpen.Url("https://www.google.com/search?q=" + Uri.EscapeDataString($"{Path.GetFileName(appPath)} process"));
    }

    private static void CopyProcessPath(ToastCardEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.AppPath)) return;
        try
        {
            System.Windows.Clipboard.SetText(entry.AppPath);
            entry.CopyPathBtn.ToolTip = Strings.T("CopiedToClipboard");
        }
        catch { }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        CloseToast();
    }

    private void CloseToast()
    {
        if (_activeWindow == this)
        {
            _activeWindow = null;
        }
        try { Close(); } catch { }
    }

    private static void OpenNotifications()
    {
        if (System.Windows.Application.Current.MainWindow is not MainWindow mw) return;
        mw.ShowNotifications();
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T target) return target;
            // A click on bold text reports the Run, which is not a Visual.
            child = child is Visual ? VisualTreeHelper.GetParent(child) : LogicalTreeHelper.GetParent(child);
        }
        return null;
    }
}
