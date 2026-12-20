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

    /// <summary>
    /// Prefix of the rules that keep the core services working (DNS, DHCP and NTP of
    /// the Windows services, and loopback).
    /// </summary>
    private const string CoreRulePrefix = RulePrefix + "Allow-Core-";

    /// <summary>
    /// Inbound action and on/off state per profile captured before GimboWall switched the
    /// machine to default-deny, so the original configuration can be restored. Also kept in
    /// original-profiles.json, so the next owner after a handover restores it too. The outbound
    /// action is not captured on purpose: "block everything" is the state GimboWall applies
    /// itself, so it can never be treated as the user's own configuration.
    /// </summary>
    private static readonly Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> _originalInboundActions = new();

    /// <summary>
    /// Serializes the per-application rule changes. Each one removes and re-adds
    /// rules, and two of them interleaved from different threads could leave an
    /// allow and a block rule for the same program behind.
    /// </summary>
    private static readonly object _ruleLock = new();

    /// <summary>
    /// Set while an engine in this process owns the firewall. Checked under <see cref="_ruleLock"/>,
    /// so a rule change still in flight cannot re-add a rule after Disable removed them all.
    /// </summary>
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

    /// <summary>
    /// Stable per-path tag. Rule names must be unique per executable, otherwise two
    /// different programs with the same file name (chrome.exe, setup.exe, host.exe...)
    /// overwrite each other's Windows Firewall rule.
    /// </summary>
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

    /// <summary>
    /// Switches the machine-wide firewall policy to default-deny in the order that
    /// keeps the host connected: first the core rules and the application allow rules
    /// are provisioned while outbound traffic is still allowed, and only then the
    /// policy is switched. Applying the block first would cut the connectivity of
    /// every program whose allow rule has not been re-created yet, which reads as a
    /// temporary loss of the internet connection on every start of the protection.
    /// </summary>
    /// <param name="provisionRules">Re-creates the application allow rules that must be in place before the default-deny starts.</param>
    public static bool TryEnableBlockAll(Action? provisionRules = null)
    {
        lock (_ruleLock) _active = true;
        try { return EnableDefaultDeny(PrepareDefaultDenyRules, provisionRules ?? (() => { }), ApplyDefaultDenyPolicy); }
        finally { SetKnownRuleNames(null); }
    }

    // The rule names in the firewall while the enable provisions its rules. Each remove costs about 20 ms, also for a
    // missing rule, and after a stop none of the app rules exist: skipping those removes makes the enable ~3x faster.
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
        var names = new List<string>();
        try
        {
            foreach (dynamic rule in policy.Rules)
            {
                try { if ((string?)rule.Name is { Length: > 0 } n) names.Add(n); } catch { }
            }
            SetKnownRuleNames(names);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>
    /// Enable sequence with injectable steps so the ordering is covered by tests.
    /// The preparation and the rule provisioning run while outbound traffic is still
    /// allowed, and a failed preparation never switches the policy, so the machine
    /// cannot end up in the default-deny state without its allow rules.
    /// </summary>
    internal static bool EnableDefaultDeny(Func<bool> prepareRules, Action provisionRules, Func<bool> applyDefaultDeny)
    {
        if (!prepareRules()) return false;
        provisionRules();
        return applyDefaultDeny();
    }

    /// <summary>
    /// Prepares the switch to default-deny: captures the policy the user had, removes
    /// the legacy rule names and provisions GimboWall itself and the core services
    /// (DNS, DHCP, NTP, loopback and Defender). The firewall
    /// policy is not touched here, so nothing is cut yet.
    /// </summary>
    internal static bool PrepareDefaultDenyRules()
    {
        if (!IsAdmin) return false;

        var policy = GetFwPolicy();
        if (policy != null)
        {
            CaptureOriginalActions(policy);
        }

        // Legacy per-application rules are dropped first so they cannot keep blocking
        // programs after the naming scheme changed.
        RemoveLegacyRules();
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        if (policy != null) SnapshotRuleNames(policy);
        return true;
    }

    /// <summary>
    /// Switches every profile on and to "block inbound, block outbound". Returns false when
    /// that does not really filter, e.g. Group Policy keeps the firewall off.
    /// </summary>
    internal static bool ApplyDefaultDenyPolicy()
    {
        if (!IsAdmin) return false;

        var policy = GetFwPolicy();
        if (policy != null)
        {
            ApplyProfileActions(policy, ActionBlock, ActionBlock);
        }

        var ok = RunNetsh("advfirewall set allprofiles firewallpolicy blockinbound,blockoutbound");
        // The firewall API writes above swallow their errors, so a failed netsh only
        // counts as success when the policy reads back as blocking on every profile.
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

    /// <summary>
    /// The firewall is on in every profile and the local settings count. An unreadable policy
    /// counts as effective, like in <see cref="RestoreIfTampered(bool, out bool)"/>.
    /// </summary>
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
        CaptureProfiles(policy, into);
        if (savedPath != null && !blocked) SaveProfiles(savedPath, into);
    }

    internal static string OriginalProfilesPath => Path.Combine(DataFolderSecurity.DataDirectory, "original-profiles.json");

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

    /// <summary>
    /// Actions to restore for a firewall profile.
    ///
    /// The outbound action is always "allow". The captured value cannot be trusted:
    /// when GimboWall did not shut down cleanly the machine was still in the
    /// default-deny state it had applied itself, and restoring that would leave the
    /// host without connectivity as soon as the application rules are removed.
    /// </summary>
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

    /// <summary>
    /// Restores the firewall policy captured on enable and verifies the result.
    /// Returns false when the machine could not be restored, which leaves the host
    /// without outbound connectivity and must be surfaced to the user.
    /// </summary>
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
            // The capture is dropped only when the restore is over, so a retry
            // inside the restore can still use the original configuration.
            lock (_originalInboundActions) { _originalInboundActions.Clear(); }
        }

        if (restored)
        {
            try { File.Delete(OriginalProfilesPath); } catch (Exception ex) { Debug.WriteLine(ex); }
            RemoveOwnedRules();
        }
        else
        {
            // The policy could not be restored, so the allow rules are kept: without
            // them the machine would be left with no outbound connectivity at all.
            Debug.WriteLine("RealFirewall: policy not restored, keeping the application rules.");
        }
        return restored;
    }

    /// <summary>
    /// Restores the machine-wide firewall policy.
    ///
    /// The order of the steps matters:
    ///
    /// 1. The netsh reset goes first because it is the only step that resets every
    ///    profile at once. A profile whose firewall API write fails afterwards can
    ///    never stay in the default-deny state it had while the protection was on.
    /// 2. The firewall API writes go on top of it. They restore the inbound action
    ///    the user had configured and act as the outbound fallback when netsh is
    ///    not available.
    /// 3. The effective policy is read back instead of trusting the commands. When
    ///    a profile still blocks outbound traffic the reset is applied once more.
    ///
    /// The delegates are injected so the order can be covered by tests.
    /// </summary>
    internal static bool RestoreProfilePolicy(
        Func<bool> resetAllProfiles,
        Action applyCapturedActions,
        Func<bool> isOutboundAllowed)
    {
        resetAllProfiles();
        applyCapturedActions();

        if (isOutboundAllowed()) return true;

        // A profile whose firewall API write failed may still be in the
        // default-deny state, so the reset and the captured actions are applied
        // once more before giving up.
        resetAllProfiles();
        applyCapturedActions();

        return isOutboundAllowed();
    }

    /// <summary>
    /// Applies the actions the machine had before GimboWall switched it to
    /// default-deny.
    ///
    /// The outbound action is always "allow". The captured value cannot be trusted:
    /// when GimboWall did not shut down cleanly the machine was still in the
    /// default-deny state it had applied itself, and restoring that would leave the
    /// host without connectivity as soon as the application rules are removed.
    ///
    /// The inbound action and the on/off state are the ones the user had configured, so
    /// the machine goes back to the configuration it had before GimboWall touched it.
    /// </summary>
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

    /// <summary>
    /// Verifies that the outbound action is really "allow". The check reads the policy
    /// through the firewall API instead of parsing the netsh output, which is localized
    /// on non-English Windows installations.
    /// </summary>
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

    /// <summary>
    /// Self-check: puts the default-deny (and the killswitch) back when something outside
    /// Gimbo Wall changed it. Returns true when it had to; <paramref name="blocking"/> is false
    /// when the restore did not take (Group Policy keeps the firewall off).
    /// </summary>
    internal static bool RestoreIfTampered(bool killswitch, out bool blocking)
    {
        blocking = true;
        if (!IsAdmin || GetFwPolicy() is not { } policy || !IsTampered(policy, killswitch)) return false;
        // A firewall reset deletes the core and self rules too; without them DNS and DHCP stay cut.
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        blocking = ApplyDefaultDenyPolicy();
        if (killswitch) SetKillswitch(true);
        return true;
    }

    /// <summary>
    /// True when the default-deny is already live and filtering, e.g. persisted by a shutdown handover while the
    /// enable at boot could not reach the firewall; then puts the core rules in place and captures the user's state.
    /// </summary>
    internal static bool ClaimLiveDefaultDeny()
    {
        if (!IsAdmin || GetFwPolicy() is not { } policy) return false;
        if (!IsOutboundBlocked(policy) || !IsFilterEffective(policy)) return false;
        EnsureSelfAllowed();
        EnsureCoreServicesAllowed();
        CaptureOriginalActions(policy);
        return true;
    }

    /// <summary>
    /// A profile switched off or allowing outbound, or a killswitch rule gone. A policy that
    /// cannot be read counts as unchanged, so a COM hiccup never raises a false alarm.
    /// </summary>
    internal static bool IsTampered(dynamic policy, bool killswitch)
    {
        try
        {
            foreach (var p in ManagedProfiles)
                if (Convert.ToInt32(policy.DefaultOutboundAction[p]) != ActionBlock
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

    public static void EnsureCoreServicesAllowed()
    {
        if (!IsAdmin) return;
        try
        {
            // Bound to the Windows services, so other programs cannot use DNS or NTP to
            // get data past the firewall. The names stay, so an update replaces the
            // earlier rules that were open to every program.
            AddFwServicePortRule("GimboWall-Allow-Core-DNS-UDP", "53", isUdp: true, "Dnscache");
            AddFwServicePortRule("GimboWall-Allow-Core-DNS-TCP", "53", isUdp: false, "Dnscache");
            AddFwServicePortRule("GimboWall-Allow-Core-DHCP-Out", "67", isUdp: true, "Dhcp");
            AddFwServicePortRule("GimboWall-Allow-Core-DHCPv6-Out", "547", isUdp: true, "Dhcp");
            AddFwServicePortRule("GimboWall-Allow-Core-NTP-Out", "123", isUdp: true, "W32Time");
            ApplyWindowsServiceRules();

            // Clean up legacy rule names if any exist
            RemoveRule("GimboWall-Allow-Core-Loopback-Out");
            RemoveRule("GimboWall-Allow-Core-Loopback-In");
            RemoveRule("GimboWall-Allow-Core-DHCP-Client-Out");

            // IPv4 Loopback (127.0.0.0/8 covers all local IPC communication)
            AddFwIpRule("GimboWall-Allow-Core-Loopback4-Out", "127.0.0.0/8", outbound: true);
            AddFwIpRule("GimboWall-Allow-Core-Loopback4-In", "127.0.0.0/8", outbound: false);

            // IPv6 Loopback (::1)
            AddFwIpRule("GimboWall-Allow-Core-Loopback6-Out", "::1", outbound: true);
            AddFwIpRule("GimboWall-Allow-Core-Loopback6-In", "::1", outbound: false);

            // Ensure Windows security, Defender antimalware and SmartScreen are allowed
            EnsureDefenderServicesAllowed();
        }
        catch { }
    }

    private static void EnsureDefenderServicesAllowed()
    {
        try
        {
            var systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var smartScreen = Path.Combine(systemDir, "smartscreen.exe");
            if (File.Exists(smartScreen))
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

    public static void BlockApp(string appPath, int pid = 0)
    {
        ApplyAppRule(appPath, Verdict.Block, Verdict.Block, pid);
    }

    public static void ApplyAppRule(string appPath, Verdict inVerdict, Verdict outVerdict, int pid = 0)
    {
        if (!IsAdmin) return;
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        var paths = GetCompanionBinaries(appPath);
        lock (_ruleLock)
        {
            if (!_active) return;
            foreach (var p in paths)
            {
                ApplySingleCustomRule(p, inVerdict, outVerdict);
            }
            if (!string.IsNullOrEmpty(pfn)) ApplyPackageRuleWithDirection(pfn, inVerdict, outVerdict);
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
            // A shared host gets no rule at all: an allow would open every service in it (BITS carries any
            // program's data), and a block would beat the core rules. Every allow, also from a restored backup, passes here.
            var shared = IsSharedServiceHost(appPath);
            // The kernel ("System") carries file sharing to a NAS. It also carries every program's SMB client and
            // HTTP.sys traffic, so its allow is held to the local subnet.
            var system = appPath.Equals("System", StringComparison.OrdinalIgnoreCase);
            var noAllow = shared && !system;
            // Defender treats any rule that blocks its own programs as tampering (Behavior:Win32/WDBlockFirewallRule)
            // and removes it with a threat alert. Without a rule the default-deny still holds them.
            var noBlock = shared || IsDefenderProgram(appPath);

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

    /// <summary>
    /// Hosts of many Windows services. A block rule on the bare path beats the narrow
    /// service-bound core rules (DNS, DHCP, NTP) and inbound RDP, so they are never
    /// blocked or held: without an allow rule the default-deny blocks them anyway.
    /// </summary>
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

    private static void ApplyPackageRuleWithDirection(string pfn, Verdict inVerdict, Verdict outVerdict)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        if (!ProcessIdentity.TryGetPackageSid(pfn, out var sid, out var userSid) || string.IsNullOrEmpty(sid))
        {
            // AppContainer rules only apply to apps with an AppContainer SID (S-1-15-2-...).
            // Centennial Win32 packages (like WhatsApp Desktop) run full-trust and are governed by Win32 application path rules.
            return;
        }

        if (outVerdict == Verdict.Allow)
        {
            RemoveRule(block);
            AddPackageRule(allow, sid, userSid, outbound: true, allow: true);
        }
        else
        {
            RemoveRule(allow);
            AddPackageRule(block, sid, userSid, outbound: true, allow: false);
        }

        if (inVerdict == Verdict.Allow)
        {
            RemoveRule(block + "-in");
            AddPackageRule(allow + "-in", sid, userSid, outbound: false, allow: true);
        }
        else
        {
            RemoveRule(allow + "-in");
            AddPackageRule(block + "-in", sid, userSid, outbound: false, allow: false);
        }
    }

    /// <summary>
    /// Pending block while the user is asked. Store apps keep leaking on
    /// already-established sockets, so those still get their TCP torn down.
    /// Win32 apps must not — aborting their sockets (including localhost)
    /// crashes tools that are waiting on the permission popup.
    /// </summary>
    public static void HoldApp(string appPath, int pid = 0)
    {
        if (!IsAdmin || IsSharedServiceHost(appPath)) return;
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        lock (_ruleLock)
        {
            if (!_active) return;
            if (!string.IsNullOrEmpty(pfn))
                ApplyPackageBlock(pfn);
            ApplySingleBlock(appPath);
        }
    }

    /// <summary>
    /// Terminate helper processes (e.g. WebView2/Edge helpers) for blocked apps.
    /// </summary>
    private static void StopLiveTraffic(string appPath, int pid, string? pfn)
    {
        if (string.IsNullOrEmpty(pfn)) return;
        HostAppResolver.TerminateHelpers(appPath);
    }

    public static void RemoveApp(string appPath, int pid = 0)
    {
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        var paths = GetCompanionBinaries(appPath);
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
            if (!string.IsNullOrEmpty(pfn)) RemovePackageRules(pfn);
        }
    }

    /// <summary>
    /// Removes every Windows Firewall rule owned by GimboWall. Used when protection is
    /// turned off and on uninstall, so blocked programs are never left behind.
    ///
    /// The core service rules are left in place: they restore the local traffic
    /// (127.0.0.1) the applications rely on, and removing them breaks applications
    /// that talk to localhost even though the machine is back to its normal
    /// configuration. The recovery script keeps them for the same reason.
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

    /// <summary>
    /// Tells whether a Windows Firewall rule created by GimboWall can be removed
    /// when the protection is turned off.
    ///
    /// The core service rules are preserved. They were added to fix the network
    /// interruption of the applications that talk to localhost, and Windows
    /// Firewall needs an explicit allow rule for that traffic on Windows 11.
    /// </summary>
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
            "if ($r) { $n = @($r).Count; $r | Remove-NetFirewallRule -ErrorAction SilentlyContinue; $n } else { 0 }");
        return int.TryParse(output?.Trim(), out var count) ? count : 0;
    }

    /// <summary>
    /// Removes the per-application rules created by previous versions, which used the bare
    /// executable name and therefore collided between programs sharing the same file name,
    /// or the short tag (see <see cref="IsShortTagRule"/>), and the WebView2 allow rules (see <see cref="IsWebView2AllowRule"/>).
    /// </summary>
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

    /// <summary>
    /// Allow rules of the shared WebView2 runtime. Earlier versions allowed it for every
    /// program; now it is dropped on every start, the saved rules are re-applied right
    /// after, and the self-healing in ConnectionMonitor allows it again as soon as an
    /// allowed host app uses it.
    /// </summary>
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

    /// <summary>
    /// Replaces the rule <paramref name="name"/> over COM. <paramref name="configure"/> sets what is special
    /// to the rule; false when the firewall API is not available or refused it.
    /// </summary>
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
    // Windows Update and BITS connect with the signed-in user's token (impersonation), so a rule bound to their
    // service never matches (seen live in 2.1.3). The switch therefore opens web ports for every service in svchost;
    // BITS already takes downloads from any program, so this adds little. These 2.1.3 rules are only removed.
    private static readonly string[] LegacyUpdateServices = { "wuauserv", "UsoSvc", "DoSvc", "BITS", "InstallService" };
    internal static readonly string WindowsUpdateRuleName = CoreRulePrefix + "Web-svchost";

    internal static string WebServiceRuleName(string service) => $"{CoreRulePrefix}Web-{service}";

    private static readonly object WindowsServiceRuleLock = new();

    /// <summary>
    /// Web access (TCP 80/443) for Windows services from the saved switches: bound to one service each, and for all of
    /// svchost with the Windows Update switch. <paramref name="missingOnly"/>: the self-check only puts back deleted rules.
    /// </summary>
    public static void ApplyWindowsServiceRules(bool missingOnly = false)
    {
        if (!IsAdmin) return;
        // Read inside the lock: of two quick clicks, or a click during the enable, the last run applies the latest switch.
        lock (WindowsServiceRuleLock)
        {
            var settings = GimboWall.Common.Settings.AppSettings.Load();
            foreach (var (name, service, on) in WindowsServiceRulePlan(settings.AllowWindowsUpdate, settings.AllowMicrosoftAccount))
            {
                if (!on) RemoveRule(name);
                else if (!missingOnly || !RuleExists(name)) AddFwServicePortRule(name, "80,443", isUdp: false, service);
            }
        }
    }

    /// <summary>Every Windows service web rule, with its service (null: all of svchost) and whether the switches want it.</summary>
    internal static IEnumerable<(string Name, string? Service, bool On)> WindowsServiceRulePlan(bool windowsUpdate, bool account)
    {
        foreach (var s in AlwaysWebServices) yield return (WebServiceRuleName(s), s, true);
        foreach (var s in AccountServices) yield return (WebServiceRuleName(s), s, account);
        foreach (var s in LegacyUpdateServices) yield return (WebServiceRuleName(s), s, false);
        yield return (WindowsUpdateRuleName, null, windowsUpdate);
    }

    private static bool RuleExists(string name)
    {
        try
        {
            dynamic? policy = GetFwPolicy();
            return policy?.Rules.Item(name) != null;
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

    private static List<string> GetCompanionBinaries(string appPath)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { appPath };
        try
        {
            if (appPath.Contains(@"\Git\", StringComparison.OrdinalIgnoreCase) ||
                appPath.Contains(@"/Git/", StringComparison.OrdinalIgnoreCase))
            {
                // Find Git root directory
                var dir = Path.GetDirectoryName(appPath);
                var cur = dir != null ? new DirectoryInfo(dir) : null;
                DirectoryInfo? gitRoot = null;

                while (cur != null && cur.Parent != null)
                {
                    if (cur.Name.Equals("Git", StringComparison.OrdinalIgnoreCase) ||
                        Directory.Exists(Path.Combine(cur.FullName, "cmd")) && Directory.Exists(Path.Combine(cur.FullName, "mingw64")) ||
                        Directory.Exists(Path.Combine(cur.FullName, "libexec", "git-core")))
                    {
                        gitRoot = cur;
                        break;
                    }
                    cur = cur.Parent;
                }

                // Only an installed Git: in a user-writable folder anyone could drop an ssh.exe or curl.exe to ride along.
                // shortcut: a per-user Git (%LocalAppData%\Programs\Git) gets no companions, they ask on their own.
                if (gitRoot != null && IsUnderProgramFiles(gitRoot.FullName))
                {
                    var candidates = new[]
                    {
                        Path.Combine(gitRoot.FullName, "cmd", "git.exe"),
                        Path.Combine(gitRoot.FullName, "bin", "git.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "bin", "git.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "bin", "curl.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "libexec", "git-core", "git-remote-https.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "libexec", "git-core", "git-remote-http.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "libexec", "git-core", "git-remote-ftp.exe"),
                        Path.Combine(gitRoot.FullName, "mingw64", "libexec", "git-core", "git-remote-ftps.exe"),
                        Path.Combine(gitRoot.FullName, "usr", "bin", "ssh.exe"),
                        Path.Combine(gitRoot.FullName, "usr", "bin", "curl.exe"),
                    };

                    foreach (var c in candidates)
                    {
                        if (File.Exists(c)) result.Add(c);
                    }
                }
            }
            // The shared WebView2 runtime is no companion: a block or a removal here would
            // hit every host app. ConnectionMonitor allows it for allowed host apps.
        }
        catch { }

        if (PackagePath.TryGetPackageDir(appPath, out var packageDir) && Directory.Exists(packageDir))
        {
            try
            {
                foreach (var exe in Directory.GetFiles(packageDir, "*.exe", SearchOption.TopDirectoryOnly))
                    result.Add(exe);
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

    /// <summary>Tells whether a program has a saved rule of its own. Set by the engine that owns the rule store.</summary>
    internal static Func<string, bool>? HasOwnRule { get; set; }

    /// <summary>
    /// Drops the companions the user decided on by their own rule: allowing or removing git.exe
    /// must not undo a block of Git's curl.exe or an allow of its ssh.exe.
    /// </summary>
    internal static List<string> WithoutOwnRules(string appPath, IEnumerable<string> paths, Func<string, bool>? hasOwnRule)
        => paths.Where(p => hasOwnRule == null || p.Equals(appPath, StringComparison.OrdinalIgnoreCase) || !hasOwnRule(p)).ToList();

    private static void ApplyPackageBlock(string pfn)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        RemoveRule(allow);
        RemoveRule(allow + "-in");
        if (ProcessIdentity.TryGetPackageSid(pfn, out var sid, out var userSid) && !string.IsNullOrEmpty(sid))
        {
            AddPackageRule(block, sid, userSid, outbound: true, allow: false);
            AddPackageRule(block + "-in", sid, userSid, outbound: false, allow: false);
        }
    }

    private static void RemovePackageRules(string pfn)
    {
        var allow = PackageRuleName("Allow", pfn);
        var block = PackageRuleName("Block", pfn);
        RemoveRule(allow);
        RemoveRule(allow + "-in");
        RemoveRule(block);
        RemoveRule(block + "-in");
    }

    private static string PackageRuleName(string kind, string pfn) => $"GimboWall-{kind}-Pkg-{pfn}";

    private static bool AddPackageRule(string name, string packageId, string? userOwnerSid, bool outbound, bool allow)
    {
        if (string.IsNullOrWhiteSpace(packageId) || !packageId.StartsWith("S-1-15-2-", StringComparison.OrdinalIgnoreCase))
            return false;

        return TryAddComRule(name, outbound, allow, r =>
        {
            r.LocalAppPackageId = packageId;
            if (!string.IsNullOrEmpty(userOwnerSid))
            {
                try { r.LocalUserOwner = userOwnerSid; } catch { }
            }
        });
    }

    private static string EscapePs(string value) => value.Replace("'", "''");

    /// <summary>
    /// The elevated PowerShell would otherwise load modules from the user's Documents folder first
    /// (a planted NetSecurity module runs as admin) and honour a .NET Framework profiler set by that user.
    /// </summary>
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
            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } return null; }
            return output;
        }
        catch { return null; }
    }

    private static string? RunPowerShellCapture(string command)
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
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return null; }
            return output;
        }
        catch { return null; }
    }
}

