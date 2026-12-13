using GimboWall.Common.I18n;
using GimboWall.UI.Services;
using Xunit;

namespace GimboWall.Tests;

public class ChangelogNotesTests
{
    [Fact]
    public void Parse_ReadsPointsAndFixRowsPerVersion()
    {
        const string md = """
            <div align="center">- not a point</div>
            # Änderungen

            ## 1.1.0

            - **Neu:** Punkt eins mit [Link](https://x)
            - Punkt zwei

            <details>
            | Bereich | Was jetzt besser ist |
            |:--|:--|
            | <picture><img src="a.svg" alt="UI"></picture> | Fehler `A` behoben |
            </details>

            ## 1.0.0

            - Start
            """;
        var entries = ChangelogNotes.Parse(md);

        Assert.Equal(["1.1.0", "1.0.0"], entries.Select(e => e.Version));
        Assert.Equal(["Neu: Punkt eins mit Link", "Punkt zwei"], entries[0].Points);
        Assert.Equal(["Fehler A behoben"], entries[0].Fixes);
        Assert.Equal(["Start"], entries[1].Points);
        Assert.Empty(entries[1].Fixes);
    }

    [Theory]
    [InlineData(Lang.De)]
    [InlineData(Lang.En)]
    public void BuiltInChangelog_StartsWithThisVersion(Lang language)
    {
        var entries = ChangelogNotes.Load(language);
        var current = UpdateService.GetCurrentVersion();

        Assert.NotEmpty(entries);
        Assert.Equal($"{current.Major}.{current.Minor}.{current.Build}", entries[0].Version);
        Assert.NotEmpty(entries[0].Points);
    }

    [Fact]
    public void BuiltInChangelogs_HaveTheSameShapeInBothLanguages()
    {
        var de = ChangelogNotes.Load(Lang.De);
        var en = ChangelogNotes.Load(Lang.En);

        Assert.Equal(de.Select(e => (e.Version, e.Points.Length, e.Fixes.Length)),
            en.Select(e => (e.Version, e.Points.Length, e.Fixes.Length)));
    }
}
