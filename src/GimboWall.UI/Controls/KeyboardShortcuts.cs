using System.Windows.Input;
using GimboWall.Common.I18n;

namespace GimboWall.UI.Controls;

public enum TitleBarShortcutAction
{
    None = 0,
    ToggleAbout,
    SelectFirewall,
    SelectTraffic,
    SelectConnections,
    SelectStatistics,
    OpenSettings,
    CheckOrApplyUpdate,
    OpenNotifications,
    ToggleWidget,
    ToggleMoreMenu,
    RestoreOrMinimizeWindow,
    MaximizeWindow,
    CloseWindow
}

/// <summary>Keyboard shortcut constants and key routing for the main window's title bar controls.</summary>
internal static class KeyboardShortcuts
{
    internal const string About = "F1";
    internal const string Firewall = "Ctrl+1";
    internal const string TrafficMonitor = "Ctrl+2";
    internal const string ConnectionsLog = "Ctrl+3";
    internal const string Statistics = "Ctrl+4";
    internal const string Settings = "Ctrl+5 / Ctrl+,";
    internal const string Update = "Alt+U";
    internal const string Notifications = "Alt+N";
    internal const string Widget = "Alt+W";
    internal const string More = "Alt+M";
    // Windows gestures, repeated only when the shell does not take them (a frameless window can miss Aero Snap).
    // Win+Down restores a maximized window and minimizes a normal one.
    internal const string Minimize = "Win+↓";
    internal const string Restore = "Win+↓";
    internal const string Maximize = "Win+↑";
    internal const string Close = "Alt+F4";

    /// <summary>The key names printed on a German keyboard, as in the menu of the rule list.</summary>
    internal static string Localized(string keys) => Strings.Current == Lang.De
        ? keys.Replace("Ctrl", "Strg", StringComparison.Ordinal).Replace("Del", "Entf", StringComparison.Ordinal)
        : keys;

    internal static TitleBarShortcutAction ResolveTitleBarAction(Key key, ModifierKeys modifiers) =>
        (modifiers, key) switch
        {
            (ModifierKeys.None, Key.F1) => TitleBarShortcutAction.ToggleAbout,
            (ModifierKeys.Alt, Key.M) => TitleBarShortcutAction.ToggleMoreMenu,
            (ModifierKeys.Alt, Key.N) => TitleBarShortcutAction.OpenNotifications,
            (ModifierKeys.Alt, Key.F4) => TitleBarShortcutAction.CloseWindow,
            (ModifierKeys.Alt, Key.U) => TitleBarShortcutAction.CheckOrApplyUpdate,
            (ModifierKeys.Alt, Key.W) => TitleBarShortcutAction.ToggleWidget,
            // Fallback: the key only arrives here when the shell did not consume it.
            (ModifierKeys.Windows, Key.Up) => TitleBarShortcutAction.MaximizeWindow,
            (ModifierKeys.Windows, Key.Down) => TitleBarShortcutAction.RestoreOrMinimizeWindow,
            (ModifierKeys.Control, Key.D1 or Key.NumPad1) => TitleBarShortcutAction.SelectFirewall,
            (ModifierKeys.Control, Key.D2 or Key.NumPad2 or Key.H) => TitleBarShortcutAction.SelectTraffic,
            (ModifierKeys.Control, Key.D3 or Key.NumPad3 or Key.L) => TitleBarShortcutAction.SelectConnections,
            (ModifierKeys.Control, Key.D4 or Key.NumPad4 or Key.I) => TitleBarShortcutAction.SelectStatistics,
            (ModifierKeys.Control, Key.D5 or Key.NumPad5 or Key.OemComma) => TitleBarShortcutAction.OpenSettings,
            _ => TitleBarShortcutAction.None
        };
}

