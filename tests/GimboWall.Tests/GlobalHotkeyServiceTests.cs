using System.Windows.Input;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class GlobalHotkeyServiceTests
{
    [Fact]
    public void TheDefaultGlobalHotkeyIsAltShiftW()
    {
        Assert.Equal("Alt+Shift+W", new AppSettings().GlobalHotkey);
    }

    [Fact]
    public void TheDefaultWidgetHotkeyIsAltShiftF2()
    {
        Assert.Equal("Alt+Shift+F2", new AppSettings().WidgetHotkey);
    }

    [Fact]
    public void HotkeyIdsAreDistinct()
    {
        Assert.NotEqual(GlobalHotkeyService.MainHotkeyId, GlobalHotkeyService.WidgetHotkeyId);
    }

    [Fact]
    public void TheDefaultWidgetHotkeyParsesIntoF2()
    {
        Assert.True(GlobalHotkeyService.TryParseHotkey(new AppSettings().WidgetHotkey, out var modifiers, out var vk));
        Assert.NotEqual(0u, modifiers);
        Assert.Equal(0x71u, vk);
    }

    [Fact]
    public void TheDefaultHotkeyParsesIntoModifiersAndAKey()
    {
        Assert.True(GlobalHotkeyService.TryParseHotkey(new AppSettings().GlobalHotkey, out var modifiers, out var vk));
        Assert.NotEqual(0u, modifiers);
        Assert.NotEqual(0u, vk);
    }

    [Fact]
    public void FunctionKeysAreAccepted()
    {
        Assert.True(GlobalHotkeyService.TryParseHotkey("Alt+Shift+F1", out _, out var vk));
        Assert.Equal(0x70u, vk);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Ctrl+Alt")]
    [InlineData("Alt+Shift+NotAKey")]
    [InlineData("Shift+A")]
    public void IncompleteOrInvalidStringsAreRejected(string? value)
    {
        Assert.False(GlobalHotkeyService.TryParseHotkey(value, out _, out _));
    }

    [Fact]
    public void WhitespaceAroundTokensIsIgnored()
    {
        Assert.True(GlobalHotkeyService.TryParseHotkey("Ctrl + Alt + M", out _, out _));
    }

    [Fact]
    public void FormattingUsesTheStoredNotation()
    {
        Assert.Equal(
            "Alt + Shift + F1",
            GlobalHotkeyService.FormatHotkey(ModifierKeys.Alt | ModifierKeys.Shift, Key.F1));
    }

    /// <summary>A restored backup with the two shortcuts swapped: each found its combination still held by the other, and one was lost.</summary>
    [Fact]
    public void SwappedShortcutsAreBothRegistered()
    {
        const string first = "Ctrl+Alt+Shift+F9", second = "Ctrl+Alt+Shift+F10";
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window = new System.Windows.Window();
                using var hotkeys = new GlobalHotkeyService();
                hotkeys.RegisterBoth(window, first, second);
                Assert.Equal(first, hotkeys.RegisteredFor(GlobalHotkeyService.MainHotkeyId));

                hotkeys.RegisterBoth(window, second, first);

                Assert.Equal(second, hotkeys.RegisteredFor(GlobalHotkeyService.MainHotkeyId));
                Assert.Equal(first, hotkeys.RegisteredFor(GlobalHotkeyService.WidgetHotkeyId));

                // One that cannot be taken keeps what worked before; a blank one is cleared.
                hotkeys.RegisterBoth(window, "no shortcut", "");
                Assert.Equal(second, hotkeys.RegisteredFor(GlobalHotkeyService.MainHotkeyId));
                Assert.Equal("", hotkeys.RegisteredFor(GlobalHotkeyService.WidgetHotkeyId));
                window.Close();
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    [Theory]
    [InlineData("Alt+Shift+W", "Alt + Shift + W")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void StoredShortcutsAreShownWithSpaces(string? stored, string expected)
    {
        Assert.Equal(expected, GlobalHotkeyService.FormatDisplay(stored));
    }
}
