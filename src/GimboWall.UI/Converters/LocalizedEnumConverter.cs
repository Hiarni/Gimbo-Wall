using System.Globalization;
using System.Windows.Data;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;

namespace GimboWall.UI.Converters;

public sealed class VerdictDisplayConverter : IValueConverter
{
    public object Convert(object v, Type _, object __, CultureInfo ___) =>
        v is Verdict vd ? (vd == Verdict.Allow ? Strings.T("Allow") : Strings.T("Block")) : v?.ToString() ?? "";

    public object ConvertBack(object v, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}

/// <summary>The one classification behind the direction converters: glyph, icon path and text key.</summary>
public static class DirectionClassifier
{
    public const string PathBoth = "M 1.5 3.5 H 10.5 M 7.5 1 L 10.5 3.5 L 7.5 6 M 10.5 8.5 H 1.5 M 4.5 6 L 1.5 8.5 L 4.5 11";
    public const string PathOutbound = "M 6 10.5 V 1.5 M 2.5 5 L 6 1.5 L 9.5 5";
    public const string PathInbound = "M 6 1.5 V 10.5 M 2.5 7 L 6 10.5 L 9.5 7";
    public const string PathNone = "M 1 6 A 5 5 0 1 0 11 6 A 5 5 0 1 0 1 6 M 3.2 6 H 8.8";

    /// <summary>A rule (or its row) by what it allows, a direction as itself; null for anything else.</summary>
    public static (string Glyph, string Path, string Key)? Classify(object? v)
    {
        if (v is AppRuleRow row) v = row.Rule;
        if (v is AppRule rule)
        {
            return (rule.EffectiveInboundVerdict, rule.EffectiveOutboundVerdict) switch
            {
                (Verdict.Allow, Verdict.Allow) => ("⇄", PathBoth, "Both"),
                (Verdict.Block, Verdict.Allow) => ("↑", PathOutbound, "DirectionOutboundOnly"),
                (Verdict.Allow, Verdict.Block) => ("↓", PathInbound, "DirectionInboundOnly"),
                _ => ("⛔", PathNone, "DirectionNone")
            };
        }
        if (v is Direction d)
        {
            return d switch
            {
                Direction.Inbound => ("↓", PathInbound, "Inbound"),
                Direction.Outbound => ("↑", PathOutbound, "Outbound"),
                _ => ("⇄", PathBoth, "Both")
            };
        }
        return null;
    }
}

public sealed class DirectionDisplayConverter : IValueConverter
{
    public object Convert(object v, Type _, object __, CultureInfo ___) =>
        DirectionClassifier.Classify(v) is { } c ? $"{c.Glyph} {Strings.T(c.Key)}" : v?.ToString() ?? "";

    public object ConvertBack(object v, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}

public sealed class DirectionPathConverter : IValueConverter
{
    public object Convert(object v, Type _, object __, CultureInfo ___) =>
        DirectionClassifier.Classify(v)?.Path ?? DirectionClassifier.PathBoth;

    public object ConvertBack(object v, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}

public sealed class DirectionTextConverter : IValueConverter
{
    public object Convert(object v, Type _, object __, CultureInfo ___) =>
        DirectionClassifier.Classify(v) is { } c ? Strings.T(c.Key) : v?.ToString() ?? "";

    public object ConvertBack(object v, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}

public sealed class TranslationKeyConverter : IValueConverter
{
    public object Convert(object v, Type _, object p, CultureInfo ___) =>
        p is string key ? Strings.T(key) : (v is string s ? Strings.T(s) : "");

    public object ConvertBack(object v, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}
