using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using Microsoft.Win32;

namespace GimboWall.Service.Wfp;

public static class RealFirewall
{
    // HNetCfg.FwPolicy2 enums (NET_FW_ACTION_TYPE / NET_FW_PROFILE_TYPE2).
    private const int ActionAllow = 1;
    private const int ActionBlock = 0;
    private const int ProfileDomain = 1;
    private const int ProfilePrivate = 2;
    private const int ProfilePublic = 4;

    private static readonly int[] ManagedProfiles = { ProfileDomain, ProfilePrivate, ProfilePublic };

    /// <summary>Prefix owned by GimboWall for every Windows Firewall rule it creates.</summary>
    public const string RulePrefix = "GimboWall-";

    /// <summary>Marker that separates the stable path hash from the executable name in rule names.</summary>
    private const char RuleTagSeparator = '~';

    /// <summary>Rules that keep the core services working (DNS, DHCP, NTP, loopback).</summary>
    private const string CoreRulePrefix = RulePrefix + "Allow-Core-";

    /// <summary>
    /// The user's inbound action and on/off state per profile before the default-deny, also in original-profiles.json for the next owner.
    /// Outbound is not captured on purpose: "block everything" is our own state, never the user's.
    /// </summary>
    private static readonly Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> _originalInboundActions = new();

    /// <summary>Each rule change removes and re-adds rules: two interleaved could leave both an allow and a block for one program.</summary>
    private static readonly object _ruleLock = new();

    /// <summary>Checked under <see cref="_ruleLock"/>, so a rule change in flight cannot re-add a rule after Disable removed them all.</summary>
    private static bool _active;

    /// <summary>Stops all later per-application rule writes of this process.</summary>
    internal static void Deactivate()
    {
        lock (_ruleLock) _active = false;
    }

    // The token of a process never gains or loses elevation, so it is read once (and the identity disposed).
    public static bool IsAdmin { get; } = ReadIsAdmin();

    private static bool ReadIsAdmin()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    /// <summary>Rule names must be unique per executable, or programs sharing a file name (setup.exe, host.exe) overwrite each other's rule.</summary>
    internal static string RuleTag(string appPath)
    {
        try
        {
            // "System" is no path: GetFullPath would make its tag depend on the current directory.
            var normalized = appPath.Equals("System", StringComparison.OrdinalIgnoreCase) ? "system" : AppRule.Normalize(appPath);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            // 8 bytes: with 4 a non-admin could craft a path whose tag hits an allowed program's rule, which HoldApp then removes.
            return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
        }
        catch
        {
            return "0000000000000000";
        }
    }

    /// <summary>Per-application rule of versions before 2.1.1, whose tag had only 8 hex characters.</summary>
    internal static bool IsShortTagRule(string name)
    {
        var sep = name.LastIndexOf(RuleTagSeparator);
        if (sep < 0) return false;
        var tag = name[(sep + 1)..];
        if (tag.EndsWith("-in", StringComparison.OrdinalIgnoreCase)) tag = tag[..^3];
        return tag.Length == 8 && tag.All(Uri.IsHexDigit);
    }

    private static string RuleName(string kind, string appPath, bool inbound)
    {
        var file = Path.GetFileNameWithoutExtension(appPath);
        var name = $"{RulePrefix}{kind}-{file}{RuleTagSeparator}{RuleTag(appPath)}";
        return inbound ? name + "-in" : name;
    }

