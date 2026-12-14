using GimboWall.Common;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Service.Engine;

public enum ProgramState { Present, Missing, Unverifiable }

/// <param name="Unavailable">Rules on a drive or share that is away right now; they stay.</param>
public sealed record CleanupScan(IReadOnlyList<AppRule> Missing, int Unavailable);

/// <summary>
/// Finds rules of uninstalled programs. Only a ready local fixed disk can prove a program gone:
/// a USB stick, a share or a locked drive that is away must never cost the user a rule.
/// One file lookup per program, no network access.
/// </summary>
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
        // shortcut: a volume mounted into a folder counts as its parent drive; check GetVolumePathName if unplugged mount points ever lose rules.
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
            return ProgramState.Missing;
        }
        catch
        {
            return ProgramState.Unverifiable; // access denied and the like: it may well exist
        }
    }

    public static CleanupScan Scan(IEnumerable<AppRule> rules)
    {
        var drives = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<AppRule>();
        var unavailable = 0;
        foreach (var rule in rules)
        {
            var state = Classify(rule.AppPath, rule.PackageFamilyName, drives);
            if (state == ProgramState.Missing) missing.Add(rule);
            // Only rules on a drive that is away are worth a word; "System" and Store apps are never checked.
            else if (state == ProgramState.Unverifiable && Path.IsPathFullyQualified(rule.AppPath) && string.IsNullOrEmpty(rule.PackageFamilyName)
                     && !PackagePath.TryGetFamilyName(rule.AppPath, out _))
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
}
