using GimboWall.Common;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Rules;

namespace GimboWall.Service.Engine;

public enum ProgramState { Present, Missing, Unverifiable }

/// <param name="Unavailable">Rules on a drive or share that is away right now; they stay.</param>
public sealed record CleanupScan(IReadOnlyList<AppRule> Missing, int Unavailable);

/// <summary>Only a ready local fixed disk proves a program gone: a USB stick, share or locked drive that is away must never cost a rule. No network access.</summary>
public static class RuleCleanup
{
    public static ProgramState Classify(string? appPath, string? packageFamilyName = null, Dictionary<string, bool>? drives = null)
    {
        // "System", relative entries, UNC and device paths (\\?\, \\.\).
        if (string.IsNullOrWhiteSpace(appPath) || appPath.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathFullyQualified(appPath))
            return ProgramState.Unverifiable;
        string root;
        try { root = Path.GetPathRoot(appPath) ?? ""; }
        catch { return ProgramState.Unverifiable; }
        drives ??= new(StringComparer.OrdinalIgnoreCase);
        if (!drives.TryGetValue(root, out var localFixed))
            drives[root] = localFixed = IsLocalFixedDrive(root);
        if (!localFixed) return ProgramState.Unverifiable;

        try
        {
            File.GetAttributes(appPath);
            return ProgramState.Present;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // shortcut: a Store app is only proven gone by listing WindowsApps (admin only) or asking PackageManager;
            // until then its rules stay (a rule on an old version folder still matches the installed siblings). Upgrade when Store rules pile up.
            if (!string.IsNullOrEmpty(packageFamilyName) || PackagePath.TryGetFamilyName(appPath, out _))
                return ProgramState.Unverifiable;
            // RuleStore lets these rules cover later versions, so the old version folder being gone proves nothing.
            if (RuleStore.StableWebViewPath(appPath) != null || RuleStore.StableDefenderPath(appPath) != null)
                return ProgramState.Unverifiable;
            return MayLieElsewhere(appPath, root) ? ProgramState.Unverifiable : ProgramState.Missing;
        }
        catch
        {
            return ProgramState.Unverifiable; // access denied and the like: it may well exist
        }
    }

    public static CleanupScan Scan(IEnumerable<AppRule> rules)
    {
        var drives = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var away = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<AppRule>();
        var unavailable = 0;
        foreach (var rule in rules)
        {
            var state = Classify(rule.AppPath, rule.PackageFamilyName, drives);
            if (state == ProgramState.Missing) missing.Add(rule);
            // Only a drive letter that is not there right now is worth a word; shares, locked files and "System" are not.
            else if (state == ProgramState.Unverifiable && IsOnAbsentDrive(rule.AppPath, away))
                unavailable++;
        }
        return new CleanupScan(missing, unavailable);
    }

    public static HashSet<string> MissingPaths(IEnumerable<string?> paths)
    {
        var drives = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        return paths.Where(p => p != null).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => Classify(p, null, drives) == ProgramState.Missing)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)!;
    }

    public static int CountNotificationsOfMissingPrograms(IReadOnlyList<AppNotification> notifications)
    {
        var gone = MissingPaths(notifications.Select(n => n.AppPath));
        return notifications.Count(n => n.AppPath != null && gone.Contains(n.AppPath));
    }

    /// <returns>How many notifications were removed (one save).</returns>
    public static int RemoveNotificationsOfMissingPrograms(NotificationStore store)
    {
        var gone = MissingPaths(store.All.Select(n => n.AppPath));
        return gone.Count == 0 ? 0 : store.RemoveAll(n => n.AppPath != null && gone.Contains(n.AppPath));
    }

    private static bool IsLocalFixedDrive(string root)
    {
        try
        {
            var drive = new DriveInfo(root);
            return drive.DriveType == DriveType.Fixed && drive.IsReady;
        }
        catch { return false; }
    }

    /// <summary>Directly on a drive no folder tells whether another disk has the letter now; only the system drive never changes.</summary>
    internal static bool LiesInRootOfOtherDrive(string appPath, string root) =>
        Path.GetDirectoryName(appPath)?.Length <= root.Length
        && !root.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);

    /// <summary>Maybe only out of reach: its first-level folder is gone too (another disk on the letter) or a folder on the way is a link or mount point.</summary>
    private static bool MayLieElsewhere(string appPath, string root)
    {
        if (LiesInRootOfOtherDrive(Path.GetFullPath(appPath), root)) return true;
        for (var dir = Path.GetDirectoryName(Path.GetFullPath(appPath)); dir != null && dir.Length > root.Length; dir = Path.GetDirectoryName(dir))
        {
            try
            {
                if (File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) return true;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                if (Path.GetDirectoryName(dir)?.Length <= root.Length) return true;
            }
            catch { return true; }
        }
        return false;
    }

    private static bool IsOnAbsentDrive(string? path, Dictionary<string, bool> away)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathFullyQualified(path))
            return false;
        try
        {
            var root = Path.GetPathRoot(path) ?? "";
            if (!away.TryGetValue(root, out var absent))
            {
                var drive = new DriveInfo(root);
                // IsReady on a mapped drive whose server is out of reach waits for the network timeout, on every list rebuild.
                var type = drive.DriveType;
                away[root] = absent = type == DriveType.NoRootDirectory || (type != DriveType.Network && !drive.IsReady);
            }
            return absent;
        }
        catch { return false; }
    }
}