    /// <summary>Core and app allow rules go in while outbound is still open, then the policy switches; blocking first would cut every program whose rule is not back yet.</summary>
    public static bool TryEnableBlockAll(Action? provisionRules = null)
    {
        lock (_ruleLock) { _active = true; _laidRuleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
        try { return EnableDefaultDeny(PrepareDefaultDenyRules, provisionRules ?? (() => { }), ApplyDefaultDenyPolicy); }
        finally { SetKnownRuleNames(null); lock (_ruleLock) _laidRuleNames = null; }
    }

    /// <summary>Every rule laid since the enable began; under <see cref="_ruleLock"/>.</summary>
    private static HashSet<string>? _laidRuleNames;

    /// <summary>Own rules this enable did not lay again: allows left by a crash while the list was cleared, and rules of
    /// programs that are gone (every update of a Store app leaves some). A block of an existing program stays: it only holds.</summary>
    /// <param name="allowedFamilies">Packages with a saved allow: their package rule comes from the live process and is not laid at an enable.</param>
    public static void RemoveOrphanedRules(IReadOnlySet<string> allowedFamilies)
    {
        if (!IsAdmin || GetFwPolicy() is not { } policy || _knownRuleNames is not { } known) return;
        List<string> names;
        lock (known) names = known.Where(n => n.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var name in names)
        {
            try
            {
                lock (_ruleLock)
                    if (_laidRuleNames is { } laid && !laid.Contains(name)
                        && IsOrphan(name, () => (string?)policy.Rules.Item(name).ApplicationName, allowedFamilies, File.Exists))
                        RemoveRule(name);
            }
            catch { }
        }
    }

    internal static bool IsOrphan(string name, Func<string?> program, IReadOnlySet<string> allowedFamilies, Func<string, bool> exists)
    {
        const string packageAllow = RulePrefix + "Allow-Pkg-";
        var allow = name.StartsWith(RulePrefix + "Allow-", StringComparison.OrdinalIgnoreCase);
        if (!allow && !name.StartsWith(RulePrefix + "Block-", StringComparison.OrdinalIgnoreCase)) return false;
        if (!name.Contains(RuleTagSeparator))
        {
            if (!name.StartsWith(packageAllow, StringComparison.OrdinalIgnoreCase)) return false;
            var family = name[packageAllow.Length..];
            return !allowedFamilies.Contains(family.EndsWith("-in", StringComparison.OrdinalIgnoreCase) ? family[..^3] : family);
        }
        if (program() is not { Length: > 0 } raw) return false;
        var path = Environment.ExpandEnvironmentVariables(raw);
        if (!exists(path)) return true;
        // Defender runs on its old version until it restarts; another copy of this app keeps its own way out.
        return allow && !HasCoreAllow(path) && Path.GetFileName(path).ToLowerInvariant() is not ("gimbowall.exe" or "gimbowall.service.exe");
    }

    // Rule names present during the enable: each remove costs ~20 ms even for a missing rule, so skipping absent ones makes the enable ~3x faster.
    // shortcut: a rule another process adds during the enable is not in the snapshot; only the engine owner writes them.
    private static HashSet<string>? _knownRuleNames;

    internal static void SetKnownRuleNames(IEnumerable<string>? names)
        => _knownRuleNames = names == null ? null : new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

    /// <summary>False only when the snapshot says the rule is not there; <paramref name="forget"/> drops it from the snapshot.</summary>
    internal static bool MayExist(string name, bool forget)
    {
        var known = _knownRuleNames;
        if (known == null) return true;
        lock (known) return forget ? known.Remove(name) : known.Contains(name);
    }

    internal static void Remember(string name)
    {
        var known = _knownRuleNames;
        if (known != null) lock (known) known.Add(name);
    }

    private static void SnapshotRuleNames(dynamic policy)
    {
        if (ReadRuleNames(policy) is List<string> names) SetKnownRuleNames(names);
    }

    private static List<string>? ReadRuleNames(dynamic policy)
    {
        var names = new List<string>();
        try
        {
            foreach (dynamic rule in policy.Rules)
            {
                try { if ((string?)rule.Name is { Length: > 0 } n) names.Add(n); } catch { }
            }
            return names;
        }
        catch (Exception ex) { Debug.WriteLine(ex); return null; }
    }

    /// <summary>Injectable steps so the order is tested; a failed preparation never switches the policy, so default-deny never comes without its allow rules.</summary>
    internal static bool EnableDefaultDeny(Func<bool> prepareRules, Action provisionRules, Func<bool> applyDefaultDeny)
    {
        if (!prepareRules()) return false;
        provisionRules();
        return applyDefaultDeny();
    }

    /// <summary>Captures the user's policy, drops legacy rule names and adds our own and the core rules (DNS, DHCP, NTP, loopback, Defender); the policy is untouched.</summary>
    internal static bool PrepareDefaultDenyRules()
    {
        if (!IsAdmin) return false;

        var policy = GetFwPolicy();
        if (policy != null)
        {
            CaptureOriginalActions(policy);
        }

        // Legacy per-application rules go first so they cannot keep blocking programs under the old naming.
        RemoveLegacyRules();
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        if (policy != null) SnapshotRuleNames(policy);
        return true;
    }

    /// <summary>Every profile on and blocking both ways; false when that does not really filter (e.g. Group Policy keeps the firewall off).</summary>
    internal static bool ApplyDefaultDenyPolicy()
    {
        if (!IsAdmin) return false;

        var policy = GetFwPolicy();
        if (policy != null)
        {
            ApplyProfileActions(policy, ActionBlock, ActionBlock);
        }

        var ok = RunNetsh("advfirewall set allprofiles firewallpolicy blockinbound,blockoutbound");
        // The API writes above swallow errors, so a failed netsh only counts when every profile reads back as blocking.
        if (!ok && !IsOutboundBlocked(policy))
        {
            Debug.WriteLine("RealFirewall: unable to switch the firewall policy to default-deny.");
            return false;
        }
        if (policy != null && !IsFilterEffective(policy))
        {
            Debug.WriteLine("RealFirewall: the firewall stays off or Group Policy overrides the local settings.");
            return false;
        }
        return true;
    }

    /// <summary>NET_FW_MODIFY_STATE_GP_OVERRIDE: local rules and settings have no effect in the current profile.</summary>
    private const int ModifyStateGpOverride = 1;

    /// <summary>On in every profile with local settings counting; unreadable counts as effective, like in <see cref="RestoreIfTampered(bool, out bool)"/>.</summary>
    internal static bool IsFilterEffective(dynamic policy)
    {
        try
        {
            foreach (var p in ManagedProfiles)
                if (!Convert.ToBoolean(policy.FirewallEnabled[p])) return false;
            return Convert.ToInt32(policy.LocalPolicyModifyState) != ModifyStateGpOverride;
        }
        catch { return true; }
    }

    private static void CaptureOriginalActions(dynamic policy)
    {
        try
        {
            lock (_originalInboundActions)
                CaptureOriginalActions(policy, DataFolderSecurity.IsHardened ? OriginalProfilesPath : null, _originalInboundActions);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RealFirewall: could not capture the original firewall policy: {ex.Message}");
        }
    }

    internal static void CaptureOriginalActions(dynamic policy, string? savedPath, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> into)
    {
        if (into.Count > 0) return;
        // After a handover the live policy is the previous owner's default-deny; its capture of the user's state is on disk.
        // With outbound open the user's own policy is live, so a file left behind (uninstall, failed restore) is stale.
        bool blocked = IsOutboundBlocked(policy);
        if (blocked && savedPath != null && TryLoadProfiles(savedPath, into)) return;
        // Taken over whole: a policy that fails halfway would count as captured from then on.
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        CaptureProfiles(policy, captured);
        foreach (var (profile, state) in captured) into[profile] = state;
        if (savedPath != null && !blocked) SaveProfiles(savedPath, into);
    }

    internal static string OriginalProfilesPath => Path.Combine(DataFolderSecurity.DataDirectory, "original-profiles.json");

    /// <summary>At a handover: the next owner may restore and the user change the profiles before this process owns again, so the file decides then.</summary>
    internal static void ForgetCaptureOnHandover()
    {
        lock (_originalInboundActions)
            ForgetCaptureOnHandover(DataFolderSecurity.IsHardened ? OriginalProfilesPath : null, _originalInboundActions);
    }

    internal static void ForgetCaptureOnHandover(string? savedPath, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> captured)
    {
        // Without the file the memory is the only copy of the user's state.
        if (savedPath != null && File.Exists(savedPath)) captured.Clear();
    }

    // Fields: the (Inbound, Enabled) tuple has no properties.
    private static readonly JsonSerializerOptions ProfilesJson = new() { IncludeFields = true };

    internal static void SaveProfiles(string path, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> captured)
        => AtomicFile.WriteAllText(path, JsonSerializer.Serialize(captured, ProfilesJson));

    /// <summary>False, and nothing loaded, when the file is missing, unreadable or lacks a managed profile.</summary>
    internal static bool TryLoadProfiles(string path, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> into)
    {
        try
        {
            if (!File.Exists(path)) return false;
            var loaded = JsonSerializer.Deserialize<Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>>(AtomicFile.ReadAllTextRetrying(path), ProfilesJson);
            if (loaded == null || !ManagedProfiles.All(p => loaded.TryGetValue(p, out var v) && v.Inbound is ActionAllow or ActionBlock)) return false;
            foreach (var p in ManagedProfiles) into[p] = loaded[p];
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RealFirewall: could not read the saved firewall policy: {ex.Message}");
            return false;
        }
    }

    internal static void CaptureProfiles(dynamic policy, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> into)
    {
        foreach (var profile in ManagedProfiles)
        {
            int inbound = Convert.ToInt32(policy.DefaultInboundAction[profile]);
            bool enabled = Convert.ToBoolean(policy.FirewallEnabled[profile]);
            bool quiet = false;
            try { quiet = Convert.ToBoolean(policy.NotificationsDisabled[profile]); } catch { }
            into[profile] = (inbound, enabled, quiet);
        }
    }

    /// <summary>Outbound is always "allow": after an unclean shutdown the captured value is our own default-deny, which would cut the PC off once the app rules go.</summary>
    internal static (int Outbound, int Inbound) ResolveRestoredActions(int? capturedOutbound, int? capturedInbound)
        => (ActionAllow, capturedInbound ?? ActionBlock);

    internal static void ApplyProfileActions(dynamic policy, int outbound, int inbound)
    {
        foreach (var profile in ManagedProfiles)
        {
            // A default-deny on a profile that is switched off filters nothing.
            try { policy.FirewallEnabled[profile] = true; } catch { }
            try { policy.DefaultOutboundAction[profile] = outbound; } catch { }
            try { policy.DefaultInboundAction[profile] = inbound; } catch { }
            // Windows' own "blocked some features" dialog would answer for Gimbo Wall and add rules it does not know.
            try { policy.NotificationsDisabled[profile] = true; } catch { }
        }
    }

    /// <summary>False when the policy could not be restored, which leaves the PC offline and must be shown to the user.</summary>
    public static bool Disable()
    {
        Deactivate();
        if (!IsAdmin) return false;

        var restored = false;
        try
        {
            RemoveRule("GimboWall-Killswitch-BlockAll-Out");
            RemoveRule("GimboWall-Killswitch-BlockAll-In");

            var policy = GetFwPolicy();
            // Read before the reset opens outbound: only while the default-deny is live can the saved file be the user's state.
            bool useSaved = IsOutboundBlocked(policy);

            restored = RestoreProfilePolicy(
                () =>
                {
                    var ok = RunNetsh("advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound");
                    if (!ok)
                    {
                        Debug.WriteLine("RealFirewall: netsh failed to restore the firewall policy.");
                    }
                    return ok;
                },
                () => ApplyRestoredActions(policy, useSaved),
                () => IsOutboundAllowed(policy));

            if (!restored)
            {
                Debug.WriteLine("RealFirewall: the firewall policy still blocks outbound traffic after restore.");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RealFirewall: error while disabling: {ex.Message}");
            restored = false;
        }
        finally
        {
            // Dropped only after the restore, so a retry inside it can still use the original configuration.
            lock (_originalInboundActions) { _originalInboundActions.Clear(); }
        }

        if (restored)
        {
            try { File.Delete(OriginalProfilesPath); } catch (Exception ex) { Debug.WriteLine(ex); }
            RemoveOwnedRules();
        }
        else
        {
            // Not restored: the allow rules stay, or the PC would have no outbound connectivity at all.
            Debug.WriteLine("RealFirewall: policy not restored, keeping the application rules.");
        }
        return restored;
    }

    /// <summary>
    /// Order matters: 1. the netsh reset first, the only step resetting every profile at once, so a failed API write cannot leave one in default-deny.
    /// 2. API writes on top restore the user's inbound action and are the outbound fallback without netsh.
    /// 3. The policy is read back, and reset once more while a profile still blocks outbound. Delegates injected for the tests.
    /// </summary>
    internal static bool RestoreProfilePolicy(
        Func<bool> resetAllProfiles,
        Action applyCapturedActions,
        Func<bool> isOutboundAllowed)
    {
        resetAllProfiles();
        applyCapturedActions();

        if (isOutboundAllowed()) return true;

        // A profile whose API write failed may still be in default-deny: reset and apply once more before giving up.
        resetAllProfiles();
        applyCapturedActions();

        return isOutboundAllowed();
    }

    /// <summary>Outbound always "allow" (see <see cref="ResolveRestoredActions"/>); inbound action and on/off state go back to what the user had.</summary>
    private static void ApplyRestoredActions(dynamic? policy, bool useSaved)
    {
        if (policy == null) return;

        lock (_originalInboundActions)
        {
            // An owner that took over without enabling (or after a restart) still restores the user's state.
            if (_originalInboundActions.Count == 0 && useSaved && DataFolderSecurity.IsHardened) TryLoadProfiles(OriginalProfilesPath, _originalInboundActions);
            RestoreProfiles(policy, _originalInboundActions);
        }
    }

    internal static void RestoreProfiles(dynamic policy, Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> captured)
    {
        // Under a Group Policy override the captured on/off state is the policy's, not the user's local choice.
        var gpOverride = false;
        try { gpOverride = Convert.ToInt32(policy.LocalPolicyModifyState) == ModifyStateGpOverride; } catch { }
        foreach (var profile in ManagedProfiles)
        {
            var known = captured.TryGetValue(profile, out var c);
            var actions = ResolveRestoredActions(null, known ? c.Inbound : null);
            try { policy.DefaultOutboundAction[profile] = actions.Outbound; } catch { }
            try { policy.DefaultInboundAction[profile] = actions.Inbound; } catch { }
            // The enable switched every profile on; one the user had off (LAN games, shares) goes back off.
            if (known && !c.Enabled && !gpOverride) try { policy.FirewallEnabled[profile] = false; } catch { }
            // Not captured (older file, unreadable policy): back to the Windows default, the dialog on.
            try { policy.NotificationsDisabled[profile] = known && c.Quiet; } catch { }
        }
    }

    /// <summary>Read through the firewall API, not netsh, whose output is localized.</summary>
    private static bool IsOutboundAllowed(dynamic? policy)
    {
        if (policy != null)
        {
            try
            {
                foreach (var profile in ManagedProfiles)
                {
                    if (Convert.ToInt32(policy.DefaultOutboundAction[profile]) != ActionAllow)
                        return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"RealFirewall: could not read back the firewall policy: {ex.Message}");
            }
        }

        var output = RunNetshCapture("advfirewall show allprofiles firewallpolicy");
        return !string.IsNullOrWhiteSpace(output)
            && output.Contains("AllowOutbound", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOutboundBlocked(dynamic? policy)
    {
        if (policy == null) return false;
        try
        {
            foreach (var profile in ManagedProfiles)
            {
                if (Convert.ToInt32(policy.DefaultOutboundAction[profile]) != ActionBlock)
                    return false;
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Puts default-deny (and killswitch) back when something else changed it; true when it had to, <paramref name="blocking"/> false when that did not take (Group Policy).</summary>
    internal static bool RestoreIfTampered(bool killswitch, out bool blocking)
    {
        blocking = true;
        if (!IsAdmin || GetFwPolicy() is not { } policy) return false;
        if (!IsTampered(policy, killswitch)) return false;
        // A firewall reset deletes the core and self rules too; without them DNS and DHCP stay cut.
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        // Not done yet when Windows' firewall did not answer at the enable (autostart); turning protection off needs it.
        CaptureOriginalActions(policy);
        blocking = ApplyDefaultDenyPolicy();
        if (killswitch) SetKillswitch(true);
        return true;
    }

    /// <summary>True when default-deny is already live (e.g. kept by a shutdown handover while the boot enable failed); then adds the core rules and captures the user's state.</summary>
    internal static bool ClaimLiveDefaultDeny()
    {
        if (!IsAdmin || GetFwPolicy() is not { } policy) return false;
        if (!IsOutboundBlocked(policy) || !IsFilterEffective(policy)) return false;
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        CaptureOriginalActions(policy);
        return true;
    }

    /// <summary>A profile off or allowing outbound or inbound, or a killswitch rule gone; unreadable counts as unchanged, so a COM hiccup never raises a false alarm.</summary>
    internal static bool IsTampered(dynamic policy, bool killswitch)
    {
        try
        {
            foreach (var p in ManagedProfiles)
                if (Convert.ToInt32(policy.DefaultOutboundAction[p]) != ActionBlock
                    || Convert.ToInt32(policy.DefaultInboundAction[p]) != ActionBlock
                    || !Convert.ToBoolean(policy.FirewallEnabled[p])) return true;
            if (!killswitch) return false;
            foreach (var name in new[] { "GimboWall-Killswitch-BlockAll-Out", "GimboWall-Killswitch-BlockAll-In" })
            {
                try { if (!Convert.ToBoolean(policy.Rules.Item(name).Enabled)) return true; }
                catch { return true; } // Item throws when the rule was deleted
            }
            return false;
        }
        catch { return false; }
    }

    /// <summary>All Windows Firewall rules in one pass (expensive over COM), or null when unreadable.</summary>
    internal static List<Engine.FirewallRuleInfo>? ReadRules()
    {
        if (!IsAdmin || GetFwPolicy() is not { } policy) return null;
        var list = new List<Engine.FirewallRuleInfo>();
        try
        {
            foreach (dynamic rule in policy.Rules)
            {
                try
                {
                    string name = (string?)rule.Name ?? "";
                    string? app = (string?)rule.ApplicationName;
                    int direction = Convert.ToInt32(rule.Direction), action = Convert.ToInt32(rule.Action);
                    bool enabled = Convert.ToBoolean(rule.Enabled);
                    // Windows ships its rules with a resource group ("@FirewallAPI.dll,-25000", Store apps "@{...}").
                    bool builtIn = Optional(() => (string?)rule.Grouping)?.StartsWith('@') == true;
                    // Bound to a Store app or a service, so not open to any program.
                    bool scoped = !string.IsNullOrEmpty(Optional(() => (string?)rule.LocalAppPackageId)) || !string.IsNullOrEmpty(Optional(() => (string?)rule.serviceName));
                    list.Add(new Engine.FirewallRuleInfo(name, string.IsNullOrEmpty(app) ? null : app, direction == 2, action == ActionAllow, enabled, builtIn, scoped));
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RealFirewall: could not read the rules: {ex.Message}");
            return null;
        }
        return list;
    }

    // A property this rule type cannot report must not drop the rule from the self-check.
    private static string? Optional(Func<string?> read)
    {
        try { return read(); } catch { return null; }
    }

    /// <summary>Switches a foreign outbound allow rule off or on (never deletes it). Names are not unique, so the program must match too.</summary>
    public static bool SetForeignRuleEnabled(string name, string? appPath, bool enabled)
    {
        if (!IsAdmin || name.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase) || GetFwPolicy() is not { } policy) return false;
        var done = false;
        try
        {
            foreach (dynamic rule in policy.Rules)
            {
                try
                {
                    string? ruleName = (string?)rule.Name, app = (string?)rule.ApplicationName;
                    if (ruleName != name || !string.Equals(string.IsNullOrEmpty(app) ? null : app, appPath, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Convert.ToInt32(rule.Direction) != 2 || Convert.ToInt32(rule.Action) != ActionAllow) continue;
                    rule.Enabled = enabled;
                    done = true;
                }
                catch { }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        return done;
    }

    public static void EnsureSelfAllowed()
    {
        if (!IsAdmin) return;
        try
        {
            var selfExe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(selfExe) && File.Exists(selfExe))
            {
                ApplySingleAllow(selfExe);
            }

            var dir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                // Only our own two programs: any other GimboWall*.exe dropped next to them would get through.
                foreach (var name in new[] { "GimboWall.exe", "GimboWall.Service.exe" })
                {
                    var exe = Path.Combine(dir, name);
                    if (File.Exists(exe)) ApplySingleAllow(exe);
                }
            }
        }
        catch { }
    }

    // Shortcut: the Defender and SmartScreen rules are not watched, a deleted one comes back at the next enable.
    internal static readonly string[] CoreRuleNames =
    [
        "GimboWall-Allow-Core-DNS-UDP", "GimboWall-Allow-Core-DNS-TCP", "GimboWall-Allow-Core-DNS-DoH", "GimboWall-Allow-Core-DHCP-Out", "GimboWall-Allow-Core-DHCPv6-Out",
        "GimboWall-Allow-Core-NTP-Out", "GimboWall-Allow-Core-Loopback4-Out", "GimboWall-Allow-Core-Loopback4-In",
        "GimboWall-Allow-Core-Loopback6-Out", "GimboWall-Allow-Core-Loopback6-In",
    ];

    internal static bool AnyCoreRuleMissing(Func<string, bool> isOn) => CoreRuleNames.Any(name => !isOn(name));

    /// <summary>The allow rule of this program: events of its own exe are ignored, so nothing else would ever bring it back.</summary>
    internal static string? SelfRuleName(string? exePath) => string.IsNullOrEmpty(exePath) ? null : RuleName("Allow", exePath, inbound: false);

    /// <summary>For the self-check: a cleanup tool that deleted or switched off the DNS or DHCP rule would cut every connection.</summary>
    public static void RestoreMissingCoreRules()
    {
        if (!IsAdmin) return;
        if (SelfRuleName(Environment.ProcessPath) is { } self && !RuleIsOn(self)) EnsureSelfAllowed();
        if (AnyCoreRuleMissing(RuleIsOn)) EnsureCoreServicesAllowed();
        else ApplyWindowsServiceRules(missingOnly: true);
    }

    public static void EnsureCoreServicesAllowed()
    {
        if (!IsAdmin) return;
        try
        {
            // Bound to the services, so no program can tunnel data via DNS or NTP; the names stay so an update replaces the old open rules.
            AddFwServicePortRule("GimboWall-Allow-Core-DNS-UDP", "53", isUdp: true, "Dnscache");
            AddFwServicePortRule("GimboWall-Allow-Core-DNS-TCP", "53", isUdp: false, "Dnscache");
            // Encrypted DNS (DoH 443, DoT 853): with "encrypted only" and the Windows Update switch off, no name resolved at all.
            AddFwServicePortRule("GimboWall-Allow-Core-DNS-DoH", "443,853", isUdp: false, "Dnscache");
            AddFwServicePortRule("GimboWall-Allow-Core-DHCP-Out", "67", isUdp: true, "Dhcp");
            AddFwServicePortRule("GimboWall-Allow-Core-DHCPv6-Out", "547", isUdp: true, "Dhcp");
            AddFwServicePortRule("GimboWall-Allow-Core-NTP-Out", "123", isUdp: true, "W32Time");
            ApplyWindowsServiceRules();

            // Legacy rule names.
            RemoveRule("GimboWall-Allow-Core-Loopback-Out");
            RemoveRule("GimboWall-Allow-Core-Loopback-In");
            RemoveRule("GimboWall-Allow-Core-DHCP-Client-Out");

            AddFwIpRule("GimboWall-Allow-Core-Loopback4-Out", "127.0.0.0/8", outbound: true);
            AddFwIpRule("GimboWall-Allow-Core-Loopback4-In", "127.0.0.0/8", outbound: false);

            AddFwIpRule("GimboWall-Allow-Core-Loopback6-Out", "::1", outbound: true);
            AddFwIpRule("GimboWall-Allow-Core-Loopback6-In", "::1", outbound: false);

            // Defender and SmartScreen.
            EnsureDefenderServicesAllowed();
        }
        catch { }
    }

    /// <summary>The user's own rule counts more than the core allow: a missing NTP rule must not undo a block of SmartScreen.</summary>
    internal static bool LaysCoreAllow(string path, Func<string, bool>? hasOwnRule) => hasOwnRule?.Invoke(path) != true;

    private static void EnsureDefenderServicesAllowed()
    {
        try
        {
            var systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var smartScreen = Path.Combine(systemDir, "smartscreen.exe");
            if (File.Exists(smartScreen) && LaysCoreAllow(smartScreen, HasOwnRule))
            {
                ApplySingleAllow(smartScreen);
            }

            var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var defenderPlatform = Path.Combine(programData, "Microsoft", "Windows Defender", "Platform");
            if (Directory.Exists(defenderPlatform))
            {
                var latestVerDir = Directory.GetDirectories(defenderPlatform)
                    .OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();

                if (latestVerDir != null)
                {
                    foreach (var exeName in new[] { "MpDefenderCoreService.exe", "MsMpEng.exe", "NisSrv.exe", "MpCmdRun.exe" })
                    {
                        var exePath = Path.Combine(latestVerDir, exeName);
                        if (File.Exists(exePath))
                        {
                            ApplySingleAllow(exePath);
                        }
                    }
                }
            }

            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var winDef = Path.Combine(programFiles, "Windows Defender", "MsMpEng.exe");
            if (File.Exists(winDef))
            {
                ApplySingleAllow(winDef);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    public static void SetKillswitch(bool enable)
    {
        if (!IsAdmin) return;
        try
        {
            if (enable)
            {
                RemoveRule("GimboWall-Killswitch-BlockAll-Out");
                RemoveRule("GimboWall-Killswitch-BlockAll-In");
                AddGlobalBlockRule("GimboWall-Killswitch-BlockAll-Out", outbound: true);
                AddGlobalBlockRule("GimboWall-Killswitch-BlockAll-In", outbound: false);
                ProcessIdentity.TerminateAllNonSelfConnections();
            }
            else
            {
                RemoveRule("GimboWall-Killswitch-BlockAll-Out");
                RemoveRule("GimboWall-Killswitch-BlockAll-In");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    public static void AllowApp(string appPath, int pid = 0)
    {
        ApplyAppRule(appPath, Verdict.Allow, Verdict.Allow, pid);
    }

    public static void BlockApp(string appPath, int pid = 0, string? knownPfn = null)
    {
        ApplyAppRule(appPath, Verdict.Block, Verdict.Block, pid, knownPfn);
    }

    /// <param name="knownPfn">The package name saved with the rule or one-time allow, for a program that is not running (a Store
    /// app on another drive has none in its path). Only to take back a package allow: a backup can carry any name, so it never lays one.</param>
    public static void ApplyAppRule(string appPath, Verdict inVerdict, Verdict outVerdict, int pid = 0, string? knownPfn = null)
    {
        if (!IsAdmin) return;
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        var shared = SharesPackageRule(appPath);
        // Without a live process a SystemApps program's family name is its folder's.
        if (string.IsNullOrEmpty(pfn) && shared) PackagePath.TryGetSystemAppsFamilyName(appPath, out pfn);
        var (othersIn, othersOut) = shared ? OthersAllow(appPath, pfn) : (false, false);
        var takeBack = string.IsNullOrEmpty(pfn) && !string.IsNullOrEmpty(knownPfn) && (inVerdict != Verdict.Allow || outVerdict != Verdict.Allow);
        var (keepIn, keepOut) = takeBack ? OthersAllow(appPath, knownPfn!) : (true, true);
        var paths = GetCompanionBinaries(appPath);
        lock (_ruleLock)
        {
            if (!_active) return;
            foreach (var p in paths)
            {
                ApplySingleCustomRule(p, inVerdict, outVerdict);
            }
            if (!string.IsNullOrEmpty(pfn)) ApplyPackageRuleWithDirection(pfn, inVerdict, outVerdict, shared, othersIn, othersOut);
            else if (takeBack)
            {
                if (outVerdict != Verdict.Allow && !keepOut) RemoveRule(PackageRuleName("Allow", knownPfn!));
                if (inVerdict != Verdict.Allow && !keepIn) RemoveRule(PackageRuleName("Allow", knownPfn!) + "-in");
            }
        }

        if (inVerdict != Verdict.Allow && outVerdict != Verdict.Allow)
        {
            StopLiveTraffic(appPath, pid, pfn);
        }
    }

    private static void ApplySingleAllow(string appPath)
    {
        ApplySingleCustomRule(appPath, Verdict.Allow, Verdict.Allow);
    }

    private static void ApplySingleBlock(string appPath)
    {
        ApplySingleCustomRule(appPath, Verdict.Block, Verdict.Block);
    }

    private static void ApplySingleCustomRule(string appPath, Verdict inVerdict, Verdict outVerdict)
    {
        try
        {
            var allowOut = RuleName("Allow", appPath, inbound: false);
            var allowIn = RuleName("Allow", appPath, inbound: true);
            var blockOut = RuleName("Block", appPath, inbound: false);
            var blockIn = RuleName("Block", appPath, inbound: true);
            // Every rule, also from a restored backup, passes here: CanAllow and CanBlock keep svchost and Defender out
            // (BITS in svchost carries any program's data).
            // The kernel ("System") carries file sharing to a NAS. It also carries every program's SMB client and
            // HTTP.sys traffic, so its allow is held to the local subnet.
            var system = appPath.Equals("System", StringComparison.OrdinalIgnoreCase);
            var noAllow = !CanAllow(appPath);
            var noBlock = !CanBlock(appPath);

            if (outVerdict == Verdict.Allow && !noAllow)
            {
                RemoveRule(blockOut);
                AddAppRule(allowOut, appPath, outbound: true, allow: true, system ? "LocalSubnet" : null);
            }
            else
            {
                RemoveRule(allowOut);
                if (!noBlock) AddAppRule(blockOut, appPath, outbound: true, allow: false);
                else RemoveRule(blockOut);
            }

            if (inVerdict == Verdict.Allow && !noAllow)
            {
                RemoveRule(blockIn);
                AddAppRule(allowIn, appPath, outbound: false, allow: true, system ? "LocalSubnet" : null);
            }
            else
            {
                RemoveRule(allowIn);
                if (!noBlock) AddAppRule(blockIn, appPath, outbound: false, allow: false);
                else RemoveRule(blockIn);
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>A block on the bare path would beat the service-bound core rules (DNS, DHCP, NTP) and inbound RDP: never blocked or held, default-deny covers them.</summary>
    public static bool IsSharedServiceHost(string? appPath)
    {
        if (string.IsNullOrEmpty(appPath)) return false;
        if (appPath.Equals("System", StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            // Firewall rules expand %SystemRoot%, and a crafted backup may also spell svchost as a \\?\ path.
            // shortcut: 8.3 short names and links to svchost are not caught; compare file IDs if that is ever abused.
            var expanded = Environment.ExpandEnvironmentVariables(appPath);
            if (expanded.StartsWith(@"\\?\", StringComparison.Ordinal)) expanded = expanded[4..];
            var full = Path.GetFullPath(expanded);
            return full.Equals(SvchostPath, StringComparison.OrdinalIgnoreCase)
                || full.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "svchost.exe"), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Whether an allow becomes a Windows rule: never for svchost (it would open every hosted service), the kernel ("System") yes.</summary>
    public static bool CanAllow(string? appPath) =>
        !IsSharedServiceHost(appPath) || string.Equals(appPath, "System", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a block becomes a Windows rule: not for shared hosts (it would beat the core rules), not for Defender
    /// (it removes such rules as tampering, Behavior:Win32/WDBlockFirewallRule; default-deny still holds it).</summary>
    public static bool CanBlock(string? appPath) => !IsSharedServiceHost(appPath) && !IsDefenderProgram(appPath);

    /// <summary>The program's own outbound block is there and switched on.</summary>
    internal static bool HasBlock(string appPath) => RuleIsOn(RuleName("Block", appPath, inbound: false));

    /// <summary>Allowed by the core rules (Defender, SmartScreen) without a saved rule: never held or prompted for.</summary>
    public static bool HasCoreAllow(string? appPath) =>
        IsDefenderProgram(appPath) ||
        (!string.IsNullOrEmpty(appPath) && SamePath(appPath, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "smartscreen.exe")));

    private static bool SamePath(string a, string b)
    {
        try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(a)).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    /// <summary>Microsoft Defender's own programs (engine, platform updates, network inspection).</summary>
    public static bool IsDefenderProgram(string? appPath)
    {
        if (string.IsNullOrEmpty(appPath)) return false;
        try
        {
            var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(appPath));
            string[] roots =
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Defender"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender"),
            ];
            return roots.Any(r => full.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    /// <summary>SystemApps programs keep rules of their own but share one package rule (Search and the touch keyboard):
    /// a block of one must not cut the others. Each one's path rule blocks it; the package rule only ever allows.</summary>
    internal static bool SharesPackageRule(string appPath) => PackagePath.TryGetSystemAppsFamilyName(appPath, out _);

    /// <summary>Whether another saved rule of the package allows a direction (program, family name, inbound): set by the engine.</summary>
    internal static Func<string, string, bool, bool>? OtherAllowsPackage { get; set; }

    private static (bool In, bool Out) OthersAllow(string appPath, string pfn) => string.IsNullOrEmpty(pfn) || OtherAllowsPackage is not { } others
        ? (false, false)
        : (others(appPath, pfn, true), others(appPath, pfn, false));

    /// <param name="onlyAllow">Lays no package block; a direction that is not allowed keeps the package allow only while
    /// another program of the package allows it (<paramref name="othersIn"/>, <paramref name="othersOut"/>).</param>
    private static void ApplyPackageRuleWithDirection(string pfn, Verdict inVerdict, Verdict outVerdict, bool onlyAllow = false, bool othersIn = false, bool othersOut = false)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        if (!ProcessIdentity.TryGetPackageSid(pfn, out var sid) || string.IsNullOrEmpty(sid))
        {
            // AppContainer rules need an AppContainer SID (S-1-15-2-...); full-trust Centennial packages (e.g. WhatsApp Desktop) go by path rules.
            return;
        }

        if (outVerdict == Verdict.Allow)
        {
            RemoveRule(block);
            AddPackageRule(allow, sid, outbound: true, allow: true);
        }
        else if (!onlyAllow)
        {
            RemoveRule(allow);
            AddPackageRule(block, sid, outbound: true, allow: false);
        }
        else if (!othersOut)
        {
            RemoveRule(allow);
        }

        if (inVerdict == Verdict.Allow)
        {
            RemoveRule(block + "-in");
            AddPackageRule(allow + "-in", sid, outbound: false, allow: true);
        }
        else if (!onlyAllow)
        {
            RemoveRule(allow + "-in");
            AddPackageRule(block + "-in", sid, outbound: false, allow: false);
        }
        else if (!othersIn)
        {
            RemoveRule(allow + "-in");
        }
    }

    /// <summary>Pending block while the user is asked: Store apps leak on open sockets and get their TCP torn down; Win32 apps not, it crashes tools waiting on the prompt.</summary>
    public static void HoldApp(string appPath, int pid = 0)
    {
        if (!IsAdmin || IsSharedServiceHost(appPath)) return;
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        // A package block would also cut off a program of the package that runs on a one-time allow.
        var siblingAllowed = OthersAllow(appPath, pfn) is (true, _) or (_, true);
        lock (_ruleLock)
        {
            if (!_active) return;
            if (!string.IsNullOrEmpty(pfn) && !SharesPackageRule(appPath) && !siblingAllowed)
                ApplyPackageBlock(pfn);
            ApplySingleBlock(appPath);
        }
    }

    /// <summary>Terminates helper processes (e.g. WebView2/Edge) of blocked apps.</summary>
    private static void StopLiveTraffic(string appPath, int pid, string? pfn)
    {
        if (string.IsNullOrEmpty(pfn)) return;
        HostAppResolver.TerminateHelpers(appPath);
    }

    /// <summary>Up to 3.2.3 a SystemApps program's rule also went to every program of its folder: those without a rule of their own lose it.</summary>
    /// <param name="keep">Programs whose rules stay: their own rule, or one being laid right now.</param>
    public static void RemoveSystemAppsFolderRules(string appPath, Func<string, bool> keep)
    {
        if (!IsAdmin || !PackagePath.TryGetSystemAppsFamilyName(appPath, out var family)) return;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps", family);
        string[] exes;
        try { exes = Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly); }
        catch { return; }
        lock (_ruleLock)
        {
            foreach (var exe in exes)
            {
                if (exe.Equals(Path.GetFullPath(appPath), StringComparison.OrdinalIgnoreCase) || keep(exe)) continue;
                foreach (var kind in new[] { "Allow", "Block" })
                {
                    RemoveRule(RuleName(kind, exe, inbound: false));
                    RemoveRule(RuleName(kind, exe, inbound: true));
                }
            }
        }
    }

    /// <summary>The package allow of a direction stays while another program of the package allows it.</summary>
    public static void RemoveApp(string appPath, int pid = 0, string? knownPfn = null)
    {
        // The package rule was laid from the live process; without it a SystemApps app or a Store app on another drive
        // has no family name in its path, so the name saved with the rule or the one-time allow, or the SystemApps folder's, stands in.
        // Not the other drive's folder name: any user may create X:\WindowsApps and borrow a family by it.
        if (!ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn))
            pfn = !string.IsNullOrEmpty(knownPfn) ? knownPfn
                : PackagePath.TryGetSystemAppsFamilyName(appPath, out var sys) ? sys : "";
        var (othersIn, othersOut) = OthersAllow(appPath, pfn);
        // A sibling on a one-time allow of its own keeps it until it ends.
        var paths = WithoutOwnRules(appPath, GetCompanionBinaries(appPath), HasOnceAllow);
        lock (_ruleLock)
        {
            foreach (var p in paths)
            {
                try
                {
                    RemoveRule(RuleName("Allow", p, inbound: false));
                    RemoveRule(RuleName("Allow", p, inbound: true));
                    RemoveRule(RuleName("Block", p, inbound: false));
                    RemoveRule(RuleName("Block", p, inbound: true));
                }
                catch { }
            }
            if (!string.IsNullOrEmpty(pfn)) RemovePackageRules(pfn, othersIn, othersOut);
        }
    }

    /// <summary>
    /// On turning protection off and on uninstall, so no blocked program is left behind. Core rules stay (the recovery script
    /// keeps them too): removing them breaks apps that talk to localhost even with the normal configuration back.
    /// </summary>
    public static int RemoveOwnedRules()
    {
        // Under the rule lock: a rule change still in flight would otherwise re-add its rule afterwards.
        lock (_ruleLock)
        {
            var removed = 0;
            try
            {
                var policy = GetFwPolicy();
                if (policy != null)
                {
                    var names = new List<string>();
                    foreach (dynamic rule in policy.Rules)
                    {
                        try
                        {
                            var name = (string?)rule.Name;
                            if (IsRemovableOwnedRule(name))
                                names.Add(name!);
                        }
                        catch { }
                    }
                    foreach (var name in names)
                    {
                        try { policy.Rules.Remove(name); removed++; } catch { }
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex); }

            if (removed == 0)
            {
                removed = RemoveOwnedRulesViaPowerShell();
            }
            return removed;
        }
    }

    /// <summary>Core rules stay: Windows 11 needs an explicit allow for localhost traffic, or apps talking to localhost lose it.</summary>
    internal static bool IsRemovableOwnedRule(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (!name.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase)) return false;
        return !IsCoreRule(name);
    }

    /// <summary>A core service rule. Program rules always carry the tag, so "Core-Updater.exe" or "dotnet-core-uninstall.exe" never match.</summary>
    private static bool IsCoreRule(string name)
        => name.StartsWith(CoreRulePrefix, StringComparison.OrdinalIgnoreCase) && !name.Contains(RuleTagSeparator);

    private static int RemoveOwnedRulesViaPowerShell()
    {
        var output = RunPowerShellCapture(
            "$r = Get-NetFirewallRule -DisplayName 'GimboWall-*' -ErrorAction SilentlyContinue | " +
            $"Where-Object {{ $_.DisplayName -notlike '{CoreRulePrefix}*' -or $_.DisplayName -like '*{RuleTagSeparator}*' }}; " +
            "if ($r) { $n = @($r).Count; $r | Remove-NetFirewallRule -ErrorAction SilentlyContinue; $n } else { 0 }",
            // Hundreds of rules take longer than a query: cut off halfway, the rest would keep programs blocked after turning off.
            timeoutMs: 180000);
        return int.TryParse(output?.Trim(), out var count) ? count : 0;
    }

    /// <summary>Rules of older versions: bare executable names (collided between programs), short tags (<see cref="IsShortTagRule"/>) and WebView2 allows (<see cref="IsWebView2AllowRule"/>).</summary>
    private static void RemoveLegacyRules()
    {
        try
        {
            var policy = GetFwPolicy();
            if (policy == null) return;
            var names = new List<string>();
            foreach (dynamic rule in policy.Rules)
            {
                try
                {
                    var name = (string?)rule.Name;
                    if (string.IsNullOrEmpty(name)) continue;
                    if (IsWebView2AllowRule(name)) { names.Add(name); continue; }
                    if (!name.StartsWith(RulePrefix + "Allow-", StringComparison.OrdinalIgnoreCase) &&
                        !name.StartsWith(RulePrefix + "Block-", StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsShortTagRule(name)) { names.Add(name); continue; } // re-created with the longer tag right after
                    if (name.Contains(RuleTagSeparator)) continue;            // current naming scheme
                    if (name.Contains("-Pkg-", StringComparison.OrdinalIgnoreCase)) continue; // package rules
                    if (IsCoreRule(name)) continue;
                    names.Add(name);
                }
                catch { }
            }
            foreach (var name in names)
            {
                try { policy.Rules.Remove(name); } catch { }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>Older versions allowed the shared WebView2 runtime for every program; now dropped on start, ConnectionMonitor allows it again for allowed host apps.</summary>
    internal static bool IsWebView2AllowRule(string? name)
        => name != null && name.StartsWith($"{RulePrefix}Allow-msedgewebview2{RuleTagSeparator}", StringComparison.OrdinalIgnoreCase);

    private static readonly Type? FwPolicyType =Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
    private static readonly Type? FwRuleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
    private static dynamic? _cachedPolicy;
    private static readonly object _policyLock = new();

    private static dynamic? GetFwPolicy()
    {
        try
        {
            if (_cachedPolicy != null) return _cachedPolicy;
            lock (_policyLock)
            {
                if (_cachedPolicy != null) return _cachedPolicy;
                if (FwPolicyType != null)
                {
                    _cachedPolicy = Activator.CreateInstance(FwPolicyType);
                }
                return _cachedPolicy;
            }
        }
        catch
        {
            return null;
        }
    }

    private static void RemoveRule(string name)
    {
        if (!MayExist(name, forget: true)) return;
        try
        {
            dynamic? policy = GetFwPolicy();
            if (policy != null)
            {
                policy.Rules.Remove(name);
            }
        }
        catch { }
    }

    /// <summary><paramref name="configure"/> sets what is special to the rule; false when the firewall API is unavailable or refused it.</summary>
    private static bool TryAddComRule(string name, bool outbound, bool allow, Action<dynamic> configure)
    {
        try
        {
            if (FwRuleType != null && GetFwPolicy() is { } policy && Activator.CreateInstance(FwRuleType) is { } created)
            {
                dynamic rule = created;
                if (MayExist(name, forget: true)) try { policy.Rules.Remove(name); } catch { }
                rule.Name = name;
                configure(rule);
                rule.Action = allow ? 1 : 0; // 1 = Allow, 0 = Block
                rule.Direction = outbound ? 2 : 1; // 2 = Out, 1 = In
                rule.Profiles = 0x7FFFFFFF;
                rule.Enabled = true;
                policy.Rules.Add(rule);
                Remember(name);
                lock (_ruleLock) _laidRuleNames?.Add(name);
                return true;
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        return false;
    }

    private static void AddAppRule(string name, string appPath, bool outbound, bool allow, string? remoteAddresses = null)
        => TryAddComRule(name, outbound, allow, r =>
        {
            r.ApplicationName = appPath;
            if (remoteAddresses != null) r.RemoteAddresses = remoteAddresses;
        });

    private static void AddGlobalBlockRule(string name, bool outbound)
    {
        if (TryAddComRule(name, outbound, allow: false, _ => { })) return;

        var dir = outbound ? "out" : "in";
        RunNetsh($"advfirewall firewall add rule name=\"{name}\" dir={dir} action=block enable=yes profile=any");
    }

    private static void AddFwIpRule(string name, string ipAddresses, bool outbound)
    {
        if (TryAddComRule(name, outbound, allow: true, r => r.RemoteAddresses = ipAddresses)) return;

        var dir = outbound ? "out" : "in";
        if (RunNetsh($"advfirewall firewall add rule name=\"{name}\" dir={dir} action=allow remoteip=\"{ipAddresses}\" enable=yes profile=any"))
            return;

        var psDir = outbound ? "Outbound" : "Inbound";
        RunPowerShell($"New-NetFirewallRule -DisplayName '{EscapePs(name)}' -Direction {psDir} -Action Allow -RemoteAddress '{EscapePs(ipAddresses)}' -Profile Any -ErrorAction SilentlyContinue | Out-Null");
    }

    private static string SvchostPath => Path.Combine(Environment.SystemDirectory, "svchost.exe");

    // Windows services in svchost that never prompt (one svchost rule would open them all), so each gets its own web rule.
    internal static readonly string[] AlwaysWebServices = { "CryptSvc", "NlaSvc", "netprofm" }; // certificate checks, "internet available"
    internal static readonly string[] AccountServices = { "wlidsvc", "TokenBroker", "WpnService" };
    // Windows Update and BITS connect with the user's token, so a rule bound to their service never matches: the switch opens
    // web ports for all of svchost (BITS already carries any program's data). These service-bound rules from 2.1.3 are only removed.
    private static readonly string[] LegacyUpdateServices = { "wuauserv", "UsoSvc", "DoSvc", "BITS", "InstallService" };
    internal static readonly string WindowsUpdateRuleName = CoreRulePrefix + "Web-svchost";

    internal static string WebServiceRuleName(string service) => $"{CoreRulePrefix}Web-{service}";

    private static readonly object WindowsServiceRuleLock = new();

    /// <summary>Set by the app to its live switches: after a failed save the file still holds the old ones, and the self-check
    /// and every enable would lay those again. The service has none and follows the file. Returns null while unknown (settings.json
    /// unreadable), then the rules stay as they are.</summary>
    public static Func<(bool WindowsUpdate, bool Account)?>? WindowsServiceSwitches { get; set; }

    internal static (bool WindowsUpdate, bool Account)? CurrentWindowsServiceSwitches() => WindowsServiceSwitches is { } live ? live() : FromFile();

    /// <summary>Web access (TCP 80/443) per service, all of svchost with the Windows Update switch; <paramref name="missingOnly"/>: the self-check only restores deleted rules.</summary>
    public static void ApplyWindowsServiceRules(bool missingOnly = false)
    {
        if (!IsAdmin) return;
        // Read inside the lock: of two quick clicks, or a click during the enable, the last run applies the latest switch.
        lock (WindowsServiceRuleLock)
        {
            if (CurrentWindowsServiceSwitches() is not { } switches) return;
            var (windowsUpdate, account) = switches;
            foreach (var (name, service, on) in WindowsServiceRulePlan(windowsUpdate, account))
            {
                if (!on) RemoveRule(name);
                else if (!missingOnly || !RuleIsOn(name)) AddFwServicePortRule(name, "80,443", isUdp: false, service);
            }
        }
    }

    private static (bool, bool)? FromFile()
    {
        var settings = GimboWall.Common.Settings.AppSettings.Load();
        return settings.LoadFailed ? null : (settings.AllowWindowsUpdate, settings.AllowMicrosoftAccount);
    }

    /// <summary>Every Windows service web rule, with its service (null: all of svchost) and whether the switches want it.</summary>
    internal static IEnumerable<(string Name, string? Service, bool On)> WindowsServiceRulePlan(bool windowsUpdate, bool account)
    {
        foreach (var s in AlwaysWebServices) yield return (WebServiceRuleName(s), s, true);
        foreach (var s in AccountServices) yield return (WebServiceRuleName(s), s, account);
        foreach (var s in LegacyUpdateServices) yield return (WebServiceRuleName(s), s, false);
        yield return (WindowsUpdateRuleName, null, windowsUpdate);
    }

    /// <summary>Present and switched on: a rule turned off in wf.msc cuts as much as a deleted one.</summary>
    private static bool RuleIsOn(string name)
    {
        try
        {
            if (GetFwPolicy() is not { } policy) return false;
            object? rule = policy.Rules.Item(name);
            return rule is not null && (bool)((dynamic)rule).Enabled;
        }
        catch { return false; } // Item throws for a missing rule
    }

    /// <summary>Outbound allow for remote ports from svchost, limited to one Windows service unless service is null.</summary>
    private static void AddFwServicePortRule(string name, string ports, bool isUdp, string? service)
    {
        if (TryAddComRule(name, outbound: true, allow: true, r =>
            {
                r.ApplicationName = SvchostPath;
                if (service != null) r.serviceName = service;
                r.Protocol = isUdp ? 17 : 6; // 17 = UDP, 6 = TCP; before the ports
                r.RemotePorts = ports;
            }))
            return;

        RunNetsh(ServicePortRuleNetshArgs(name, ports, isUdp, service));
    }

    internal static string ServicePortRuleNetshArgs(string name, string ports, bool isUdp, string? service)
        => $"advfirewall firewall add rule name=\"{name}\" dir=out action=allow program=\"{SvchostPath}\"{(service != null ? $" service={service}" : "")} " +
           $"protocol={(isUdp ? "UDP" : "TCP")} remoteport={ports} enable=yes profile=any";

    /// <summary>Git's network programs when <paramref name="appPath"/> is one of its git.exe. Only those lead: allowing ssh.exe,
    /// curl.exe or git-remote-https.exe alone must not open a blocked Git, nor blocking one of them block an allowed Git.</summary>
    internal static string[]? GitCompanions(string appPath)
    {
        if (!appPath.Contains(@"\Git\", StringComparison.OrdinalIgnoreCase) && !appPath.Contains(@"/Git/", StringComparison.OrdinalIgnoreCase))
            return null;
        var full = Path.GetFullPath(appPath);
        var dir = Path.GetDirectoryName(full);
        var cur = dir != null ? new DirectoryInfo(dir) : null;
        while (cur != null && cur.Parent != null)
        {
            // Not libexec\git-core: that also sits in mingw64, which would make mingw64 the root.
            if (cur.Name.Equals("Git", StringComparison.OrdinalIgnoreCase) ||
                Directory.Exists(Path.Combine(cur.FullName, "cmd")) && Directory.Exists(Path.Combine(cur.FullName, "mingw64")))
            {
                var root = cur.FullName;
                string[] candidates =
                [
                    Path.Combine(root, "cmd", "git.exe"),
                    Path.Combine(root, "bin", "git.exe"),
                    Path.Combine(root, "mingw64", "bin", "git.exe"),
                    Path.Combine(root, "mingw64", "bin", "curl.exe"),
                    Path.Combine(root, "mingw64", "libexec", "git-core", "git-remote-https.exe"),
                    Path.Combine(root, "mingw64", "libexec", "git-core", "git-remote-http.exe"),
                    Path.Combine(root, "mingw64", "libexec", "git-core", "git-remote-ftp.exe"),
                    Path.Combine(root, "mingw64", "libexec", "git-core", "git-remote-ftps.exe"),
                    Path.Combine(root, "usr", "bin", "ssh.exe"),
                    Path.Combine(root, "usr", "bin", "curl.exe"),
                ];
                return candidates.Take(3).Contains(full, StringComparer.OrdinalIgnoreCase) ? candidates : null;
            }
            cur = cur.Parent;
        }
        return null;
    }

    /// <summary>Those of the programs that have a rule. Read in one pass: asking for a missing rule costs ~40 ms, and a package can hold over a hundred programs.</summary>
    private static IEnumerable<string> WithRule(List<string> exes)
    {
        if (exes.Count == 0) return [];
        var known = _knownRuleNames; // during the enable
        if (known == null)
        {
            if (GetFwPolicy() is not { } policy || ReadRuleNames(policy) is not List<string> names) return [];
            known = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        }
        lock (known) return ProgramsWithRule(exes, known.Contains);
    }

    internal static List<string> ProgramsWithRule(IEnumerable<string> exes, Func<string, bool> exists) =>
        exes.Where(exe => exists(RuleName("Allow", exe, inbound: false)) || exists(RuleName("Allow", exe, inbound: true))
            || exists(RuleName("Block", exe, inbound: false)) || exists(RuleName("Block", exe, inbound: true))).ToList();

    private static List<string> GetCompanionBinaries(string appPath)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { appPath };
        try
        {
            // Only an installed Git: in a user-writable folder anyone could drop an ssh.exe or curl.exe to ride along.
            // shortcut: a per-user Git (%LocalAppData%\Programs\Git) gets no companions, they ask on their own.
            if (GitCompanions(appPath) is { } companions && IsUnderProgramFiles(Path.GetDirectoryName(Path.GetDirectoryName(companions[0]))!))
            {
                foreach (var c in companions)
                {
                    if (File.Exists(c)) result.Add(c);
                }
            }
            // The shared WebView2 runtime is no companion: a block or removal would hit every host app.
        }
        catch { }

        if (PackagePath.TryGetPackageDir(appPath, out var packageDir))
        {
            try
            {
                if (Directory.Exists(packageDir))
                    foreach (var exe in Directory.GetFiles(packageDir, "*.exe", SearchOption.TopDirectoryOnly))
                        result.Add(exe);
                // Deeper ones and those of another installed version get a rule only when they connect (ReenforceAllow): such a
                // rule must follow the package's verdict, or a block would leave its allow.
                var others = PackagePath.OtherVersionDirs(packageDir).Append(packageDir).Where(Directory.Exists)
                    .SelectMany(dir => Directory.EnumerateFiles(dir, "*.exe", new EnumerationOptions { RecurseSubdirectories = true }))
                    .Where(exe => !result.Contains(exe)).ToList();
                result.UnionWith(WithRule(others));
            }
            catch { }
        }
        else if (Rules.RuleStore.StableWebViewPath(appPath) != null)
        {
            try
            {
                // An older WebView2 version stays while programs still run on it.
                var versions = Path.GetDirectoryName(Path.GetDirectoryName(appPath))!;
                result.UnionWith(WithRule(Directory.GetDirectories(versions)
                    .Select(dir => Path.Combine(dir, Path.GetFileName(appPath))).Where(exe => !result.Contains(exe) && File.Exists(exe)).ToList()));
            }
            catch { }
        }

        if (Rules.RuleStore.IsUnder(appPath, Rules.RuleStore.DefenderPlatformRoot))
        {
            try
            {
                var dir = Path.GetDirectoryName(appPath);
                if (dir != null && Directory.Exists(dir))
                {
                    foreach (var exe in Directory.GetFiles(dir, "*.exe"))
                        result.Add(exe);
                }
            }
            catch { }
        }

        return WithoutOwnRules(appPath, result, HasOwnRule);
    }

    /// <summary>Inside (not equal to) Program Files or Program Files (x86), which only admins can write.</summary>
    internal static bool IsUnderProgramFiles(string path)
    {
        string full;
        try { full = Path.GetFullPath(path); }
        catch { return false; }
        return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(Environment.GetFolderPath)
            .Any(dir => dir.Length > 0 && full.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a program has a saved rule of its own; set by the engine that owns the rule store.</summary>
    internal static Func<string, bool>? HasOwnRule { get; set; }

    /// <summary>Whether a program runs on a one-time allow; set by the engine that owns it.</summary>
    internal static Func<string, bool>? HasOnceAllow { get; set; }

    /// <summary>Allowing or removing git.exe must not undo the user's own block of Git's curl.exe or allow of its ssh.exe.</summary>
    internal static List<string> WithoutOwnRules(string appPath, IEnumerable<string> paths, Func<string, bool>? hasOwnRule)
        => paths.Where(p => hasOwnRule == null || p.Equals(appPath, StringComparison.OrdinalIgnoreCase) || !hasOwnRule(p)).ToList();

    private static void ApplyPackageBlock(string pfn)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        RemoveRule(allow);
        RemoveRule(allow + "-in");
        if (ProcessIdentity.TryGetPackageSid(pfn, out var sid) && !string.IsNullOrEmpty(sid))
        {
            AddPackageRule(block, sid, outbound: true, allow: false);
            AddPackageRule(block + "-in", sid, outbound: false, allow: false);
        }
    }

    private static void RemovePackageRules(string pfn, bool keepAllowIn = false, bool keepAllowOut = false)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        if (!keepAllowOut) RemoveRule(allow);
        if (!keepAllowIn) RemoveRule(allow + "-in");
        RemoveRule(block);
        RemoveRule(block + "-in");
    }

    private static string PackageRuleName(string kind, string pfn) => $"GimboWall-{kind}-Pkg-{pfn}";

    private static bool AddPackageRule(string name, string packageId, bool outbound, bool allow)
    {
        if (string.IsNullOrWhiteSpace(packageId) || !packageId.StartsWith("S-1-15-2-", StringComparison.OrdinalIgnoreCase))
            return false;

        return TryAddComRule(name, outbound, allow, r => r.LocalAppPackageId = packageId);
    }

    private static string EscapePs(string value) => value.Replace("'", "''");

    /// <summary>Elevated PowerShell would load modules from the user's Documents first (a planted NetSecurity runs as admin) and honour the user's .NET profiler.</summary>
    private static void UseSystemModulesOnly(ProcessStartInfo psi)
    {
        psi.Environment["PSModulePath"] = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules");
        psi.Environment.Remove("COR_ENABLE_PROFILING");
        psi.Environment.Remove("COR_PROFILER");
        psi.Environment.Remove("COR_PROFILER_PATH");
    }

    private static bool RunPowerShell(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SystemTools.PowerShell,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            UseSystemModulesOnly(psi);
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(command);
            using var p = Process.Start(psi);
            if (p == null) return false;
            if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return false; }
            return p.ExitCode == 0;
        }
        catch { return false; }
    }

    private static bool RunNetsh(string args)
    {
        try
        {
            var psi = new ProcessStartInfo(SystemTools.Netsh, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(psi)!;
            if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } return false; }
            return p.ExitCode == 0;
        }
        catch { return false; }
    }

    private static string? RunNetshCapture(string args)
    {
        try
        {
            var psi = new ProcessStartInfo(SystemTools.Netsh, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            return SystemTools.RunCapture(psi, 8000);
        }
        catch { return null; }
    }

    private static string? RunPowerShellCapture(string command, int timeoutMs = 20000)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SystemTools.PowerShell,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            UseSystemModulesOnly(psi);
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(command);
            return SystemTools.RunCapture(psi, timeoutMs);
        }
        catch { return null; }
    }
}

