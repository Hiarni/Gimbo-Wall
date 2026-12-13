using System.IO;
using System.Text.RegularExpressions;
using GimboWall.Common.I18n;

namespace GimboWall.UI.Services;

/// <summary>Reads the changelog built into the app, so every version stays readable offline
/// (GitHub keeps only the newest release).</summary>
internal static class ChangelogNotes
{
    internal sealed record Entry(string Version, string[] Points, string[] Fixes);

    internal static IReadOnlyList<Entry> Load(Lang language)
    {
        using var stream = typeof(ChangelogNotes).Assembly.GetManifestResourceStream(
            language == Lang.De ? "Changelog.de.md" : "Changelog.en.md");
        return stream is null ? [] : Parse(new StreamReader(stream).ReadToEnd());
    }

    internal static IReadOnlyList<Entry> Parse(string markdown)
    {
        var entries = new List<Entry>();
        string? version = null;
        List<string> points = [], fixes = [];
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                version = line[3..].Trim();
            }
            else if (version is null) continue;
            else if (line.StartsWith("- ", StringComparison.Ordinal))
                points.Add(ReleaseNotes.Clean(line[2..]));
            // Fix rows: "| <badge> | text |"; the header and divider rows have no badge.
            else if (Regex.Match(line, @"^\|\s*<picture>.*?</picture>\s*\|(?<text>.*)\|\s*$") is { Success: true } row)
                fixes.Add(ReleaseNotes.Clean(row.Groups["text"].Value));
        }
        Flush();
        return entries;

        void Flush()
        {
            if (version is not null) entries.Add(new Entry(version, [.. points], [.. fixes]));
            points = [];
            fixes = [];
        }
    }
}
