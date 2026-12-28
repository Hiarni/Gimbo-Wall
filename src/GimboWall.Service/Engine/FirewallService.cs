using System.Diagnostics;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Service.Rules;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

public sealed class FirewallService : IDisposable
{
    public readonly WfpEngine Wfp = new();
    public readonly RuleStore Store;
    public readonly ConnectionMonitor Monitor = new();
    public FirewallMode Mode { get; private set; } = FirewallMode.Ask;
    public bool IsEnabled => Wfp.IsEnabled;
    public event Action<ConnectionEvent>? OnAskConnection;
    public event Action<ConnectionEvent>? OnUnknownBlocked;
    public event Action<ConnectionEvent>? OnBlockedActivity;
    public event Action<ConnectionEvent>? OnAllowedActivity;
    /// <summary>Findings of the periodic self-check (policy restored, foreign allow rule).</summary>
    public event Action<AppNotification>? OnSelfCheckNotice;
    /// <summary>The self-check changed <see cref="WfpEngine.IsRealBlock"/>, e.g. Group Policy keeps the firewall off.</summary>
    public event Action? OnProtectionStateChanged;
    /// <summary>rules.json was unreadable at the enable and has now been read and laid: the list shows rules again.</summary>
    public event Action? OnRulesReloaded;
    private readonly HashSet<string> _pendingHolds = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _pendingLock = new();
    // A rule change (laid in Windows, then saved) and the self-healing take turns: healing in between read the rule before the
    // save and laid the old allow over a block just set. Always taken before the store's and the firewall's own locks.
    private readonly object _ruleWriteLock = new();
    // rules.json was unreadable at the enable: laid by the self-check once it has been read.
    private volatile bool _reloadAfterUnread;
    // In/Out: the directions a one-time allow opened beyond the saved rule.
    // Pfn: the package name the process gave when the allow was laid; its end needs it for a Store app on another drive.
    private readonly Dictionary<string, (Verdict Verdict, int Pid, DateTime ExpiresUtc, bool In, bool Out, string? Pfn)> _sessions = new(StringComparer.OrdinalIgnoreCase);
    // Every live instance a one-time allow was given to (Electron helpers, a second window): the rule goes with the last one.
    private readonly Dictionary<string, HashSet<int>> _onceAllowPids = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sessionLock = new();
    private readonly object _stateLock = new();
    /// <summary>Set by Dispose: an enable arriving later (an ownership retry) would leave a default-deny nobody owns.</summary>
    private bool _released;
    // Key -> when its allow was last applied: a block event within the pause does not rewrite the rules again.
    private readonly Dictionary<string, DateTime> _reappliedAllows = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan ReapplyPause = TimeSpan.FromSeconds(30);
    // Normalized key -> path as given: rule names carry the file name in its original case, the key is lower-cased.
    private readonly Dictionary<string, string> _syncedRuleKeys = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan SessionTtl = TimeSpan.FromMinutes(10);
    private Timer? _heartbeat;
    private int _beats;
    private DateTime _lastBeatUtc;
    private bool _ownsEngine;

    /// <summary>Another host (the service) owns the engine, so this instance must not touch the firewall.</summary>
    public bool OwnedByAnotherHost { get; private set; }

    public FirewallService() : this(new RuleStore()) { }

    /// <summary>Only for the tests.</summary>
    internal FirewallService(RuleStore store)
    {
        ClockGuard.Start();
        Store = store;
        // Exact path only: TryGet also matches siblings of a Store package, which must keep following the app.
        RealFirewall.HasOwnRule = p => Store.TryGet(p, out var r) && SafeKey(r.AppPath) == SafeKey(p);
        RealFirewall.HasOnceAllow = HasAllowOnceFor;
        RealFirewall.OtherAllowsPackage = (p, pfn, inbound) => OtherAllowsPackage(p, pfn, inbound,
            Store.All.Concat(OnceAllowsAsRules()).Where(r => !SafeKey(r.AppPath).Equals(SafeKey(p), StringComparison.OrdinalIgnoreCase)));
        Store.SaveFailed += () => OnSelfCheckNotice?.Invoke(new AppNotification { Kind = AppNotificationKind.RulesNotSaved });
        Monitor.OnNewConnection += ev => OnAskConnection?.Invoke(ev);
    }

