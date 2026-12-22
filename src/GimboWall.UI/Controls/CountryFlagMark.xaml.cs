using System.Windows;
using GimboWall.Common.Geo;

namespace GimboWall.UI.Controls;

public partial class CountryFlagMark : System.Windows.Controls.UserControl
{
    public CountryFlagMark()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public static readonly DependencyProperty CountryCodeProperty =
        DependencyProperty.Register(nameof(CountryCode), typeof(string), typeof(CountryFlagMark),
            new PropertyMetadata("", (d, _) => ((CountryFlagMark)d).Refresh()));

    public static readonly DependencyProperty HasCountryProperty =
        DependencyProperty.Register(nameof(HasCountry), typeof(bool), typeof(CountryFlagMark),
            new PropertyMetadata(false, (d, _) => ((CountryFlagMark)d).Refresh()));

    public static readonly DependencyProperty BadgeTextProperty =
        DependencyProperty.Register(nameof(BadgeText), typeof(string), typeof(CountryFlagMark),
            new PropertyMetadata("", (d, _) => ((CountryFlagMark)d).RefreshBadge()));

    public static readonly DependencyProperty IsFilterActiveProperty =
        DependencyProperty.Register(nameof(IsFilterActive), typeof(bool), typeof(CountryFlagMark),
            new PropertyMetadata(false, (d, _) => ((CountryFlagMark)d).RefreshFilterActive()));

    public string CountryCode
    {
        get => (string)GetValue(CountryCodeProperty);
        set => SetValue(CountryCodeProperty, value);
    }

    public bool HasCountry
    {
        get => (bool)GetValue(HasCountryProperty);
        set => SetValue(HasCountryProperty, value);
    }

    public string BadgeText
    {
        get => (string)GetValue(BadgeTextProperty);
        set => SetValue(BadgeTextProperty, value);
    }

    public bool IsFilterActive
    {
        get => (bool)GetValue(IsFilterActiveProperty);
        set => SetValue(IsFilterActiveProperty, value);
    }

    public void Apply(GeoResult result)
    {
        HasCountry = result.HasCountry;
        CountryCode = result.HasCountry ? result.Iso2 ?? "" : "";
        ToolTip = CountryDisplay.Label(result);
        Refresh();
    }

    private void RefreshBadge()
    {
        if (CountBadgeBorder == null || CountBadgeText == null) return;
        if (!string.IsNullOrEmpty(BadgeText))
        {
            CountBadgeText.Text = BadgeText;
            CountBadgeBorder.Visibility = Visibility.Visible;
        }
        else
        {
            CountBadgeBorder.Visibility = Visibility.Collapsed;
        }
    }

    private void RefreshFilterActive()
    {
        if (ActiveFilterRing != null)
        {
            ActiveFilterRing.Visibility = IsFilterActive ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void Refresh()
    {
        RefreshBadge();
        RefreshFilterActive();
        if (FlagImage == null || UnknownFlagBorder == null || CodeFlagBorder == null) return;
        var src = HasCountry ? FlagPainter.Create(CountryCode) : null;
        var code = src == null && HasCountry && CountryCode?.Trim() is { Length: 2 } c && char.IsAsciiLetter(c[0]) && char.IsAsciiLetter(c[1])
            ? c.ToUpperInvariant() : null;
        FlagImage.Source = src;
        FlagImage.Visibility = src != null ? Visibility.Visible : Visibility.Collapsed;
        CodeFlagText.Text = code ?? "";
        CodeFlagBorder.Visibility = code != null ? Visibility.Visible : Visibility.Collapsed;
        UnknownFlagBorder.Visibility = src == null && code == null ? Visibility.Visible : Visibility.Collapsed;
    }
}
