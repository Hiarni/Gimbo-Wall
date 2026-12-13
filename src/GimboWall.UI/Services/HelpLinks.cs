using GimboWall.Common.I18n;

namespace GimboWall.UI.Services;

/// <summary>Help pages in the language of the interface (main menu, tray menu, About).</summary>
internal static class HelpLinks
{
    public const string Repo = "https://github.com/Hiarni/Gimbo-Wall";
    public const string Website = "https://github.com/Hiarni";

    private static bool German => Strings.Current == Lang.De;
    public static string Docs => Repo + (German ? "/blob/main/README.md" : "/blob/main/README.en.md");
    public static string Faq => Docs + (German ? "#h%C3%A4ufige-fragen" : "#faq");
    // Only the newest release is kept, so the full history lives in the changelog.
    public static string Changelog => Repo + (German ? "/blob/main/CHANGELOG.md" : "/blob/main/CHANGELOG.en.md");
}