    public bool Enable(FirewallMode mode = FirewallMode.Ask)
    {
        // Enable runs on a background task, Disable may come from the UI thread: interleaved, the default-deny could follow the restore.
        lock (_stateLock)
        {
            if (_released) return false;
            // Already running (an ownership retry meeting a manual enable): a second start would clear sessions and leave a second log watcher.
            if (_ownsEngine && IsEnabled)
            {
                if (mode != FirewallMode.Disabled && mode != Mode) SetMode(mode);
                return true;
            }
            if (!EngineOwnership.TryAcquire())
            {
                OwnedByAnotherHost = true;
                return false;
            }

            OwnedByAnotherHost = false;
            _ownsEngine = true;
            // Holding ownership now, no new recovery run gets past its check; one already past it is waited for.
            PolicyRecovery.WaitWhileRecovering();
            // The other host may have changed or withdrawn rules (signer check) while it owned the engine.
            Store.ReloadIfChanged();
            _reloadAfterUnread = Store.LoadFailed;
            var listIsCurrent = Store.IsCurrent();

            Mode = mode == FirewallMode.Disabled ? FirewallMode.Ask : mode;
            // Both save: while the file holds something newer that could not be read, this older list would go over it. The next beat does it.
            if (listIsCurrent)
            {
                RemoveExpiredRules();
                DropIneffectiveAllows();
            }
            // Disable removed the hold rules too, so a still undecided app must be held again.
            lock (_pendingLock) _pendingHolds.Clear();
            lock (_sessionLock)
            {
                // One-time allows lost their firewall rules when the protection went off.
                _sessions.Clear(); _onceAllowPids.Clear();
                _reappliedAllows.Clear();
                _syncedRuleKeys.Clear();
                foreach (var r in Store.All)
                {
                    _syncedRuleKeys[SafeKey(r.AppPath)] = r.AppPath;
                }
            }
            BlockedLog.TryDeleteTempFiles();

            // Armed before the policy switch: a crash anywhere in the enable must never leave default-deny without recovery.
            StartHeartbeat();

            // Loaded first so running apps count as allowed at once. Block rules too: Disable removed them,
            // and without them a blocked program could get through a foreign allow rule.
            var allowRules = new List<AppRule>();
            var blockRules = new List<AppRule>();
            lock (_sessionLock)
            {
                foreach (var rule in Store.All)
                {
                    if (rule.EffectiveOutboundVerdict == Verdict.Allow || rule.EffectiveInboundVerdict == Verdict.Allow)
                    {
                        if (Mode == FirewallMode.Killswitch || rule.IsExpired(DateTime.UtcNow)) continue;
                        _reappliedAllows[SafeKey(rule.AppPath)] = DateTime.UtcNow;
                        allowRules.Add(rule);
                    }
                    else
                    {
                        blockRules.Add(rule);
                    }
                }
            }

            // Saved rules go in while outbound is still open; the default-deny starts only once all are in place.
            var ok = Wfp.TryEnable(() =>
            {
                // After a crash one-time allow rules are still in place. Those of a program with a saved rule stay: laying that rule
                // replaces them, and removing them first would cut the program off while the previous owner's default-deny is live.
                foreach (var (path, pfn) in LeftoversToClear(TakeLeftoverOnceAllows(), allowRules.Concat(blockRules)).Where(l => !RealFirewall.HasCoreAllow(l.Path)))
                {
                    try { RemoveFromWfp(path, pfn); }
                    catch { }
                }
                foreach (var rule in allowRules.Concat(blockRules))
                {
                    // A block laid meanwhile is pending until its rule is saved: it stays.
                    try { RealFirewall.RemoveSystemAppsFolderRules(rule.AppPath, p => RealFirewall.HasOwnRule?.Invoke(p) == true || IsPendingHold(p)); }
                    catch { }
                }
                var killswitch = Mode == FirewallMode.Killswitch;
                foreach (var rule in StillCurrent(allowRules.Concat(blockRules), Store.TryGet, killswitch))
                {
                    lock (_ruleWriteLock) // as in LayCurrent
                    try
                    {
                        Wfp.ApplyAppRule(rule.AppPath, rule.EffectiveInboundVerdict, rule.EffectiveOutboundVerdict, knownPfn: rule.PackageFamilyName);
                        // The list lays the Windows rule before it saves: a block or removal that came in while this one went in
                        // would be undone by it, so the rule is read once more.
                        switch (Recheck(rule, Store.TryGet, killswitch, out var later))
                        {
                            case RecheckResult.Remove: RemoveFromWfp(rule.AppPath, rule.PackageFamilyName); break;
                            case RecheckResult.Apply: Wfp.ApplyAppRule(later!.AppPath, later.EffectiveInboundVerdict, later.EffectiveOutboundVerdict, knownPfn: later.PackageFamilyName); break;
                        }
                    }
                    catch { }
                }
                // The killswitch lays no allows, so it cannot tell which ones are left over; nor can a list the file is ahead of
                // (held by a scanner): the allows in place are all the user has until it is read.
                if (!killswitch && listIsCurrent)
                    RealFirewall.RemoveOrphanedRules(Store.All.Where(AllowsAny).Select(r => FamilyOf(r.AppPath, r.PackageFamilyName))
                        .OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase));
            });

            if (ok)
            {
                // Also off: a killswitch of the previous owner stays in place across a handover.
                Wfp.SetKillswitch(Mode == FirewallMode.Killswitch);
                Monitor.Start(this);
            }
            return ok;
        }
    }

    /// <summary>
    /// Steps aside without opening the machine: default-deny, rules and recovery task stay for the next owner;
    /// if nobody takes over, the stale heartbeat lets the recovery task restore the policy.
    /// </summary>
    public void HandOver()
    {
        lock (_stateLock)
        {
            if (!_ownsEngine) return;
            _ownsEngine = false;
            // The taker enables the auditing on its own start, maybe before this: turning it off here would silence its prompts.
            Monitor.Stop(restoreAudit: false);
            StopHeartbeatTimer();
            Wfp.Release();
            EngineOwnership.Release();
        }
    }

    /// <summary>False when the policy could not be restored, which leaves the PC without outbound connectivity.</summary>
    public bool Disable()
    {
        lock (_stateLock)
        {
            // Only the engine owner may restore the policy; otherwise the service is in charge.
            if (!_ownsEngine) return true;
            _ownsEngine = false;

            if (Mode == FirewallMode.Killswitch)
            {
                Wfp.SetKillswitch(false);
            }
            Monitor.Stop();
            var restored = Wfp.Disable();

            if (restored)
            {
                // Usable again: the watchdog is no longer needed.
                StopHeartbeat();
            }
            else
            {
                // Not restored: the watchdog stays armed to retry within minutes. Without a heartbeat file it also retries
                // while the service or the app runs (neither enables again while protection is off).
                StopHeartbeatTimer();
                try { PolicyRecovery.ClearHeartbeat(); PolicyRecovery.EnsureArmed(); } catch { }
                Debug.WriteLine("FirewallService: the firewall policy was not restored, the recovery task stays armed.");
            }

            EngineOwnership.Release();
            return restored;
        }
    }
    public bool IsMasterOn => IsEnabled;

    internal delegate bool TryGetRule(string appPath, out AppRule rule);

    /// <summary>Each rule as it is stored right now: the list stays usable during the seconds an enable takes, and a block
    /// or removal made meanwhile must not be undone by the snapshot. Killswitch lays no allows.</summary>
    internal static IEnumerable<AppRule> StillCurrent(IEnumerable<AppRule> snapshot, TryGetRule tryGet, bool killswitch)
    {
        foreach (var old in snapshot)
        {
            if (!tryGet(old.AppPath, out var rule)) continue;
            if (killswitch && AllowsAny(rule)) continue;
            yield return rule;
        }
    }

    /// <summary>Leftover one-time allows whose program gets no saved rule in this enable (none, or an allow under the killswitch),
    /// with the package name whose rules go too. A package with a saved rule keeps its package rules: removing them would drop a
    /// sibling's package block, which laying a rule without a live process cannot put back; that lay takes back an allow it does not give.</summary>
    internal static IEnumerable<(string Path, string? Pfn)> LeftoversToClear(IReadOnlyDictionary<string, string> leftovers, IEnumerable<AppRule> laid)
    {
        var laidList = laid.ToList();
        var replaced = laidList.Select(r => SafeKey(r.AppPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var laidPackages = laidList.Select(r => r.PackageFamilyName).Where(p => !string.IsNullOrEmpty(p)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return leftovers.Where(l => !replaced.Contains(SafeKey(l.Key)))
            .Select(l => (l.Key, laidPackages.Contains(l.Value) ? null : (string?)l.Value));
    }

    private static bool AllowsAny(AppRule rule) => rule.EffectiveOutboundVerdict == Verdict.Allow || rule.EffectiveInboundVerdict == Verdict.Allow;

    internal enum RecheckResult { Keep, Remove, Apply }

    /// <summary>What the enable does after laying <paramref name="applied"/>: the store may have changed or dropped it meanwhile.
    /// A newer allow is not laid under the killswitch; the block just laid stays.</summary>
    internal static RecheckResult Recheck(AppRule applied, TryGetRule tryGet, bool killswitch, out AppRule? later)
    {
        // Only the same program counts: a removed Store or WebView2 rule otherwise finds a sibling of its package and
        // stays laid, and with it out of the synced keys no later sync takes it away.
        later = tryGet(applied.AppPath, out var now) && SafeKey(now.AppPath) == SafeKey(applied.AppPath) ? now : null;
        if (later is null) return RecheckResult.Remove;
        if (later == applied || (killswitch && AllowsAny(later))) return RecheckResult.Keep;
        return RecheckResult.Apply;
    }

    private void ApplyWithOnceAllow(AppRule rule) => LayWithOnceAllow(rule.AppPath, rule);

    internal void LayCurrent(AppRule rule, bool killswitch)
    {
        // In turn with the rule changes, one rule at a time: a block lays its Windows rule before it is saved, and the allow
        // read before would go over it.
        lock (_ruleWriteLock)
        try
        {
            ApplyWithOnceAllow(rule);
            switch (Recheck(rule, Store.TryGet, killswitch, out var later))
            {
                case RecheckResult.Remove: RemoveFromWfp(rule.AppPath, rule.PackageFamilyName); break;
                case RecheckResult.Apply: ApplyWithOnceAllow(later!); break;
            }
        }
        catch { }
    }

    internal bool IsPendingHold(string appPath)
    {
        lock (_pendingLock) return _pendingHolds.Contains(SafeKey(appPath));
    }

    /// <summary>Removes the Windows rules of deleted apps and applies changed verdicts in place.</summary>
    public void SyncStoreToWfp() => SyncStoreToWfp(null);

    /// <param name="removedRules">Rules just taken out of the store: the package name they saved from the process removes the
    /// package rule of a Store app on another drive, whose path does not tell it.</param>
    private void SyncStoreToWfp(IReadOnlyCollection<AppRule>? removedRules)
    {
        var current = Store.All.ToList();
        var currentMap = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in current)
        {
            currentMap[SafeKey(rule.AppPath)] = rule;
        }

        List<string> removedPaths;
        lock (_sessionLock)
        {
            removedPaths = _syncedRuleKeys.Where(k => !currentMap.ContainsKey(k.Key)).Select(k => k.Value).ToList();
            _reappliedAllows.Clear();
            _syncedRuleKeys.Clear();
            foreach (var (key, rule) in currentMap)
            {
                _syncedRuleKeys[key] = rule.AppPath;
                if (Mode != FirewallMode.Killswitch &&
                    (rule.EffectiveOutboundVerdict == Verdict.Allow || rule.EffectiveInboundVerdict == Verdict.Allow))
                {
                    _reappliedAllows[key] = DateTime.UtcNow;
                }
            }
        }

        if (!_ownsEngine) return;

        // Apply Allow rules before Blocks and removals so surviving allowed apps never drop connections.
        // The killswitch skips them; leaving it syncs again (SetMode).
        // With hundreds of rules this takes many seconds: an expiry or a click meanwhile must not be undone by the list read
        // above, so each rule is read again before and after it is laid, as on enable.
        var killswitch = Mode == FirewallMode.Killswitch;
        if (!killswitch)
            foreach (var rule in StillCurrent(current.Where(AllowsAny), Store.TryGet, killswitch))
                LayCurrent(rule, killswitch);

        foreach (var rule in StillCurrent(current.Where(r => !AllowsAny(r)), Store.TryGet, killswitch))
            LayCurrent(rule, killswitch);

        var removedPfns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in removedRules ?? [])
            if (!string.IsNullOrEmpty(r.PackageFamilyName)) removedPfns[SafeKey(r.AppPath)] = r.PackageFamilyName;
        foreach (var oldPath in removedPaths)
        {
            removedPfns.TryGetValue(SafeKey(oldPath), out var pfn);
            try
            {
                lock (_ruleWriteLock)
                {
                    // A restored backup names the version before an update: its rule covers this program too, and a removal
                    // would take the package block just laid along.
                    if (TryGetLaidRule(oldPath, out var family)) LayWithOnceAllow(oldPath, family);
                    else RemoveFromWfp(oldPath, pfn);
                }
            }
            catch { }
        }
    }

    /// <summary>Lets the service pick up decisions taken in the desktop app.</summary>
    public void ReapplyAllowRules() => SyncStoreToWfp();

    /// <summary>Tells the recovery watchdog an engine is alive and keeps its task armed.</summary>
    private void StartHeartbeat()
    {
        StopHeartbeat();
        try
        {
            PolicyRecovery.Arm();
            PolicyRecovery.WriteHeartbeat();
            _beats = 0;
            _heartbeat = new Timer(_ =>
            {
                try { PolicyRecovery.WriteHeartbeat(); } catch { }
                try { SelfCheckTick(); } catch { }
                // The expiry is compared in UTC, so the first tick after a resume or a clock change ends overdue allows.
                try { RemoveExpiredRules(); } catch { }
            }, null, 30_000, 30_000);
        }
        catch { }
    }

    private void StopHeartbeat()
    {
        StopHeartbeatTimer();
        try
        {
            PolicyRecovery.ClearHeartbeat();
            PolicyRecovery.Disarm();
        }
        catch { }
    }

    /// <summary>Policy on every beat (cheap); default-deny retry and foreign rules (expensive COM read) on the first beat, every 10th (5 minutes) and after a sleep.</summary>
    private bool TakenInNow()
    {
        Store.TakeInOthers();
        return !Store.LoadFailed;
    }

    private void SelfCheckTick()
    {
        var now = DateTime.UtcNow;
        var due = _beats++ % 10 == 0 || now - _lastBeatUtc > TimeSpan.FromMinutes(2);
        _lastBeatUtc = now;

        // Under the state lock: racing with Disable, the check would re-apply the default-deny after the restore.
        if (!System.Threading.Monitor.TryEnter(_stateLock)) return;
        var stateChanged = false;
        var watchRules = false;
        var reloaded = false;
        try
        {
            // Held by a scanner at the enable: the session ran on an empty list. Read and laid once the file opens, also when a
            // rule change read it first. Programs held meanwhile may have a saved rule now: laid from it, not held on.
            if (_ownsEngine && _reloadAfterUnread && TakenInNow())
            {
                _reloadAfterUnread = false;
                lock (_pendingLock) _pendingHolds.Clear();
                SyncStoreToWfp();
                reloaded = true;
            }
            // Without the task a crash under default-deny leaves the PC offline with nothing to restore it. Under the lock:
            // armed after a clean disable, the orphan task would rewrite the restored profiles.
            if (due && _ownsEngine) PolicyRecovery.EnsureArmed();
            watchRules = due && _ownsEngine && Wfp.IsRealBlock;
            // Under the lock: a disable in between restores the audit policy, turned on again here it would stay on for good.
            if (watchRules) Monitor.KeepAuditing();
            if (_ownsEngine && !Wfp.IsRealBlock)
            {
                // The default-deny failed at the enable (firewall service not ready at boot): try again. Under Group Policy
                // the policy reads as unchanged or the retry does not take, so the protection is never claimed there.
                // Nothing to restore after a shutdown handover (the default-deny persisted): claim it when it filters.
                if (due && (RealFirewall.RestoreIfTampered(Mode == FirewallMode.Killswitch, out var nowBlocking) ? nowBlocking : RealFirewall.ClaimLiveDefaultDeny()))
                {
                    Wfp.IsRealBlock = true;
                    // The rules provisioned at the enable may have failed along with the policy.
                    lock (_pendingLock) _pendingHolds.Clear();
                    SyncStoreToWfp();
                    stateChanged = true;
                }
            }
            else if (_ownsEngine && RealFirewall.RestoreIfTampered(Mode == FirewallMode.Killswitch, out var blocking))
            {
                if (!blocking)
                {
                    // The firewall stays off (Group Policy): no protection to claim.
                    Wfp.IsRealBlock = false;
                    stateChanged = true;
                }
                else
                {
                    // Whoever reset the policy may have deleted the block and hold rules too.
                    lock (_pendingLock) _pendingHolds.Clear();
                    SyncStoreToWfp();
                    OnSelfCheckNotice?.Invoke(new AppNotification { Kind = AppNotificationKind.FirewallRestored });
                }
            }
        }
        finally { System.Threading.Monitor.Exit(_stateLock); }

        // Outside the lock: a handler may read the state back.
        if (stateChanged) OnProtectionStateChanged?.Invoke();
        if (reloaded) OnRulesReloaded?.Invoke();
        if (!watchRules) return;

        // A cleanup tool may have deleted the DNS, DHCP or Windows Update rules: without them connections stay cut.
        RealFirewall.RestoreMissingCoreRules();
        var (fresh, switchedOffAgain) = ForeignRuleWatch.CheckForNew();
        foreach (var rule in fresh)
            OnSelfCheckNotice?.Invoke(new AppNotification { Kind = AppNotificationKind.ForeignRule, AppPath = rule.AppPath, AppName = rule.Name });
        foreach (var rule in switchedOffAgain)
            OnSelfCheckNotice?.Invoke(new AppNotification { Kind = AppNotificationKind.ForeignRuleKeptOff, AppPath = rule.AppPath, AppName = rule.Name });
    }

    /// <summary>Stops the heartbeat timer without disarming the recovery task.</summary>
    private void StopHeartbeatTimer()
    {
        try { _heartbeat?.Dispose(); } catch { }
        _heartbeat = null;
    }

    public void SetMode(FirewallMode mode)
    {
        lock (_stateLock)
        {
            if (mode == FirewallMode.Disabled) { Disable(); return; }
            if (!IsEnabled)
            {
                // Same ownership and provisioning path as the master switch, so the allow rules are in before the default-deny.
                Enable(mode);
                return;
            }

            var oldMode = Mode;
            Mode = mode;
            if (Mode == FirewallMode.Killswitch)
            {
                lock (_sessionLock) _reappliedAllows.Clear();
                Wfp.SetKillswitch(true);
            }
            else if (oldMode == FirewallMode.Killswitch)
            {
                // The killswitch never provisioned the allow rules; they go in before it is lifted.
                SyncStoreToWfp();
                Wfp.SetKillswitch(false);
            }
        }
    }

    public void NotifyUnknownBlocked(ConnectionEvent ev) => OnUnknownBlocked?.Invoke(ev);

    public void RecordBlockedActivity(ConnectionEvent ev)
    {
        BlockedLog.Append(ev, Verdict.Block, DecisionFor(ev, Verdict.Block));
        OnBlockedActivity?.Invoke(ev);
    }

    public void RecordAllowedActivity(ConnectionEvent ev)
    {
        BlockedLog.Append(ev, Verdict.Allow, DecisionFor(ev, Verdict.Allow));
        OnAllowedActivity?.Invoke(ev);
    }

    /// <summary>For the log: a block nothing else explains came from the mode, as the default-deny holds undecided apps.</summary>
    internal LogDecision DecisionFor(ConnectionEvent ev, Verdict verdict)
    {
        if (verdict == Verdict.Block && Mode == FirewallMode.Killswitch) return LogDecision.Killswitch;
        if (Store.TryGet(ev.AppPath, out var rule) && rule.GetVerdictFor(ev.Direction) == verdict)
            return rule.ExpiresUtc != null ? LogDecision.Temporary : LogDecision.Rule;
        if (TryGetSession(ev.AppPath, ev.ProcessId, out var session) && session == verdict) return LogDecision.Temporary;
        return verdict == Verdict.Block ? LogDecision.Mode : LogDecision.Unknown;
    }

    private const int MaxHeldApps = 200;

    public void HoldPending(ConnectionEvent ev)
    {
        // A hold would take the core allow of Defender or SmartScreen away (they get no block rule to replace it).
        if (!IsEnabled || RealFirewall.HasCoreAllow(ev.AppPath)) return;
        var key = SafeKey(ev.AppPath);
        bool first;
        int held;
        lock (_pendingLock) { first = _pendingHolds.Add(key); held = _pendingHolds.Count; }
        // Decided while this event was on its way: a hold now would lay block rules over the fresh allow.
        // Any instance on an allow-once counts too: the block rule of a hold would cut it as well.
        if (first && (Store.TryGet(ev.AppPath, out _) || TryGetSession(ev.AppPath, ev.ProcessId, out _) || HasAllowOnceFor(ev.AppPath)))
        {
            lock (_pendingLock) _pendingHolds.Remove(key);
            return;
        }
        // Past the cap the default-deny still blocks the program: one copying itself under new names cannot flood the firewall.
        // Not kept in the set either, so it counts only laid holds and a later event can still hold the program.
        if (first && held > MaxHeldApps)
        {
            lock (_pendingLock) _pendingHolds.Remove(key);
            return;
        }
        try
        {
            if (first)
            {
                var holdPid = PidIfSameProgram(ev.AppPath, ev.ProcessId);
                Wfp.HoldApp(ev.AppPath, holdPid);
                ProcessIdentity.TryGetPackageFamilyName(holdPid, ev.AppPath, out var holdPfn);
                RememberOnceAllow(ev.AppPath, holdPfn); // like a one-time allow: the next enable removes the hold if it is still undecided
            }
        }
        catch
        {
            if (first)
            {
                lock (_pendingLock) _pendingHolds.Remove(key);
            }
        }
    }

    public void ReenforceAllow(string appPath, int pid)
    {
        if (!IsEnabled || Mode == FirewallMode.Killswitch) return;
        var key = SafeKey(appPath);
        // Time-based, not once: an allow lost to a racing hold or a foreign reset heals at a later block event.
        lock (_sessionLock)
            if (!ReapplyDue(_reappliedAllows, key, DateTime.UtcNow)) return;
        pid = PidIfSameProgram(appPath, pid);
        LaySavedRule(appPath, pid);
    }

    internal void LaySavedRule(string appPath, int pid)
    {
        // Read in turn with the rule changes: one waiting lays its own rule after this, and one done is read here.
        lock (_ruleWriteLock)
        {
            // Moves the rule along after an update, also when another program of the package connects first: laid for the new
            // version but saved on the old path, a change in the list would not reach what is open here.
            FamilyRulePath(appPath);
            // The saved direction is kept: an outbound-only allow must not open inbound too, nor close a one-time inbound allow.
            if (Store.TryGet(appPath, out var rule))
                LayWithOnceAllow(appPath, rule, pid);
            // Only Defender's core allow has no rule: a rule removed meanwhile must not come back open both ways.
            else if (RealFirewall.HasCoreAllow(appPath))
                Wfp.AllowApp(appPath, pid);
        }
    }

    public void ReenforceBlock(string appPath, int pid)
    {
        if (!IsEnabled) return;
        // The event may arrive after the process ended and its number went to another program, whose connections would be cut.
        pid = PidIfSameProgram(appPath, pid);
        LayBlockOnOtherProgram(appPath, pid);
        ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
        if (string.IsNullOrEmpty(pfn) && !PackagePath.TryGetFamilyName(appPath, out pfn))
            return;
        HostAppResolver.TerminateHelpers(appPath);
        ProcessIdentity.TerminateTcpConnections(pid, appPath);
    }

    /// <summary>A saved block that names another path (the version before an update, or another program of the package) has no
    /// Windows rule for this program: another app's allow would let it through, and it would only be cut again and again.</summary>
    internal void LayBlockOnOtherProgram(string appPath, int pid)
    {
        var key = SafeKey(appPath);
        if (!Blocked(out var rule) || SafeKey(rule.AppPath) == key) return;
        lock (_sessionLock)
            if (!ReapplyDue(_reappliedAllows, key, DateTime.UtcNow)) return;
        // Read in turn with the rule changes, as in ReenforceAllow.
        lock (_ruleWriteLock)
        {
            FamilyRulePath(appPath);
            if (!Blocked(out var current)) return;
            var moved = SafeKey(current.AppPath) != SafeKey(rule.AppPath);
            // Laid before and still there: a program knocking all the time must not rewrite its rules each time.
            if (!moved && RealFirewall.HasBlock(appPath)) return;
            LayWithOnceAllow(appPath, current, pid);
            // Moved to the new version for another program of the package: that one has no Windows rule yet either.
            if (moved && SafeKey(current.AppPath) != key) LayWithOnceAllow(current.AppPath, current);
        }

        bool Blocked(out AppRule saved) => TryGetLaidRule(appPath, out saved) && saved.Verdict == Verdict.Block;
    }

    /// <summary>The saved rule that covers this program, also by its package or version folder; not one with an allow under the
    /// killswitch, which then has no Windows rule.</summary>
    internal bool TryGetLaidRule(string appPath, out AppRule rule) =>
        Store.TryGet(appPath, out rule) && !(Mode == FirewallMode.Killswitch && AllowsAny(rule));

    /// <summary>Lets the shared WebView2 runtime out for an allowed host app. Only outbound: inbound would open it for every host app.</summary>
    public void ReenforceHelper(string helperPath, int helperPid, string hostPath, int hostPid)
    {
        if (!IsEnabled || Mode == FirewallMode.Killswitch) return;
        // In turn with the rule changes: a block of the runtime laid meanwhile would be written over and never heal.
        lock (_ruleWriteLock)
            if (HelperMayPass(helperPath, hostPath, hostPid))
                Wfp.ApplyAppRule(helperPath, Verdict.Block, Verdict.Allow, PidIfSameProgram(helperPath, helperPid));
    }

    internal bool HelperMayPass(string helperPath, string hostPath, int hostPid) =>
        !(Store.TryGet(helperPath, out var own) && own.EffectiveOutboundVerdict == Verdict.Block)
        && (Store.TryGet(hostPath, out var host) && host.EffectiveOutboundVerdict == Verdict.Allow
            || OnceAllowCovers(hostPath, hostPid, Direction.Outbound));

    /// <summary>True while any process of this program holds an unexpired allow-once.</summary>
    public bool HasAllowOnceFor(string appPath)
    {
        lock (_sessionLock)
            return _sessions.TryGetValue(SafeKey(appPath), out var s) && s.Verdict == Verdict.Allow && DateTime.UtcNow <= s.ExpiresUtc;
    }

    public bool TryGetSession(string appPath, int pid, out Verdict verdict)
    {
        var key = SafeKey(appPath);
        lock (_sessionLock)
        {
            if (!_sessions.TryGetValue(key, out var s))
            {
                verdict = default;
                return false;
            }
            if (DateTime.UtcNow > s.ExpiresUtc)
            {
                _sessions.Remove(key); _onceAllowPids.Remove(key);
                verdict = default;
                return false;
            }
            if (s.Pid != 0 && pid != 0 && s.Pid != pid && !(_onceAllowPids.TryGetValue(key, out var pids) && pids.Contains(pid)))
            {
                // Another instance: the session stays with its process and ends when that one exits.
                verdict = default;
                return false;
            }
            verdict = s.Verdict;
            return true;
        }
    }

    /// <param name="decision">Who decided, logged with <paramref name="ev"/>.</param>
    public void SetVerdict(string appPath, Verdict verdict, ConnectionEvent? ev = null, LogDecision decision = LogDecision.Unknown)
    {
        var program = CurrentPath(appPath);
        var asked = SafeKey(program);
        appPath = FamilyRulePath(program);
        if (verdict == Verdict.Allow)
        {
            // Allowing from the rule list or a notification opens outbound only; an inbound allow set before stays.
            if (ev != null) BlockedLog.Append(ev, verdict, decision);
            var keepInbound = Store.TryGet(appPath, out var saved) && WithoutTimedAllow(saved).InboundVerdict == Verdict.Allow;
            UpdateRule(program, keepInbound ? Verdict.Allow : Verdict.Block, Verdict.Allow, ev?.ProcessId ?? 0,
                inboundUndecided: !keepInbound);
            return;
        }
        if (ev != null) BlockedLog.Append(ev, verdict, decision);
        var key = SafeKey(appPath);
        // Pending until the session or rule is in place, so a block event meanwhile does not hold the app (see UpdateRule).
        lock (_pendingLock) { _pendingHolds.Add(key); _pendingHolds.Add(asked); }
        // Released also when a rule write throws: a key left behind would never let the app be held again.
        lock (_ruleWriteLock)
        try
        {
            var pid = PidIfSameProgram(appPath, ev?.ProcessId ?? 0);
            var knownPfn = KnownPfn(appPath);
            if (verdict == Verdict.Block)
            {
                Wfp.BlockApp(appPath, pid, knownPfn);
                if (asked != key) Wfp.BlockApp(program, PidIfSameProgram(program, ev?.ProcessId ?? 0), knownPfn);
            }
            lock (_sessionLock)
            {
                _sessions.Remove(asked); _onceAllowPids.Remove(asked);
                _sessions.Remove(key); _onceAllowPids.Remove(key);
                _syncedRuleKeys[key] = appPath;
            }
            ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
            var old = Rewrite(appPath);
            Store.Upsert(old with
            {
                Verdict = verdict,
                Direction = Direction.Both,
                InboundVerdict = verdict,
                OutboundVerdict = verdict,
                // Without a live process the name of a running one-time allow stands in: removing the rule later needs it.
                PackageFamilyName = !string.IsNullOrEmpty(pfn) ? pfn : !string.IsNullOrEmpty(old.PackageFamilyName) ? old.PackageFamilyName : knownPfn ?? "",
                ExpiresUtc = null,
                PreviousInboundVerdict = null,
                PreviousOutboundVerdict = null
            });
        }
        finally
        {
            lock (_pendingLock) { _pendingHolds.Remove(key); _pendingHolds.Remove(asked); }
        }
    }

    // A rewritten rule keeps what was learned about the program (created date, version, signer, file data),
    // so the details stay right and a later swap of the program is still caught.
    private AppRule Rewrite(string appPath) => Store.TryGet(appPath, out var old) ? old : new AppRule { AppPath = appPath };

    /// <summary>The rule a time-limited allow goes back to. A lasting decision about one direction ends it: saved along, the
    /// other direction would stay open for good.</summary>
    private static AppRule WithoutTimedAllow(AppRule rule)
    {
        if (rule.ExpiresUtc == null) return rule;
        static Verdict? Decided(Verdict? v) => v == Verdict.Ask ? null : v;
        return rule with
        {
            Verdict = Verdict.Block,
            Direction = Direction.Both,
            InboundVerdict = Decided(rule.PreviousInboundVerdict),
            OutboundVerdict = Decided(rule.PreviousOutboundVerdict),
            ExpiresUtc = null
        };
    }

    /// <summary>Allows only the requested direction; the other keeps a saved rule's value or is blocked, unless <paramref name="alsoInbound"/>. A one-time allow lasts until the process ends.</summary>
    public void AllowRequest(ConnectionEvent ev, bool alsoInbound, bool permanent)
    {
        var pid = PidIfSameProgram(ev.AppPath, ev.ProcessId);
        var existing = Store.TryGet(ev.AppPath, out var saved) ? permanent ? WithoutTimedAllow(saved) : saved : null;
        var inbound = ev.Direction == Direction.Inbound;
        var inVerdict = inbound || alsoInbound ? Verdict.Allow : existing?.EffectiveInboundVerdict ?? Verdict.Block;
        var outVerdict = inbound ? existing?.EffectiveOutboundVerdict ?? Verdict.Block : Verdict.Allow;
        BlockedLog.Append(ev, Verdict.Allow, permanent ? LogDecision.Prompt : LogDecision.Temporary);
        if (permanent)
        {
            UpdateRule(ev.AppPath, inVerdict, outVerdict, pid,
                inboundUndecided: inVerdict == Verdict.Block && existing?.InboundVerdict == null,
                outboundUndecided: outVerdict == Verdict.Block && existing?.OutboundVerdict == null);
            return;
        }

        var key = SafeKey(ev.AppPath);
        // Joining a running one-time allow keeps the directions it opened.
        var (ownIn, ownOut) = (inbound || alsoInbound, !inbound);
        var (ownInVerdict, ownOutVerdict) = (inVerdict, outVerdict);
        var (onceIn, onceOut) = (ownIn, ownOut);
        var livePfn = ProcessIdentity.TryGetPackageFamilyName(pid, ev.AppPath, out var p) && !string.IsNullOrEmpty(p) ? p : null;
        lock (_sessionLock)
            if (RunningOnceAllow(key) is { } running) (onceIn, onceOut) = (onceIn || running.In, onceOut || running.Out);
        if (onceIn) inVerdict = Verdict.Allow;
        if (onceOut) outVerdict = Verdict.Allow;
        lock (_pendingLock) _pendingHolds.Add(key);
        // Released also when the rule write throws, like in UpdateRule.
        lock (_ruleWriteLock)
        try
        {
            // Decided from the list or the tray while this one waited its turn: a one-time allow must not go over that block.
            if (existing?.AsksFor(ev.Direction) != false && Store.TryGet(ev.AppPath, out var decided) && decided.AsksFor(ev.Direction) == false) return;
            Wfp.ApplyAppRule(ev.AppPath, inVerdict, outVerdict, pid);
            var joined = false;
            lock (_sessionLock)
            {
                _reappliedAllows[key] = DateTime.UtcNow;
                if (RunningOnceAllow(key) != null)
                {
                    // Another instance already runs on a one-time allow: this one joins it instead of taking the rule over.
                    var current = _sessions[key];
                    if (pid > 0) _onceAllowPids[key].Add(pid);
                    _sessions[key] = (current.Verdict, current.Pid, current.ExpiresUtc, onceIn || current.In, onceOut || current.Out, current.Pfn ?? livePfn);
                    joined = true;
                }
                else
                {
                    // Without a process to watch, the time limit ends the session. Only its own directions: the instance
                    // whose directions were added has ended meanwhile.
                    _sessions[key] = (Verdict.Allow, pid, pid > 0 ? DateTime.MaxValue : DateTime.UtcNow.Add(SessionTtl), ownIn, ownOut, livePfn);
                    _onceAllowPids[key] = pid > 0 ? new HashSet<int> { pid } : new HashSet<int>();
                }
            }
            if (!joined && (inVerdict, outVerdict) != (ownInVerdict, ownOutVerdict))
            {
                Wfp.ApplyAppRule(ev.AppPath, ownInVerdict, ownOutVerdict, pid);
                // A decision taken since (a block from the list or the tray) ended this one-time allow: it must not be undone.
                if (!HasAllowOnceFor(ev.AppPath))
                {
                    if (Store.TryGet(ev.AppPath, out var now))
                        Wfp.ApplyAppRule(ev.AppPath, now.EffectiveInboundVerdict, now.EffectiveOutboundVerdict, pid);
                    else
                        RemoveFromWfp(ev.AppPath, livePfn);
                }
            }
        }
        finally
        {
            lock (_pendingLock) _pendingHolds.Remove(key);
        }
        RememberOnceAllow(ev.AppPath, livePfn);
        if (pid > 0) EndOnceAllowWhenExited(ev.AppPath, pid);
        // The process that asked is gone (its PID may run another program now), so its one-time allow ends.
        else if (ev.ProcessId > 0) EndOnceAllow(ev.AppPath, 0);
    }

    /// <summary>The directions of a one-time allow an instance still runs on; under <see cref="_sessionLock"/>.</summary>
    private (bool In, bool Out)? RunningOnceAllow(string key) =>
        _sessions.TryGetValue(key, out var s) && s.Verdict == Verdict.Allow && _onceAllowPids.TryGetValue(key, out var live) && live.Count > 0
            ? (s.In, s.Out) : null;

    /// <summary>A one-time direction counts while the saved rule still asks about it: a decision since (also on a sibling
    /// of the package, whose rule this path shares) is the user's later word.</summary>
    internal static bool OnceAllowOpens(bool sessionOpened, AppRule? rule, Direction direction) =>
        sessionOpened && (rule is null || rule.AsksFor(direction));

    /// <summary>Lays the saved rule plus the directions a running one-time allow opened, so laying it again does not close them.</summary>
    private void LayWithOnceAllow(string appPath, AppRule? rule, int pid = 0)
    {
        var (savedIn, savedOut) = rule is null ? (Verdict.Block, Verdict.Block) : (rule.EffectiveInboundVerdict, rule.EffectiveOutboundVerdict);
        var (inVerdict, outVerdict) = (savedIn, savedOut);
        string? sessionPfn = null;
        if (Mode != FirewallMode.Killswitch)
            lock (_sessionLock)
                if (_sessions.TryGetValue(SafeKey(appPath), out var s) && s.Verdict == Verdict.Allow && DateTime.UtcNow <= s.ExpiresUtc)
                {
                    sessionPfn = s.Pfn;
                    if (OnceAllowOpens(s.In, rule, Direction.Inbound)) inVerdict = Verdict.Allow;
                    if (OnceAllowOpens(s.Out, rule, Direction.Outbound)) outVerdict = Verdict.Allow;
                }
        var knownPfn = !string.IsNullOrEmpty(rule?.PackageFamilyName) ? rule.PackageFamilyName : sessionPfn;
        Wfp.ApplyAppRule(appPath, inVerdict, outVerdict, pid, knownPfn);
        // The one-time allow may have ended while this was laid; its end laid the saved rule before this one. Read again:
        // a block saved meanwhile must not be undone by the rule read before.
        if ((inVerdict, outVerdict) != (savedIn, savedOut) && !HasAllowOnceFor(appPath))
        {
            if (Store.TryGet(appPath, out var now))
                Wfp.ApplyAppRule(appPath, now.EffectiveInboundVerdict, now.EffectiveOutboundVerdict, pid, knownPfn);
            else
                RemoveFromWfp(appPath, knownPfn);
        }
    }

    /// <summary>True while a one-time allow of this process covers the direction.</summary>
    public bool OnceAllowCovers(string appPath, int pid, Direction direction)
    {
        if (!TryGetSession(appPath, pid, out var verdict) || verdict != Verdict.Allow) return false;
        var rule = Store.TryGet(appPath, out var saved) ? saved : null;
        lock (_sessionLock)
            return _sessions.TryGetValue(SafeKey(appPath), out var s) && OnceAllowOpens(direction == Direction.Inbound ? s.In : s.Out, rule, direction);
    }

    /// <summary>A one-time allow blocked in its own direction lost its Windows rule (a reset of the Windows Firewall, which the
    /// self-check does not restore without a saved rule): lays the saved rule with the one-time directions again.</summary>
    public void ReenforceOnceAllow(string appPath, int pid)
    {
        if (!IsEnabled || Mode == FirewallMode.Killswitch) return;
        var key = SafeKey(appPath);
        lock (_sessionLock)
            if (!ReapplyDue(_reappliedAllows, key, DateTime.UtcNow)) return;
        lock (_ruleWriteLock)
        {
            FamilyRulePath(appPath);
            LayWithOnceAllow(appPath, Store.TryGet(appPath, out var rule) ? rule : null, PidIfSameProgram(appPath, pid));
        }
    }

    /// <summary>After an update (Store package, WebView2 or Defender version folder) the rule still names the old folder: a block,
    /// removal or expiry from the list would reach only that, while the allow laid here opens the new one. Moved once the old file is gone.</summary>
    /// <returns>Null when the rule was removed meanwhile (here or by the other process): nothing may be laid from the old copy.</returns>
    internal AppRule? FollowUpdate(string appPath, AppRule rule)
    {
        try
        {
            if (!IsSameFileOfNewerVersion(rule.AppPath, appPath) || File.Exists(rule.AppPath)) return rule;
        }
        catch { return rule; }
        return MoveRule(rule, appPath);
    }

    private AppRule? MoveRule(AppRule rule, string appPath, bool otherProgram = false)
    {
        if (Store.MoveTo(rule.AppPath, appPath, otherProgram) is { } moved)
        {
            // The old path is no longer the rule's: a full sync would remove it as gone, and with it the package rules the
            // new version's verdict laid.
            lock (_sessionLock)
            {
                _syncedRuleKeys.Remove(SafeKey(rule.AppPath));
                _syncedRuleKeys[SafeKey(appPath)] = appPath;
            }
            return moved;
        }
        return Store.TryGet(appPath, out var now) ? now : null;
    }

    internal bool IsSynced(string appPath)
    {
        lock (_sessionLock) return _syncedRuleKeys.ContainsKey(SafeKey(appPath));
    }

    /// <summary>A path from a list drawn before <see cref="FollowUpdate"/> moved its rule: the rule's path now. Acting on the
    /// old one would lay a second rule there and leave the new version as it was.</summary>
    /// <param name="removing">The user removes this one row: also finds the rule of a program the update renamed. Not for the cleanup, whose list names programs that are gone. A new verdict gets there by <see cref="FamilyRulePath"/>.</param>
    private string CurrentPath(string appPath, bool removing = false)
    {
        try
        {
            // The other process may have moved the rule since the list was shown.
            Store.TakeInOthers();
            if (!Store.TryGet(appPath, out var rule) || File.Exists(appPath)) return appPath;
            var renamed = removing && PackagePath.TryGetPackageDir(appPath, out var dir) && PackagePath.TryGetPackageDir(rule.AppPath, out var ruleDir)
                && !dir.Equals(ruleDir, StringComparison.OrdinalIgnoreCase);
            return renamed || IsSameFileOfNewerVersion(appPath, rule.AppPath) ? rule.AppPath : appPath;
        }
        catch { return appPath; }
    }

    /// <summary>The path a verdict for this program is laid and saved on: a Store package has one rule, so a verdict for another
    /// of its programs goes to the rule's program. Laid on that other one alone, the list showed a block that left the first open.
    /// The caller lays it on the other one too: one deeper in the package is no companion of the rule's program.</summary>
    private string FamilyRulePath(string appPath)
    {
        try
        {
            if (!Store.TryGet(appPath, out var rule) || SafeKey(rule.AppPath) == SafeKey(appPath)) return appPath;
            // The rule still names the version before an update: moved along first, or the verdict is saved on a path that is gone.
            // While the old version is still there, the rule stays with it and the verdict is laid on both.
            if (IsSameFileOfNewerVersion(rule.AppPath, appPath)) return FollowUpdate(appPath, rule)?.AppPath ?? appPath;
            if (!PackagePath.TryGetPackageDir(appPath, out var dir) || !PackagePath.TryGetPackageDir(rule.AppPath, out var ruleDir)) return appPath;
            if (dir.Equals(ruleDir, StringComparison.OrdinalIgnoreCase)) return rule.AppPath;
            var updated = Path.Combine(dir, Path.GetRelativePath(ruleDir, rule.AppPath));
            // The old version is still there: its rule is the package's.
            if (File.Exists(rule.AppPath)) return rule.AppPath;
            // The update renamed the rule's program: this one takes the rule over, or a second one would contradict it.
            return (File.Exists(updated) ? FollowUpdate(updated, rule) : MoveRule(rule, appPath, otherProgram: true))?.AppPath ?? appPath;
        }
        catch { return appPath; }
    }

    /// <summary>The same file of the program in another version folder: same place inside the package, or (WebView2, Defender,
    /// matched by their stable path) the same name. Another program of the package keeps its own rule.</summary>
    internal static bool IsSameFileOfNewerVersion(string oldPath, string newPath)
    {
        if (SafeKey(oldPath) == SafeKey(newPath)) return false;
        if (PackagePath.TryGetPackageDir(oldPath, out var oldDir) && PackagePath.TryGetPackageDir(newPath, out var newDir))
            return Path.GetRelativePath(oldDir, oldPath).Equals(Path.GetRelativePath(newDir, newPath), StringComparison.OrdinalIgnoreCase);
        return Path.GetFileName(oldPath).Equals(Path.GetFileName(newPath), StringComparison.OrdinalIgnoreCase);
    }

    private void EndOnceAllowWhenExited(string appPath, int pid)
    {
        Process? process = null;
        try
        {
            process = Process.GetProcessById(pid);
            process.Exited += (_, _) =>
            {
                EndOnceAllow(appPath, pid);
                process.Dispose();
            };
            process.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // The process is already gone.
            process?.Dispose();
            EndOnceAllow(appPath, pid);
        }
        catch
        {
            // Fail closed: a program can make itself unwatchable (deny SYNCHRONIZE) to keep its allow forever.
            process?.Dispose();
            EndOnceAllow(appPath, pid);
        }
    }

    private void EndOnceAllow(string appPath, int pid)
    {
        var key = SafeKey(appPath);
        string? pfn = null;
        lock (_sessionLock)
        {
            if (_sessions.TryGetValue(key, out var s))
            {
                pfn = s.Pfn;
                // Other instances still run on this one-time allow.
                if (_onceAllowPids.TryGetValue(key, out var pids) && pids.Remove(pid)) { if (pids.Count > 0) return; }
                // A newer one-time allow for another instance of the program owns the rule now.
                else if (s.Pid != pid) return;
            }
            _sessions.Remove(key); _onceAllowPids.Remove(key);
            _reappliedAllows.Remove(key);
        }
        CloseOnceAllow(appPath, pfn);
    }

    /// <summary>Lays the saved rule again over an ended one-time allow, or removes the program's rules without one.</summary>
    private void CloseOnceAllow(string appPath, string? pfn)
    {
        // In turn with the rule changes: a block given as the program exits would be removed right after it was laid.
        lock (_ruleWriteLock)
        try
        {
            // The program restarted and was allowed once more meanwhile: that allow has its own end.
            if (HasAllowOnceFor(appPath)) return;
            // The one-time allow may have opened a direction the saved rule keeps closed. A Store app's saved rule may
            // be another program's of its package: the one-time allow was laid for this path.
            if (Store.TryGet(appPath, out var saved) && SavedRuleAfterOnceAllow(saved, Mode) is { } verdicts)
            {
                var knownPfn = !string.IsNullOrEmpty(saved.PackageFamilyName) ? saved.PackageFamilyName : pfn;
                Wfp.ApplyAppRule(appPath, verdicts.In, verdicts.Out, knownPfn: knownPfn);
                // A block or removal saved meanwhile must not be undone by the rule read before it, as at enable.
                switch (Recheck(saved, Store.TryGet, Mode == FirewallMode.Killswitch, out var later))
                {
                    case RecheckResult.Remove: RemoveFromWfp(appPath, knownPfn); break;
                    case RecheckResult.Apply: Wfp.ApplyAppRule(appPath, later!.EffectiveInboundVerdict, later.EffectiveOutboundVerdict, knownPfn: knownPfn); break;
                }
            }
            else
                RemoveFromWfp(appPath, pfn);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>The verdicts to lay again for a saved rule; null under the killswitch for a rule with an allow, which then has no Windows rule.</summary>
    internal static (Verdict In, Verdict Out)? SavedRuleAfterOnceAllow(AppRule saved, FirewallMode mode)
    {
        var (inVerdict, outVerdict) = (saved.EffectiveInboundVerdict, saved.EffectiveOutboundVerdict);
        return mode == FirewallMode.Killswitch && (inVerdict == Verdict.Allow || outVerdict == Verdict.Allow) ? null : (inVerdict, outVerdict);
    }

    private void RemoveFromWfp(string appPath, string? knownPfn = null) => Wfp.RemoveApp(appPath, knownPfn: knownPfn);

    /// <summary>The package name saved with the program's rule or running one-time allow: for a program that is not running,
    /// a Store app on another drive has none in its path.</summary>
    private string? KnownPfn(string appPath)
    {
        if (Store.TryGet(appPath, out var rule) && !string.IsNullOrEmpty(rule.PackageFamilyName)) return rule.PackageFamilyName;
        lock (_sessionLock) return _sessions.TryGetValue(SafeKey(appPath), out var s) ? s.Pfn : null;
    }

    /// <summary>Programs of one package that keep rules of their own (SystemApps, a Store app on another drive) share one
    /// package rule: its allow of a direction stays only while another of them allows that direction.</summary>
    internal static bool OtherAllowsPackage(string appPath, string? knownPfn, bool inbound, IEnumerable<AppRule> otherRules)
    {
        var family = FamilyOf(appPath, knownPfn);
        return family != null && otherRules.Any(r => (inbound ? r.EffectiveInboundVerdict : r.EffectiveOutboundVerdict) == Verdict.Allow
            && family.Equals(FamilyOf(r.AppPath, r.PackageFamilyName), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The running one-time allows as rules of what they open: a sibling's keeps the package allow as a saved one does.</summary>
    internal List<AppRule> OnceAllowsAsRules()
    {
        var now = DateTime.UtcNow;
        List<(string Path, bool In, bool Out, string? Pfn)> open;
        lock (_sessionLock)
            open = _sessions.Where(kv => kv.Value.Verdict == Verdict.Allow && now <= kv.Value.ExpiresUtc)
                .Select(kv => (kv.Key, kv.Value.In, kv.Value.Out, kv.Value.Pfn)).ToList();
        return open.Select(o =>
        {
            var rule = Store.TryGet(o.Path, out var saved) ? saved : null;
            return new AppRule
            {
                AppPath = o.Path,
                Verdict = Verdict.Block,
                InboundVerdict = OnceAllowOpens(o.In, rule, Direction.Inbound) ? Verdict.Allow : Verdict.Block,
                OutboundVerdict = OnceAllowOpens(o.Out, rule, Direction.Outbound) ? Verdict.Allow : Verdict.Block,
                // A Store app on another drive has its package name only from the process the allow was laid for.
                PackageFamilyName = o.Pfn ?? "",
            };
        }).ToList();
    }

    private static string? FamilyOf(string appPath, string? knownPfn) =>
        !string.IsNullOrEmpty(knownPfn) ? knownPfn
        : PackagePath.TryGetFamilyName(appPath, out var store) || PackagePath.TryGetSystemAppsFamilyName(appPath, out store) ? store : null;

    private static readonly string OnceAllowListPath = Path.Combine(DataFolderSecurity.DataDirectory, "once-allow.txt");
    private static readonly object _onceListLock = new();

    /// <summary>Lists the program so a crash cannot leave its one-time allow in place.</summary>
    /// <param name="pfn">The package name the live process gave: a Store app on another drive cannot be told by its path,
    /// and without it the next enable would leave its package allow behind.</param>
    private static void RememberOnceAllow(string appPath, string? pfn)
    {
        try
        {
            lock (_onceListLock) File.AppendAllText(OnceAllowListPath, appPath + (string.IsNullOrEmpty(pfn) ? "" : "\t" + pfn) + Environment.NewLine);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
    }

    /// <summary>Path to package name (empty when none was known) of the one-time allows and holds an earlier run left.</summary>
    internal static Dictionary<string, string> TakeLeftoverOnceAllows()
    {
        try
        {
            lock (_onceListLock)
            {
                if (!File.Exists(OnceAllowListPath)) return [];
                var leftovers = ParseOnceAllowList(File.ReadAllLines(OnceAllowListPath));
                File.Delete(OnceAllowListPath);
                return leftovers;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return [];
        }
    }

    /// <summary>One line per entry, "path" or "path TAB package name"; a later line with a name fills one without.</summary>
    internal static Dictionary<string, string> ParseOnceAllowList(IEnumerable<string> lines)
    {
        var leftovers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Where(l => l.Length > 0))
        {
            var tab = line.IndexOf('\t');
            var (path, pfn) = tab < 0 ? (line, "") : (line[..tab], line[(tab + 1)..]);
            if (!leftovers.TryGetValue(path, out var known) || known.Length == 0) leftovers[path] = pfn;
        }
        return leftovers;
    }

    /// <summary>Afterwards a saved rule gets its previous verdicts back; without one the rule goes, so the app asks again.</summary>
    public void AllowUntil(string appPath, Direction direction, DateTime expiresUtc)
    {
        // As a whole: an allow withdrawn between reading and saving would come back when the time is up.
        lock (_ruleWriteLock) AllowUntilInTurn(appPath, direction, expiresUtc);
    }

    private void AllowUntilInTurn(string appPath, Direction direction, DateTime expiresUtc)
    {
        Store.TryGet(appPath, out var before);
        UpdateRule(appPath,
            direction == Direction.Outbound ? Verdict.Block : Verdict.Allow,
            direction == Direction.Inbound ? Verdict.Block : Verdict.Allow,
            expiresUtc: expiresUtc);
        if (before == null || !Store.TryGet(appPath, out var temporary)) return;
        // Extending a time-limited allow keeps what it goes back to.
        // A direction never decided goes back as Ask, so it asks again on its first attempt instead of blocking silently.
        var (previousIn, previousOut) = before.ExpiresUtc != null
            ? (before.PreviousInboundVerdict, before.PreviousOutboundVerdict)
            : (before.AsksFor(Direction.Inbound) ? Verdict.Ask : before.EffectiveInboundVerdict,
               before.AsksFor(Direction.Outbound) ? Verdict.Ask : before.EffectiveOutboundVerdict);
        if (previousIn == null || previousOut == null) return;
        Store.Upsert(temporary with { PreviousInboundVerdict = previousIn, PreviousOutboundVerdict = previousOut });
    }

    /// <summary>Ends a time-limited allow now, the way its expiry does. False when the rule is no longer time-limited:
    /// it ran out while the menu was open, and ending it again would delete the decision it went back to.</summary>
    public bool EndTimedAllow(string appPath)
    {
        // Check and end in one step: the heartbeat ending it meanwhile would leave a rule without its way back.
        lock (_expiryLock)
        lock (_ruleWriteLock)
        {
            if (!Store.TryGet(appPath, out var rule) || rule.ExpiresUtc == null) return false;
            UpdateRule(rule.AppPath, rule.EffectiveInboundVerdict, rule.EffectiveOutboundVerdict, expiresUtc: DateTime.UtcNow);
            RemoveExpiredRules();
            return true;
        }
    }

    private readonly object _expiryLock = new();

    public void RemoveExpiredRules()
    {
        lock (_expiryLock) RemoveExpiredRulesLocked();
    }

    private void RemoveExpiredRulesLocked()
    {
        var now = DateTime.UtcNow;
        foreach (var expired in Store.All.Where(r => r.IsExpired(now)).ToList())
        {
            // Read again in turn with the rule changes: a block or "permanent" given while the ones before were laid stays.
            lock (_ruleWriteLock)
            try
            {
                if (!Store.TryGet(expired.AppPath, out var rule) || !rule.IsExpired(now)) continue;
                if (rule is { PreviousInboundVerdict: { } previousIn, PreviousOutboundVerdict: { } previousOut })
                    UpdateRule(rule.AppPath,
                        previousIn == Verdict.Ask ? Verdict.Block : previousIn,
                        previousOut == Verdict.Ask ? Verdict.Block : previousOut,
                        inboundUndecided: previousIn == Verdict.Ask, outboundUndecided: previousOut == Verdict.Ask);
                else
                    RemoveRule(rule.AppPath);
            }
            catch { }
        }
    }

    /// <summary>Blocks the requested direction; one the user allowed before stays allowed, without one the whole program is blocked.</summary>
    /// <param name="timedOut">The prompt ran out and blocked on its own.</param>
    public void BlockRequest(ConnectionEvent ev, bool timedOut = false)
    {
        var decision = timedOut ? LogDecision.Timeout : LogDecision.Prompt;
        var inbound = ev.Direction == Direction.Inbound;
        if (Store.TryGet(ev.AppPath, out var saved) && WithoutTimedAllow(saved) is var r
            && (inbound ? r.EffectiveOutboundVerdict : r.EffectiveInboundVerdict) == Verdict.Allow)
        {
            BlockedLog.Append(ev, Verdict.Block, decision);
            UpdateRule(ev.AppPath, inbound ? Verdict.Block : Verdict.Allow, inbound ? Verdict.Allow : Verdict.Block, ev.ProcessId);
            return;
        }
        SetVerdict(ev.AppPath, Verdict.Block, ev, decision);
    }

    /// <summary>A decision taken from the notifications, for the direction that asked.</summary>
    public void DecideLater(string appPath, bool inbound, bool allow)
    {
        // Without a remote address nothing goes into the log: the connection is long over.
        var ev = new ConnectionEvent { AppPath = appPath, RemoteAddress = "", Direction = inbound ? Direction.Inbound : Direction.Outbound };
        if (!allow) BlockRequest(ev);
        else if (inbound) AllowRequest(ev, alsoInbound: false, permanent: true);
        else SetVerdict(appPath, Verdict.Allow);
    }

    /// <summary>The direction has a verdict: a saved rule that does not ask about it. A running one-time allow settles both, as the
    /// monitor does not ask during it: a verdict on the other direction would end it.</summary>
    public bool IsDecided(string appPath, Direction direction) =>
        Store.TryGet(appPath, out var rule) && !rule.AsksFor(direction) || HasAllowOnceFor(appPath);

    /// <returns>False when the rule could not be saved: it works until the next start and is lost then.</returns>
    public bool UpdateRule(string appPath, Verdict inVerdict, Verdict outVerdict, int pid = 0, DateTime? expiresUtc = null,
        bool inboundUndecided = false, bool outboundUndecided = false)
    {
        var program = CurrentPath(appPath);
        var asked = SafeKey(program);
        appPath = FamilyRulePath(program);
        var askedPid = PidIfSameProgram(program, pid);
        pid = PidIfSameProgram(appPath, pid);
        var key = SafeKey(appPath);
        // Counts as pending until the rule is saved: a block event in between finds neither rule nor session and must not hold the app.
        lock (_pendingLock) { _pendingHolds.Add(key); _pendingHolds.Add(asked); }
        lock (_ruleWriteLock)
        try
        {
            var knownPfn = KnownPfn(appPath);
            lock (_sessionLock)
            {
                _sessions.Remove(asked); _onceAllowPids.Remove(asked);
                _sessions.Remove(key); _onceAllowPids.Remove(key);
                _syncedRuleKeys[key] = appPath;
                if (inVerdict == Verdict.Allow || outVerdict == Verdict.Allow)
                    _reappliedAllows[key] = DateTime.UtcNow;
                else
                    _reappliedAllows.Remove(key);
            }

            Wfp.ApplyAppRule(appPath, inVerdict, outVerdict, pid, knownPfn);
            if (asked != key) Wfp.ApplyAppRule(program, inVerdict, outVerdict, askedPid, knownPfn);

            ProcessIdentity.TryGetPackageFamilyName(pid, appPath, out var pfn);
            var overallVerdict = (inVerdict == Verdict.Allow || outVerdict == Verdict.Allow) ? Verdict.Allow : Verdict.Block;
            var direction = (inVerdict == Verdict.Allow && outVerdict == Verdict.Allow) || (inVerdict == Verdict.Block && outVerdict == Verdict.Block)
                ? Direction.Both
                : (inVerdict == Verdict.Allow ? Direction.Inbound : Direction.Outbound);

            var previous = Store.TryGet(appPath, out var existing) ? existing : null;
            var old = Rewrite(appPath);
            return Store.Upsert(old with
            {
                Verdict = overallVerdict,
                Direction = direction,
                // null = never decided: the direction stays blocked but asks on its first attempt (AppRule.AsksFor).
                InboundVerdict = inboundUndecided ? null : inVerdict,
                OutboundVerdict = outboundUndecided ? null : outVerdict,
                // Without a live process the name of a running one-time allow stands in: removing the rule later needs it.
                PackageFamilyName = !string.IsNullOrEmpty(pfn) ? pfn : !string.IsNullOrEmpty(old.PackageFamilyName) ? old.PackageFamilyName : knownPfn ?? "",
                ExpiresUtc = expiresUtc,
                // A temporary allow edited before it expires must still bring back what it replaced.
                PreviousInboundVerdict = expiresUtc != null ? previous?.PreviousInboundVerdict : null,
                PreviousOutboundVerdict = expiresUtc != null ? previous?.PreviousOutboundVerdict : null
            });
        }
        finally
        {
            lock (_pendingLock) { _pendingHolds.Remove(key); _pendingHolds.Remove(asked); }
        }
    }

    // In turn with the self-healing, like every rule change: an allow it read before would come back after the removal.
    public void RemoveRule(string appPath)
    {
        lock (_ruleWriteLock) RemoveRuleInTurn(appPath);
    }

    private void RemoveRuleInTurn(string appPath)
    {
        appPath = CurrentPath(appPath, removing: true);
        var key = SafeKey(appPath);
        // Before the session goes: its name removes the package allow a one-time allow laid.
        var knownPfn = KnownPfn(appPath);
        lock (_pendingLock) _pendingHolds.Remove(key);
        lock (_sessionLock)
        {
            _sessions.Remove(key); _onceAllowPids.Remove(key);
            _reappliedAllows.Remove(key);
            _syncedRuleKeys.Remove(key);
        }
        Store.Remove(appPath);
        // An older version could save two rules in one Store package: the other one covers this program now, and a removal
        // would take its package block along.
        if (TryGetLaidRule(appPath, out var family)) LayWithOnceAllow(appPath, family);
        else RemoveFromWfp(appPath, knownPfn);
    }

    /// <summary>Withdraws an allow found wrong by a check that takes seconds; false when the user blocked or removed the program meanwhile.</summary>
    public bool RevokeAllow(string appPath)
    {
        lock (_ruleWriteLock)
        {
            if (!Store.TryGet(appPath, out var now) || !AllowsAny(now) || SafeKey(now.AppPath) != SafeKey(appPath)) return false;
            RemoveRuleInTurn(appPath);
            return true;
        }
    }

    public void ReplaceAllRules(IEnumerable<AppRule> rules)
    {
        List<AppRule> previous;
        List<(string Key, string? Pfn)> dropped, coveredNow;
        // Only the list change in turn with the self-healing: laying hundreds of rules takes many seconds, and the sync
        // reads each rule again before and after it is laid.
        lock (_ruleWriteLock)
        {
            previous = Store.All.ToList();
            var incoming = rules.ToList();
            // The one-time allow of a program without a rule before or after stays: its end removes it, with the package name it keeps.
            var ruled = previous.Concat(incoming).Select(r => SafeKey(r.AppPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            List<(string Key, string? Pfn)> sessions;
            lock (_sessionLock) sessions = _sessions.Select(kv => (kv.Key, kv.Value.Pfn)).ToList();
            // A rule may cover a program by its package or version folder (WebView2, Defender): nothing lays that path, so its
            // one-time allow is closed here, once the new rules are in.
            dropped = SessionsEndedByReplace(sessions, ruled, k => Store.TryGet(k, out _));
            lock (_pendingLock) _pendingHolds.Clear();
            lock (_sessionLock)
            {
                foreach (var (key, _) in dropped)
                {
                    _sessions.Remove(key); _onceAllowPids.Remove(key);
                }
                _reappliedAllows.Clear();
                foreach (var r in previous)
                {
                    _syncedRuleKeys[SafeKey(r.AppPath)] = r.AppPath;
                }
            }
            Store.ReplaceAll(incoming);
            coveredNow = SessionsEndedByReplace(sessions.Except(dropped).ToList(), new HashSet<string>(), k => Store.TryGet(k, out _));
            lock (_sessionLock)
                foreach (var (key, _) in coveredNow)
                {
                    _sessions.Remove(key); _onceAllowPids.Remove(key);
                }
        }
        // A backup made during a time-limited allow would open the program again until the next beat.
        RemoveExpiredRules();
        DropIneffectiveAllows();
        SyncStoreToWfp(previous);
        // Also a program with a rule: a rule without a package name cannot take back the package allow its one-time allow laid.
        // Not over a one-time allow given while the rules were laid: its own end closes it.
        // Checked and closed in turn with the rule changes: a one-time allow given in between would lose its rule.
        foreach (var (key, pfn) in dropped.Concat(coveredNow)) lock (_ruleWriteLock) if (!HasAllowOnceFor(key)) CloseOnceAllow(key, pfn);
    }

    /// <summary>The one-time allows a restore ends: of a program with a rule before or after it, or one a rule covers by
    /// its package or version folder. Any other runs on; its end removes it.</summary>
    internal static List<(string Key, string? Pfn)> SessionsEndedByReplace(
        IReadOnlyList<(string Key, string? Pfn)> sessions, IReadOnlySet<string> ruled, Func<string, bool> covered) =>
        sessions.Where(s => ruled.Contains(s.Key) || covered(s.Key)).ToList();

    /// <summary>An svchost allow never becomes a Windows rule (it would open every hosted service); one from an older version or backup would only look allowed.</summary>
    private void DropIneffectiveAllows()
    {
        Store.RemoveWhere(r => RealFirewall.IsSharedServiceHost(r.AppPath) && !r.AppPath.Equals("System", StringComparison.OrdinalIgnoreCase)
            && (r.EffectiveInboundVerdict == Verdict.Allow || r.EffectiveOutboundVerdict == Verdict.Allow));
    }

    public void ClearAllRules() => RemoveRules(Store.All.Select(r => r.AppPath).ToList());

    /// <summary>Like RemoveRule for each path, but with one save instead of one per rule; one-time allows stay.</summary>
    public void RemoveRules(IReadOnlyCollection<string> appPaths)
    {
        List<AppRule> removed;
        var dropped = new List<(string Key, string? Pfn)>();
        // Only the list change in turn with the self-healing, as in ReplaceAllRules.
        lock (_ruleWriteLock)
        {
            var keys = appPaths.Select(p => SafeKey(CurrentPath(p))).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var all = Store.All.ToList();
            removed = all.Where(r => keys.Contains(SafeKey(r.AppPath))).ToList();
            if (removed.Count == 0) return;
            lock (_pendingLock) foreach (var r in removed) _pendingHolds.Remove(SafeKey(r.AppPath));
            lock (_sessionLock)
            {
                foreach (var r in removed)
                {
                    var key = SafeKey(r.AppPath);
                    if (_sessions.TryGetValue(key, out var s)) dropped.Add((key, s.Pfn));
                    _sessions.Remove(key); _onceAllowPids.Remove(key);
                    _syncedRuleKeys[key] = r.AppPath;
                }
            }
            Store.RemoveWhere(r => keys.Contains(SafeKey(r.AppPath)));
        }
        // Removes the Windows rules of every entry that was synced before.
        SyncStoreToWfp(removed);
        // A rule without a package name cannot take back the package allow a running one-time allow laid; its session can.
        foreach (var (key, pfn) in dropped) lock (_ruleWriteLock) if (!HasAllowOnceFor(key)) CloseOnceAllow(key, pfn);
    }

    /// <summary>The PID while it still runs <paramref name="appPath"/>, else 0: a decision can come minutes later, and a reused PID would hand the allow to another app.</summary>
    internal static int PidIfSameProgram(string appPath, int pid)
        => pid > 0 && ProcessIdentity.GetImagePath(pid) is { } image && SafeKey(image) == SafeKey(appPath) ? pid : 0;

    /// <summary>True, and stamps the key, when its allow was not applied within <see cref="ReapplyPause"/>.</summary>
    internal static bool ReapplyDue(Dictionary<string, DateTime> applied, string key, DateTime nowUtc)
    {
        // A clock set back counts as due, else the key would stay blocked until the clock catches up.
        if (applied.TryGetValue(key, out var at) && nowUtc >= at && nowUtc - at < ReapplyPause) return false;
        applied[key] = nowUtc;
        return true;
    }

    private static string SafeKey(string appPath)
    {
        try { return AppRule.Normalize(appPath); }
        catch { return appPath; }
    }

    public void Dispose()
    {
        lock (_stateLock) _released = true;
        Disable();
        Monitor.Dispose();
        Wfp.Dispose();
    }
}
