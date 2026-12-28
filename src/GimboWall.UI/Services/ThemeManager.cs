using WApp = System.Windows.Application;
using GimboWall.Common.Settings;

namespace GimboWall.UI.Services;

public static class ThemeManager
{
    public record Palette(
        string Bg,
        string Card,
        string CardSecondary,
        string SelectionBg,
        string Border,
        string BorderLight,
        string Text,
        string SubText,
        string Accent,
        string AccentGlow,
        string AccentFg,
        string GridAlt,
        string HeaderBg,
        string BadgeAllowBg,
        string BadgeAllowFg,
        string BadgeBlockBg,
        string BadgeBlockFg,
        string BadgeWarnBg,
        string BadgeWarnFg,
        string SearchBg,
        string InputBg,
        string SwitchActive,
        string SwitchTrack);

    private static readonly Dictionary<AppTheme, Palette> Palettes = new()
    {
        [AppTheme.GimboWall] = new(
            Bg: "#0B0E14",
            Card: "#141822",
            CardSecondary: "#1A202D",
            SelectionBg: "#211F3A",
            Border: "#242F41",
            BorderLight: "#34425A",
            Text: "#EEF2F6",
            SubText: "#94A0B4",
            Accent: "#807CFC",
            AccentGlow: "#33807CFC",
            AccentFg: "#0B0E14",
            GridAlt: "#10141C",
            HeaderBg: "#181E2B",
            BadgeAllowBg: "#0D2A22",
            BadgeAllowFg: "#00F5A0",
            BadgeBlockBg: "#38141D",
            BadgeBlockFg: "#FF4D6D",
            BadgeWarnBg: "#3D2611",
            BadgeWarnFg: "#FB923C",
            SearchBg: "#101520",
            InputBg: "#101520",
            SwitchActive: "#807CFC",
            SwitchTrack: "#242F41"),

        [AppTheme.Gray] = new(
            Bg: "#121214",
            Card: "#1A1A1E",
            CardSecondary: "#222228",
            SelectionBg: "#282834",
            Border: "#2E2E38",
            BorderLight: "#424250",
            Text: "#EDEDF0",
            SubText: "#9E9EA8",
            Accent: "#6366F1",
            AccentGlow: "#336366F1",
            AccentFg: "#FFFFFF",
            GridAlt: "#161619",
            HeaderBg: "#222229",
            BadgeAllowBg: "#132D21",
            BadgeAllowFg: "#34D399",
            BadgeBlockBg: "#37171C",
            BadgeBlockFg: "#F87171",
            BadgeWarnBg: "#3D2A12",
            BadgeWarnFg: "#FB923C",
            SearchBg: "#16161A",
            InputBg: "#16161A",
            SwitchActive: "#6366F1",
            SwitchTrack: "#2E2E38"),

        // Light Theme: muted slate, no pure white, firm edges
        [AppTheme.Light] = new(
            Bg: "#DFE4EB",
            Card: "#EEF1F5",
            CardSecondary: "#E4E9EF",
            SelectionBg: "#D9D7F5",
            Border: "#C3CCD8",
            BorderLight: "#A9B4C3",
            Text: "#0B1220",
            SubText: "#3E4A5C",
            Accent: "#4A45C4",
            AccentGlow: "#2A4A45C4",
            AccentFg: "#FFFFFF",
            GridAlt: "#E7EBF1",
            HeaderBg: "#DCE2EA",
            BadgeAllowBg: "#C9EDD6",
            BadgeAllowFg: "#0F6B33",
            BadgeBlockBg: "#F6CFCF",
            BadgeBlockFg: "#9B1717",
            BadgeWarnBg: "#F8DDBE",
            BadgeWarnFg: "#A33A0A",
            SearchBg: "#F6F7F9",
            InputBg: "#F6F7F9",
            SwitchActive: "#4A45C4",
            SwitchTrack: "#A9B4C3"),

        // Second light theme in linen and brown, the shades of the other Gimbo apps; states as in Light
        [AppTheme.Warm] = new(
            Bg: "#F5ECDF",
            Card: "#FFFCF6",
            CardSecondary: "#F7EEE1",
            SelectionBg: "#F0DFC6",
            Border: "#E8D9C3",
            BorderLight: "#D6C2A5",
            Text: "#2C2219",
            SubText: "#5A4A3A",
            Accent: "#7A4E2D",
            AccentGlow: "#33A67B4D",
            AccentFg: "#FFF9F1",
            GridAlt: "#FAF3E9",
            HeaderBg: "#F3E7D5",
            BadgeAllowBg: "#C9EDD6",
            BadgeAllowFg: "#0F6B33",
            BadgeBlockBg: "#F6CFCF",
            BadgeBlockFg: "#9B1717",
            BadgeWarnBg: "#F8DDBE",
            BadgeWarnFg: "#A33A0A",
            SearchBg: "#FAF3E9",
            InputBg: "#FAF3E9",
            SwitchActive: "#7A4E2D",
            SwitchTrack: "#CBB593"),
    };

    public static void Apply(AppTheme theme)
    {
        var p = Palettes[theme];
        var res = WApp.Current.Resources;
        void Set(string k, string hex)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)!;
            if (res.Contains(k) && res[k] is System.Windows.Media.SolidColorBrush existing && !existing.IsFrozen)
            {
                existing.Color = color;
            }
            else
            {
                res[k] = new System.Windows.Media.SolidColorBrush(color);
            }
        }
        Set("BgBrush", p.Bg);
        Set("CardBrush", p.Card);
        Set("CardSecondaryBrush", p.CardSecondary);
        Set("SelectionBgBrush", p.SelectionBg);
        Set("BorderBrush", p.Border);
        Set("BorderLightBrush", p.BorderLight);
        Set("TextBrush", p.Text);
        Set("SubTextBrush", p.SubText);
        Set("AccentBrush", p.Accent);
        Set("AccentGlowBrush", p.AccentGlow);
        Set("AccentFgBrush", p.AccentFg);
        Set("GridAltBrush", p.GridAlt);
        Set("HeaderBgBrush", p.HeaderBg);
        Set("BadgeAllowBgBrush", p.BadgeAllowBg);
        Set("BadgeAllowFgBrush", p.BadgeAllowFg);
        Set("BadgeBlockBgBrush", p.BadgeBlockBg);
        Set("BadgeBlockFgBrush", p.BadgeBlockFg);
        Set("BadgeWarnBgBrush", p.BadgeWarnBg);
        Set("BadgeWarnFgBrush", p.BadgeWarnFg);
        Set("SearchBgBrush", p.SearchBg);
        Set("InputBgBrush", p.InputBg);
        Set("SwitchActiveBrush", p.SwitchActive);
        Set("SwitchTrackBrush", p.SwitchTrack);
        if (WApp.Current.MainWindow != null) WApp.Current.MainWindow.Background = (System.Windows.Media.Brush)res["BgBrush"];
        Applied?.Invoke();
    }

    /// <summary>After a theme change: for things drawn once with its colors, such as the taskbar badge.</summary>
    public static event Action? Applied;

    public static Palette Get(AppTheme t) => Palettes[t];
}
