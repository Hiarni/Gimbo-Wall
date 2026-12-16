using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GimboWall.Common.I18n;

namespace GimboWall.UI.Services;

internal static class ReleaseNotes
{
    internal static string[] Peek(string? body, Lang language)
    {
        if (string.IsNullOrWhiteSpace(body)) return [];

        const string details = @"<details\b[^>]*>\s*<summary\b[^>]*>(?<title>.*?)</summary>(?<notes>.*?)</details>";
        var content = Section(body, language) ?? Regex.Replace(body, details, "", Html);
        content = Regex.Replace(content, @"<!--.*?-->|<p\b[^>]*>.*?</p>|```.*?```", "", Html);
        content = Regex.Replace(content,
            @"^#{2,6}[^\S\r\n]+[^\r\n]*?(?:Before you install|Antes de instalar|Downloads|Descargas|VirusTotal|Checksums)[^\r\n]*(?:\r?\n|\z).*?(?=^#{1,6}[^\S\r\n]|\z)",
            "", Html | RegexOptions.Multiline);

        var topLevel = new List<string>();
        var nested = new List<string>();
        var paragraphs = new List<string>();
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or '|' or '>' or '<' ||
                line.StartsWith("---", StringComparison.Ordinal) ||
                line.StartsWith("**Setup**", StringComparison.Ordinal) ||
                line.Contains("Full changelog:", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("Crafted with precision", StringComparison.OrdinalIgnoreCase))
                continue;

            bool bullet = line.Length > 2 && line[1] == ' ' && line[0] is '-' or '*' or '+' or '•';
            var text = Clean(bullet ? line[2..] : line);
            if (text.Length == 0) continue;
            if (!bullet) paragraphs.Add(text);
            else if (raw.Length - raw.TrimStart().Length <= 1) topLevel.Add(text);
            else nested.Add(text);
        }
        return (topLevel.Count > 0 ? topLevel : nested.Count > 0 ? nested : paragraphs).Distinct().Take(4).ToArray();
    }

    private const RegexOptions Html = RegexOptions.IgnoreCase | RegexOptions.Singleline;

    /// <summary>The "### … Deutsch" or "### … English" part of Gimbo release notes, or null when there is none.</summary>
    private static string? Section(string body, Lang language)
    {
        var (wanted, other) = language == Lang.De ? ("Deutsch", "English") : ("English", "Deutsch");
        var section = Regex.Match(body,
            $@"^#{{1,6}}[^\r\n]*\b{wanted}\b[^\r\n]*\r?\n(?<notes>.*?)(?=^#{{1,6}}[^\r\n]*\b{other}\b|\z)",
            Html | RegexOptions.Multiline);
        return section.Success ? section.Groups["notes"].Value : null;
    }

    /// <summary>Fix rows ("| &lt;badge&gt; | text |") in this language's part of the notes; the header row has no badge.</summary>
    internal static int FixCount(string? body, Lang language) => string.IsNullOrWhiteSpace(body) ? 0
        : Regex.Matches(Section(body, language) ?? body, @"^\|\s*<picture>", RegexOptions.Multiline).Count;

    internal static string Clean(string line)
    {
        line = Regex.Replace(line, @"\[([^\]]+)\]\([^)]*\)", "$1");
        line = line.Replace("**", "").Replace("__", "").Replace("`", "").Trim();
        int prefix = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune) && Rune.GetUnicodeCategory(rune) is not
                (UnicodeCategory.OtherSymbol or UnicodeCategory.ModifierSymbol or UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
                break;
            prefix += rune.Utf16SequenceLength;
        }
        return line[prefix..].TrimEnd(':').TrimEnd();
    }
}
