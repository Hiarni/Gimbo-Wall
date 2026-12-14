using GimboWall.Common.I18n;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>The update notice shows the release body as .github/workflows/build.yml writes it.</summary>
public class ReleaseNotesTests
{
    private const string Flag = "https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg";

    private static string FixBlock(string summary, string area, string fix) => string.Join("\n",
        "<details>",
        $"<summary><picture><img align=\"absmiddle\" src=\"https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix.svg\" alt=\"{summary}\"></picture></summary>",
        "",
        "<br>",
        "",
        "| Bereich | Was jetzt besser ist |",
        "|:--|:--|",
        $"| <picture><img src=\"https://img.shields.io/badge/{area}-10B981?style=flat-square\" alt=\"{area}\"></picture> | {fix} |",
        "",
        "</details>");

    // Same order and lines as the "$notes = @(…) -join \"`n\"" step of the release job.
    private static string Body(string[] de, string[] en) => string.Join("\n",
    [
        $"### <img src=\"{Flag}/1f1e9-1f1ea.svg\" width=\"18\" alt=\"DE\"> Deutsch", "",
        .. de.Select(p => "* " + p),
        "",
        FixBlock("2 Fehlerbehebungen – Liste anzeigen", "Sicherungen", "Fremde Sicherungen ersetzen keine eigenen mehr"),
        "",
        "**Setup** (empfohlen): `Gimbo-Wall-Setup-2.0.2.exe` ausführen, installiert unter Programme mit Startmenü-Eintrag und Deinstallation. **Portabel**: `Gimbo-Wall-2.0.2-Portable-win-x64.zip` entpacken und `GimboWall.exe` starten. Beide brauchen Administratorrechte.", "",
        $"### <img src=\"{Flag}/1f1ec-1f1e7.svg\" width=\"18\" alt=\"GB\"> English", "",
        .. en.Select(p => "* " + p),
        "",
        FixBlock("2 fixes – show list", "Backups", "Foreign backups no longer stand in for our own"),
        "",
        "**Setup** (recommended): run `Gimbo-Wall-Setup-2.0.2.exe`, installs to Program Files with a Start menu entry and uninstaller. **Portable**: unzip `Gimbo-Wall-2.0.2-Portable-win-x64.zip` and run `GimboWall.exe`. Both need administrator rights.", "",
        "---", "",
        "| Datei / File | SHA-256 |", "|---|---|",
        "| `Gimbo-Wall-Setup-2.0.2.exe` | `0123abcd` |",
        "| `Gimbo-Wall-2.0.2-Portable-win-x64.zip` | `4567ef01` |", "",
        $"<img src='{Flag}/1f1e9-1f1ea.svg' width='18' alt='DE'> [Anleitung](https://github.com/Hiarni/Gimbo-Wall/blob/main/README.md) · [Alle Änderungen](https://github.com/Hiarni/Gimbo-Wall/blob/main/CHANGELOG.md) &nbsp;·&nbsp; <img src='{Flag}/1f1ec-1f1e7.svg' width='18' alt='GB'> [Guide](https://github.com/Hiarni/Gimbo-Wall/blob/main/README.en.md) · [Changelog](https://github.com/Hiarni/Gimbo-Wall/blob/main/CHANGELOG.en.md)"
    ]);

    private static readonly string[] German = ["Zweite Sicherheitsprüfung, alle Funde sind behoben", "Massenänderungen laufen im Hintergrund", "Sicherungen aus **fremden** Ordnern sind wieder sichtbar"];
    private static readonly string[] English = ["Second security review, all findings fixed", "Bulk rule changes run in the background", "Backups from **other** folders show up again"];

    [Fact]
    public void GermanPicksTheGermanBullets()
    {
        Assert.Equal(["Zweite Sicherheitsprüfung, alle Funde sind behoben", "Massenänderungen laufen im Hintergrund", "Sicherungen aus fremden Ordnern sind wieder sichtbar"],
            ReleaseNotes.Peek(Body(German, English), Lang.De));
    }

    [Fact]
    public void EnglishPicksTheEnglishBullets()
    {
        Assert.Equal(["Second security review, all findings fixed", "Bulk rule changes run in the background", "Backups from other folders show up again"],
            ReleaseNotes.Peek(Body(German, English), Lang.En));
    }

    [Fact]
    public void AtMostFourBulletsAreShown()
    {
        string[] many = ["Eins", "Zwei", "Drei", "Vier", "Fünf"];
        Assert.Equal(["Eins", "Zwei", "Drei", "Vier"], ReleaseNotes.Peek(Body(many, many), Lang.De));
    }

    [Fact]
    public void AnEmptyBodyShowsNothing()
    {
        Assert.Empty(ReleaseNotes.Peek(null, Lang.De));
        Assert.Empty(ReleaseNotes.Peek("  ", Lang.En));
    }
}
