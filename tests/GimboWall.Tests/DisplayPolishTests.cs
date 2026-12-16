using System.IO;
using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;
using Xunit;

namespace GimboWall.Tests;

public class DisplayPolishTests
{
    [Fact]
    public void LowerCasePathsShowAsWrittenOnDisk()
    {
        var root = Path.Combine(Path.GetTempPath(), "GwCase" + Guid.NewGuid().ToString("N")[..8]);
        var exe = Path.Combine(root, "Epic Games", "CrashReport.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "");
        try
        {
            Assert.Equal(exe, AppIdentity.OnDiskCase(exe.ToLowerInvariant()));
            // Unknown files and odd paths stay as given.
            var missing = Path.Combine(root, "nope", "x.exe").ToLowerInvariant();
            Assert.Equal(missing, AppIdentity.OnDiskCase(missing));
            Assert.Equal(@"\\server\share\a.exe", AppIdentity.OnDiskCase(@"\\server\share\a.exe"));
            Assert.Equal("relative\\a.exe", AppIdentity.OnDiskCase("relative\\a.exe"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void FixRowsAreCountedPerLanguage()
    {
        const string body = """
            ### Deutsch
            * Neu
            | Bereich | Was jetzt besser ist |
            |:--|:--|
            | <picture><img alt="A"></picture> | eins |
            | <picture><img alt="B"></picture> | zwei |
            ### English
            * New
            | <picture><img alt="A"></picture> | one |
            | <picture><img alt="B"></picture> | two |
            | `Gimbo-Wall-Setup.exe` | `abcd` |
            """;
        Assert.Equal(2, ReleaseNotes.FixCount(body, Lang.De));
        Assert.Equal(2, ReleaseNotes.FixCount(body, Lang.En));
        Assert.Equal(0, ReleaseNotes.FixCount(null, Lang.De));
    }

    [Fact]
    public void ClickGuard_OnlyForAStillPointer()
    {
        // Moved 40 ms ago: the user is moving in, the buttons stay usable.
        Assert.False(GimboWall.UI.Popup.PromptStackWindow.PointerWasStill(lastMoveTick: 1_000, nowTick: 1_040));
        // Not moved for a second: a covering window vanished under it, hold the buttons off.
        Assert.True(GimboWall.UI.Popup.PromptStackWindow.PointerWasStill(lastMoveTick: 1_000, nowTick: 2_000));
    }

    [Fact]
    public void QuietModeHoldsPromptsOnlyWhileThePauseRunsWithPromptsIncluded()
    {
        var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        var s = new AppSettings { PausePromptsToo = true };
        Assert.False(s.ArePromptsPaused(now)); // switch on, but no pause running

        s.FloatingAlertsPausedUntilUtc = now.AddHours(1);
        Assert.True(s.ArePromptsPaused(now));
        Assert.False(s.ArePromptsPaused(now.AddHours(2))); // the pause ran out

        Assert.True(PromptManager.HeldByQuietMode(s, cardOpen: false, now));
        Assert.False(PromptManager.HeldByQuietMode(s, cardOpen: true, now)); // an open card keeps its program
        Assert.False(PromptManager.HeldByQuietMode(null, cardOpen: false, now));

        s.PausePromptsToo = false;
        Assert.False(s.ArePromptsPaused(now)); // alerts paused, prompts still come
        Assert.False(PromptManager.HeldByQuietMode(s, cardOpen: false, now));

        var previous = Strings.Current;
        try
        {
            Strings.Current = Lang.De;
            s.PausePromptsToo = true;
            s.FloatingAlertsPausedPermanent = true;
            Assert.Equal("Pausiert, bis du sie wieder einschaltest · auch Abfragen", FloatingAlertsController.GetPausedStatusLabel(s, now));
        }
        finally { Strings.Current = previous; }
    }
}
