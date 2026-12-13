using System.Diagnostics;
using GimboWall.Common.IO;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>A Windows Firewall rule as the self-check sees it.</summary>
public sealed record FirewallRuleInfo(string Name, string? AppPath, bool Outbound, bool Allow, bool Enabled);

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
            Save(BaselineKeys(rules));
            return [];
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
