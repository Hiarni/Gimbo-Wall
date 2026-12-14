using System.Diagnostics;
using GimboWall.Common.IO;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>A Windows Firewall rule as the self-check sees it.</summary>
/// <param name="BuiltIn">Shipped with Windows (resource group).</param>
/// <param name="Scoped">Bound to a Store app or a service instead of a program.</param>
public sealed record FirewallRuleInfo(string Name, string? AppPath, bool Outbound, bool Allow, bool Enabled, bool BuiltIn = false, bool Scoped = false);

/// <summary>
/// Finds outbound allow rules that other programs added to the Windows Firewall. They let
/// traffic past the default-deny and so bypass the user's decisions in Gimbo Wall.
/// </summary>
public static class ForeignRuleWatch
{
    private static readonly string KnownPath = Path.Combine(DataFolderSecurity.DataDirectory, "foreign-rules-known.txt");

    internal static string Key(FirewallRuleInfo r) => $"{r.Name}|{r.AppPath}|out";

    private static bool IsForeignOutboundAllow(FirewallRuleInfo r) =>
        r.Outbound && r.Allow && !r.Name.StartsWith(RealFirewall.RulePrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Known keys for the first run: every foreign outbound allow rule, disabled ones too, so
    /// the many rules Windows ships with are never reported.
    /// </summary>
    internal static IEnumerable<string> BaselineKeys(IEnumerable<FirewallRuleInfo> rules) =>
        rules.Where(IsForeignOutboundAllow).Select(Key);

    /// <summary>
    /// The rules of the baseline that are reported anyway, once: open to any program, or for a program a user
    /// can swap (a non-admin drops its own exe there and gets past the default-deny).
    /// </summary>
    internal static List<FirewallRuleInfo> RiskyAtBaseline(IEnumerable<FirewallRuleInfo> rules) =>
        rules.Where(r => IsForeignOutboundAllow(r) && r.Enabled && !r.BuiltIn
                         && (r.AppPath == null ? !r.Scoped : IsUserWritable(r.AppPath)))
             .GroupBy(Key, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
             .ToList();

    /// <summary>
    /// Under the user profiles (AppData, Temp, Downloads ...), for every user: the check runs as SYSTEM too.
    /// shortcut: other writable places (C:\Windows\Temp, own folders under C:\) are not seen; upgrade with an ACL check.
    /// </summary>
    internal static bool IsUserWritable(string path)
    {
        // Unexpanded user variables point into a profile; as SYSTEM they would expand to its own.
        if (new[] { "%USERPROFILE%", "%LOCALAPPDATA%", "%APPDATA%", "%TEMP%", "%TMP%" }
            .Any(v => path.StartsWith(v, StringComparison.OrdinalIgnoreCase))) return true;
        try
        {
            var profiles = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList", "ProfilesDirectory", null) as string;
            if (string.IsNullOrEmpty(profiles)) return false;
            var root = Path.GetFullPath(Environment.ExpandEnvironmentVariables(profiles)).TrimEnd('\\') + "\\";
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Enabled foreign outbound allow rules that are not known yet.</summary>
    internal static List<FirewallRuleInfo> FindNew(IEnumerable<FirewallRuleInfo> rules, IReadOnlySet<string> known) =>
        rules.Where(r => IsForeignOutboundAllow(r) && r.Enabled && !known.Contains(Key(r)))
             .GroupBy(Key, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
             .ToList();

    /// <summary>
    /// Reads the rules once and returns the new foreign ones. Each rule is reported once:
    /// it joins the known list right away.
    /// </summary>
    public static List<FirewallRuleInfo> CheckForNew()
    {
        var rules = RealFirewall.ReadRules();
        if (rules == null) return [];

        if (!File.Exists(KnownPath))
        {
            // Trusted from now on, so the risky ones are named once here.
            Save(BaselineKeys(rules));
            return RiskyAtBaseline(rules);
        }

        HashSet<string> known;
        try { known = new HashSet<string>(File.ReadAllLines(KnownPath), StringComparer.OrdinalIgnoreCase); }
        catch (Exception ex)
        {
            Debug.WriteLine($"ForeignRuleWatch: could not read the known rules: {ex.Message}");
            return [];
        }

        var found = FindNew(rules, known);
        if (found.Count > 0) Save(known.Concat(found.Select(Key)));
        return found;
    }

    private static void Save(IEnumerable<string> keys)
    {
        try { AtomicFile.WriteAllText(KnownPath, string.Join("\n", keys)); }
        catch (Exception ex) { Debug.WriteLine($"ForeignRuleWatch: could not save the known rules: {ex.Message}"); }
    }
}
