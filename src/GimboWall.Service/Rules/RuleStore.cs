using System.Diagnostics;
using System.Text.Json;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;

namespace GimboWall.Service.Rules;

public sealed class RuleStore
{
    private readonly string _path;
    private readonly Dictionary<string, AppRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly object _saveLock = new();
    private DateTime _lastWriteUtc = DateTime.MinValue;

    public event Action? Changed;

    /// <summary>Raised when the rules could not be written: the change holds only until the next start.</summary>
    public event Action? SaveFailed;

    public RuleStore(string? path = null)
    {
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "rules.json");
        Load();
    }

    public IReadOnlyCollection<AppRule> All { get { lock (_lock) return _rules.Values.ToList(); } }

    public bool TryGet(string appPath, out AppRule rule)
    {
        lock (_lock)
        {
            try
            {
                if (_rules.TryGetValue(AppRule.Normalize(appPath), out rule!)) return true;
            }
            catch { }

            if (PackagePath.TryGetFamilyName(appPath, out var pfn))
            {
                foreach (var r in _rules.Values)
                {
                    var rulePfn = r.PackageFamilyName;
                    if (string.IsNullOrEmpty(rulePfn))
                        PackagePath.TryGetFamilyName(r.AppPath, out rulePfn);
                    if (!string.IsNullOrEmpty(rulePfn) && pfn.Equals(rulePfn, StringComparison.OrdinalIgnoreCase))
                    {
                        rule = r;
                        return true;
                    }
                }
            }

            if (TryGetVersionedWebViewRule(appPath, out rule))
                return true;

            if (TryGetVersionedDefenderRule(appPath, out rule))
                return true;

            rule = null!;
            return false;
        }
    }

    /// <returns>False when the file could not be written: the rule only lasts until the next start.</returns>
    public bool Upsert(AppRule rule)
    {
        // Every write saves the whole list: what the other process (app or service) wrote since is taken in first, or a
        // withdrawn allow would come back from this copy. Under the save lock, so the reload never drops a change of
        // another thread that is not saved yet.
        lock (_saveLock)
        {
            TakeInOthers();
            lock (_lock)
            {
                var key = AppRule.Normalize(rule.AppPath);
                // A fresh allow trusts the file just shown: an old hash or signer would revoke it at once if the program updated while blocked.
                if (Allows(rule) && (!_rules.TryGetValue(key, out var old) || !Allows(old)))
                    rule = rule with { LastKnownHash = null, LastKnownSigner = null };
                _rules[key] = rule;
            }
            return Save();
        }
    }

    private static bool Allows(AppRule r) => r.EffectiveOutboundVerdict == Verdict.Allow || r.EffectiveInboundVerdict == Verdict.Allow;

    /// <summary>Copies only file metadata (version, size, time, icon hash, signer); verdicts stay and a rule removed meanwhile is not brought back.</summary>
    public void UpdateMetadata(AppRule metadata)
    {
        lock (_saveLock)
        {
            TakeInOthers();
            lock (_lock)
            {
                var key = AppRule.Normalize(metadata.AppPath);
                if (!_rules.TryGetValue(key, out var current)) return;
                _rules[key] = current with
                {
                    LastKnownVersion = metadata.LastKnownVersion,
                    LastKnownFileSize = metadata.LastKnownFileSize,
                    LastKnownWriteTimeUtc = metadata.LastKnownWriteTimeUtc,
                    LastKnownIconHash = metadata.LastKnownIconHash,
                    LastKnownSigner = metadata.LastKnownSigner,
                    LastKnownHash = metadata.LastKnownHash,
                };
            }
            Save();
        }
    }

    /// <summary>Moves a rule to the same program in a newer version folder; null when it is gone or the new path has its own.</summary>
    /// <param name="otherProgram">The update renamed the program: signer and content known of the old file say nothing about this one.</param>
    public AppRule? MoveTo(string fromPath, string toPath, bool otherProgram = false)
    {
        lock (_saveLock)
        {
            TakeInOthers();
            AppRule moved;
            lock (_lock)
            {
                var from = AppRule.Normalize(fromPath);
                var to = AppRule.Normalize(toPath);
                if (from == to || _rules.ContainsKey(to) || !_rules.TryGetValue(from, out var rule)) return null;
                _rules.Remove(from);
                moved = rule with { AppPath = toPath };
                if (otherProgram)
                    moved = moved with
                    {
                        LastKnownVersion = null, LastKnownFileSize = null, LastKnownWriteTimeUtc = null,
                        LastKnownIconHash = null, LastKnownSigner = null, LastKnownHash = null,
                    };
                _rules[to] = moved;
            }
            Save();
            return moved;
        }
    }

    public void Remove(string appPath)
    {
        lock (_saveLock)
        {
            TakeInOthers();
            lock (_lock) _rules.Remove(AppRule.Normalize(appPath));
            Save();
        }
    }

    public void ReplaceAll(IEnumerable<AppRule> rules)
    {
        var next = Usable(rules);
        lock (_saveLock)
        {
            lock (_lock)
            {
                _rules.Clear();
                foreach (var kv in next) _rules[kv.Key] = kv.Value;
            }
            // Meant to replace whatever the file holds.
            _unreadable = false;
            Save();
        }
    }

    /// <summary>The rules by key, without entries whose path is empty or unusable (hand-edited or foreign files).</summary>
    private static Dictionary<string, AppRule> Usable(IEnumerable<AppRule?> rules)
    {
        var next = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rules)
        {
            if (r == null || string.IsNullOrWhiteSpace(r.AppPath)) continue;
            try { next[AppRule.Normalize(r.AppPath)] = r; }
            catch (Exception ex) { Debug.WriteLine($"RuleStore: skipped unusable rule path: {ex.Message}"); }
        }
        return next;
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var json = AtomicFile.ReadAllTextRetrying(_path);
            var list = JsonSerializer.Deserialize<List<AppRule>>(json);
            if (list == null) return;
            var next = Usable(list);
            lock (_lock) foreach (var kv in next) _rules[kv.Key] = kv.Value;
            _lastWriteUtc = new FileInfo(_path).LastWriteTimeUtc;
        }
        catch (Exception ex)
        {
            // Held by a scanner or backup: the rules in it are fine, and saving the empty list over them would lose them all.
            // Not saved until a reload reads it. Broken contents are kept aside instead, and the next save replaces them.
            if (ex is IOException or UnauthorizedAccessException) _unreadable = true;
            Debug.WriteLine($"RuleStore: could not load rules: {ex.Message}");
            AtomicFile.PreserveUnreadable(_path);
        }
    }

    /// <summary>Lets the service pick up the rules the desktop app stores while both run. Also true when a write took them
    /// in first: the owner must still lay them.</summary>
    public bool ReloadIfChanged() => Reload() | Interlocked.Exchange(ref _takenInByWrite, 0) == 1;

    /// <summary>The list is the one in the file: false while the file is held and holds something newer, or was never read.</summary>
    public bool IsCurrent()
    {
        try
        {
            var info = new FileInfo(_path);
            lock (_lock) return !_unreadable && (!info.Exists || _lastWriteUtc == info.LastWriteTimeUtc);
        }
        catch { return false; }
    }

    private int _takenInByWrite;
    private volatile bool _unreadable;

    /// <summary>rules.json could not be read at start and has not been read since: the list is empty, not the user's.</summary>
    public bool LoadFailed => _unreadable;

    /// <summary>Removes every rule that matches, judged on what the other process wrote last: a list built from this copy
    /// would write back an allow it withdrew meanwhile.</summary>
    public void RemoveWhere(Func<AppRule, bool> drop)
    {
        lock (_saveLock)
        {
            TakeInOthers();
            lock (_lock)
            {
                var gone = _rules.Where(kv => drop(kv.Value)).Select(kv => kv.Key).ToList();
                if (gone.Count == 0) return;
                foreach (var key in gone) _rules.Remove(key);
            }
            Save();
        }
    }

    /// <summary>Takes in what the other process wrote; also before a path is looked up for a change (a rule it moved meanwhile).</summary>
    public void TakeInOthers()
    {
        if (Reload()) Interlocked.Exchange(ref _takenInByWrite, 1);
    }

    // Under the save lock: between a write's change and its save, a reload would drop that change.
    private bool Reload()
    {
        lock (_saveLock) return ReloadLocked();
    }

    private bool ReloadLocked()
    {
        try
        {
            var info = new FileInfo(_path);
            if (!info.Exists)
            {
                _unreadable = false;
                return false;
            }
            var stamp = info.LastWriteTimeUtc;
            lock (_lock)
            {
                if (_lastWriteUtc == stamp) return false;
            }

            // As patient as the save: held for a moment, a failed read followed by a save that waits would write this older list over the newer file.
            var json = AtomicFile.ReadAllTextRetrying(_path);
            // Parsed apart and swapped in whole: a failure halfway left a partial list, which the next save wrote over the rest.
            var next = Usable(JsonSerializer.Deserialize<List<AppRule>>(json) ?? []);
            // Unread until now, the list held only what the user decided since the start: that is newer than the file and kept.
            var decidedMeanwhile = false;
            lock (_lock)
            {
                decidedMeanwhile = _unreadable && _rules.Count > 0;
                if (decidedMeanwhile) foreach (var kv in _rules) next[kv.Key] = kv.Value;
                _rules.Clear();
                foreach (var kv in next) _rules[kv.Key] = kv.Value;
                _lastWriteUtc = stamp;
            }
            _unreadable = false;
            if (decidedMeanwhile) Save();
            return true;
        }
        catch (Exception ex)
        {
            // Unreadable at the start and broken now that it opens: kept aside like at the start, else every save failed for the session.
            if (_unreadable && ex is JsonException)
            {
                AtomicFile.PreserveUnreadable(_path);
                _unreadable = false;
            }
            Debug.WriteLine($"RuleStore: could not reload rules: {ex.Message}");
            return false;
        }
    }

    private bool Save()
    {
        try
        {
            // Snapshot inside the write lock, so an older snapshot can never overwrite a newer file.
            lock (_saveLock)
            {
                if (_unreadable) throw new IOException("rules.json has not been read yet");
                List<AppRule> snap;
                lock (_lock) snap = _rules.Values.ToList();
                var json = JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true });
                AtomicFile.WriteAllText(_path, json);
                try { _lastWriteUtc = new FileInfo(_path).LastWriteTimeUtc; } catch { }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RuleStore: could not save rules: {ex.Message}");
            try { SaveFailed?.Invoke(); } catch { }
            return false;
        }
        try { Changed?.Invoke(); }
        catch (Exception ex) { Debug.WriteLine($"RuleStore: a change handler failed: {ex.Message}"); }
        return true;
    }

    private bool TryGetVersionedWebViewRule(string appPath, out AppRule rule)
    {
        rule = null!;
        var stablePath = StableWebViewPath(appPath);
        if (stablePath == null) return false;

        foreach (var candidate in _rules.Values)
        {
            if (StableWebViewPath(candidate.AppPath) == stablePath)
            {
                rule = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryGetVersionedDefenderRule(string appPath, out AppRule rule)
    {
        rule = null!;
        var stablePath = StableDefenderPath(appPath);
        if (stablePath == null) return false;

        foreach (var candidate in _rules.Values)
        {
            if (StableDefenderPath(candidate.AppPath) == stablePath)
            {
                rule = candidate;
                return true;
            }
        }

        return false;
    }

    public static string? StableDefenderPath(string path)
    {
        try
        {
            var fileName = Path.GetFileName(path);
            if (string.IsNullOrEmpty(fileName)) return null;

            bool isDefenderBinary =
                fileName.Equals("MpDefenderCoreService.exe", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("MsMpEng.exe", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("NisSrv.exe", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("MpCmdRun.exe", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("smartscreen.exe", StringComparison.OrdinalIgnoreCase);

            if (!isDefenderBinary) return null;

            // Only the system copy: a smartscreen.exe elsewhere must not borrow its rule.
            if (fileName.Equals("smartscreen.exe", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(path).Equals(Path.Combine(Environment.SystemDirectory, "smartscreen.exe"), StringComparison.OrdinalIgnoreCase)
                    ? "security:smartscreen.exe"
                    : null;

            // Only the admin-protected install folders: a copy elsewhere must not borrow the rule.
            return IsUnder(path, DefenderPlatformRoot) || IsUnder(path, DefenderProgramRoot)
                ? $"defender:{fileName.ToLowerInvariant()}"
                : null;
        }
        catch
        {
            return null;
        }
    }

    // Once per process: the log filter asks for every Defender row.
    internal static readonly string DefenderPlatformRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender", "Platform") + @"\";

    private static readonly string DefenderProgramRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender") + @"\";

    /// <summary>True when the full path lies below <paramref name="root"/>, which ends with a backslash.</summary>
    internal static bool IsUnder(string path, string root)
    {
        try { return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static string? StableWebViewPath(string path)
    {
        // Version folders below %LOCALAPPDATA% are user-writable: any program could take a newer version's name there.
        if (!Wfp.HostAppResolver.IsSharedRuntime(path)) return null;
        try
        {
            var fileName = Path.GetFileName(path);
            if (!fileName.Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase))
                return null;

            var versionDir = Directory.GetParent(path);
            var applicationDir = versionDir?.Parent;
            if (applicationDir == null ||
                !applicationDir.Name.Equals("Application", StringComparison.OrdinalIgnoreCase))
                return null;

            return AppRule.Normalize(Path.Combine(applicationDir.FullName, fileName));
        }
        catch
        {
            return null;
        }
    }
}
