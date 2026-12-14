using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using GimboWall.Common.I18n;

namespace GimboWall.Tests;

/// <summary>
/// A placeholder missing in one language drops a value, an extra one makes string.Format
/// throw, and a stray brace throws as soon as arguments are passed.
/// </summary>
public class StringsPlaceholderTests
{
    private static readonly Regex Placeholder = new(@"\{(\d+)(,-?\d+)?(:[^{}]*)?\}", RegexOptions.Compiled);

    [Fact]
    public void EnglishAndGermanUseTheSamePlaceholders()
    {
        var problems = new List<string>();
        foreach (DictionaryEntry entry in Catalog())
        {
            var key = (string)entry.Key;
            var (en, de) = ((string En, string De))entry.Value!;
            var enSet = Placeholders(en, out var enBalanced);
            var deSet = Placeholders(de, out var deBalanced);
            if (!enBalanced) problems.Add($"{key}: unbalanced braces in English");
            if (!deBalanced) problems.Add($"{key}: unbalanced braces in German");
            if (!enSet.SetEquals(deSet))
                problems.Add($"{key}: EN {string.Join(" ", enSet.Order())} vs DE {string.Join(" ", deSet.Order())}");
        }

        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("{0} of {1:N0}", true, "{0} {1:N0}")]
    [InlineData("{{literal}} {0}", true, "{0}")]
    [InlineData("broken {0", false, "")]
    [InlineData("stray } brace", false, "")]
    public void ThePlaceholderCheckItselfWorks(string text, bool balanced, string expected)
    {
        var set = Placeholders(text, out var ok);
        Assert.Equal(balanced, ok);
        Assert.Equal(expected, string.Join(" ", set.Order()));
    }

    private static HashSet<string> Placeholders(string text, out bool balanced)
    {
        var unescaped = text.Replace("{{", "").Replace("}}", "");
        var set = Placeholder.Matches(unescaped).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        var rest = Placeholder.Replace(unescaped, "");
        balanced = !rest.Contains('{') && !rest.Contains('}');
        return set;
    }

    private static IDictionary Catalog()
    {
        var field = typeof(Strings).GetField("Map", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);
        return Assert.IsAssignableFrom<IDictionary>(field!.GetValue(null));
    }
}
