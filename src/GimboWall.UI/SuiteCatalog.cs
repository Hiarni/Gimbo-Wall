namespace GimboWall.UI;

internal sealed record SuiteApp(string Slug, string Name, string PitchKey, string Site);

internal static class SuiteCatalog
{
    public static IReadOnlyList<SuiteApp> Others { get; } =
    [
        new("converter", "Gimbo Converter", "Suite_converter", "https://github.com/Hiarni/Gimbo-Converter"),
        new("backup", "Gimbo Backup", "Suite_backup", "https://github.com/Hiarni/Gimbo-Backup"),
        new("defragger", "Gimbo Defragger", "Suite_defragger", "https://github.com/Hiarni/Gimbo-Defragger"),
        new("bench", "Gimbo Bench", "Suite_bench", "https://github.com/Hiarni/Gimbo-Bench"),
        new("stats", "Gimbo Stats", "Suite_stats", "https://github.com/Hiarni/Gimbo-Stats"),
        new("launcher", "Gimbo Launcher", "Suite_launcher", "https://github.com/Hiarni/Gimbo-Launcher"),
        new("gallery", "Gimbo Gallery", "Suite_gallery", "https://github.com/Hiarni/Gimbo-Gallery"),
        new("calendar", "Gimbo Calendar", "Suite_calendar", "https://github.com/Hiarni/Gimbo-Calendar"),
    ];

    public static IReadOnlyList<SuiteApp> Pick(int count)
    {
        var pool = Others.ToArray();
        Random.Shared.Shuffle(pool);
        return pool.Take(count).ToArray();
    }
}
