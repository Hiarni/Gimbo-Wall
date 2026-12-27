using System.Diagnostics;
using System.Text.RegularExpressions;
using GimboWall.Common.IO;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>A Windows Firewall rule as the self-check sees it.</summary>
/// <param name="BuiltIn">Shipped with Windows (resource group).</param>
/// <param name="Scoped">Bound to a Store app or a service instead of a program.</param>
public sealed record FirewallRuleInfo(string Name, string? AppPath, bool Outbound, bool Allow, bool Enabled, bool BuiltIn = false, bool Scoped = false);

/// <summary>Outbound allow rules other programs added: they pass the default-deny and bypass the user's decisions.</summary>
public static class ForeignRuleWatch
{
    private static readonly string KnownPath = Path.Combine(DataFolderSecurity.DataDirectory, "foreign-rules-known.txt");

    private static readonly string DisabledPath = Path.Combine(DataFolderSecurity.DataDirectory, "foreign-rules-disabled.txt");

    // Store apps carry their version in the package folder and in resource names, so an update would look like a new rule.
    private static readonly Regex PackageVersion = new(@"(?<=[A-Za-z0-9.\-]_)\d+(\.\d+){3}(?=_(x86|x64|arm|arm64|neutral)_[^_\\?]*_[a-z0-9]{13})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string Normalize(string? s) => string.IsNullOrEmpty(s) ? "" : PackageVersion.Replace(s, "*");

    internal static string Key(FirewallRuleInfo r) => $"{Normalize(r.Name)}|{Normalize(r.AppPath)}|out";

    private static bool IsForeignOutboundAllow(FirewallRuleInfo r) =>
        r.Outbound && r.Allow && !r.Name.StartsWith(RealFirewall.RulePrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>First-run baseline: every foreign outbound allow rule, disabled ones too, so the rules Windows ships are never reported.</summary>
    internal static IEnumerable<string> BaselineKeys(IEnumerable<FirewallRuleInfo> rules) =>
        rules.Where(IsForeignOutboundAllow).Select(Key);

    /// <summary>Baseline rules reported once anyway: open to any program, or for a program a non-admin can swap for their own exe.</summary>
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

    /// <summary>Enabled foreign rules the user switched off before, back again (usually recreated by an update).</summary>
    internal static List<FirewallRuleInfo> KeptOff(IEnumerable<FirewallRuleInfo> rules, IReadOnlySet<string> disabled) =>
        rules.Where(r => IsForeignOutboundAllow(r) && r.Enabled && disabled.Contains(Key(r)))
             .GroupBy(r => $"{r.Name}|{r.AppPath}", StringComparer.OrdinalIgnoreCase).Select(g => g.First())
             .ToList();

    /// <summary>New foreign rules, each reported once (it joins the known list at once), and switched-off ones that came back and were switched off again.</summary>
    public static (List<FirewallRuleInfo> New, List<FirewallRuleInfo> SwitchedOffAgain) CheckForNew()
    {
        var rules = RealFirewall.ReadRules();
        if (rules == null) return ([], []);

        var disabled = ReadKeys(DisabledPath) ?? [];
        var again = KeptOff(rules, disabled).Where(r => RealFirewall.SetForeignRuleEnabled(r.Name, r.AppPath, false)).ToList();

        if (!File.Exists(KnownPath))
        {
            // Trusted from now on, so the risky ones are named once here.
            Save(KnownPath, BaselineKeys(rules));
            return (RiskyAtBaseline(rules).Where(r => !disabled.Contains(Key(r))).ToList(), again);
        }

        if (ReadKeys(KnownPath) is not { } known) return ([], again);
        var found = FindNew(rules, known).Where(r => !disabled.Contains(Key(r))).ToList();
        if (found.Count > 0) Save(KnownPath, known.Concat(found.Select(Key)));
        return (found, again);
    }

    /// <summary>Switches the rule off and keeps it off: when an update brings it back, the self-check switches it off again.</summary>
    public static bool Disable(string name, string? appPath) => SetKeptOff(name, appPath, true);

    /// <summary>Switches the rule back on and stops keeping it off.</summary>
    public static bool AllowAgain(string name, string? appPath) => SetKeptOff(name, appPath, false);

    private static bool SetKeptOff(string name, string? appPath, bool off)
    {
        if (!RealFirewall.SetForeignRuleEnabled(name, appPath, !off)) return false;
        if (ChangeKey(DisabledPath, Key(new FirewallRuleInfo(name, appPath, true, true, !off)), off)) return true;
        // Not on record, the next self-check or update would turn the choice around: back to how it was.
        RealFirewall.SetForeignRuleEnabled(name, appPath, off);
        return false;
    }

    /// <summary>False when the list could not be read or saved: taken for empty, one held by a scanner would lose its other entries.</summary>
    internal static bool ChangeKey(string path, string key, bool add)
    {
        var keys = File.Exists(path) ? ReadKeys(path) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (keys == null) return false;
        return !(add ? keys.Add(key) : keys.Remove(key)) || Save(path, keys);
    }

    private static HashSet<string>? ReadKeys(string path)
    {
        if (!File.Exists(path)) return null;
        // Older lists still hold version numbers; read them the way keys are made now.
        try { return new HashSet<string>(AtomicFile.ReadAllTextRetrying(path).Split(['\r', '\n']).Where(l => l.Length > 0).Select(NormalizeKey), StringComparer.OrdinalIgnoreCase); }
        catch (Exception ex)
        {
            Debug.WriteLine($"ForeignRuleWatch: could not read {Path.GetFileName(path)}: {ex.Message}");
            return null;
        }
    }

    private static string NormalizeKey(string key) => string.Join('|', key.Split('|').Select(Normalize));

    private static bool Save(string path, IEnumerable<string> keys)
    {
        try
        {
            AtomicFile.WriteAllText(path, string.Join("\n", keys));
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ForeignRuleWatch: could not save {Path.GetFileName(path)}: {ex.Message}");
            return false;
        }
    }
}
