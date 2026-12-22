using System.IO;

namespace GimboWall.Common;

/// <summary>WindowsApps folders are versioned; the package family name is stable across updates.</summary>
public static class PackagePath
{
    public static bool TryGetFamilyName(string? path, out string familyName)
    {
        familyName = "";
        return TryGetPackageFullName(path, out var fullName) && FamilyFromFullName(fullName, out familyName);
    }

    private static bool FamilyFromFullName(string fullName, out string familyName)
    {
        familyName = "";
        var parts = fullName.Split('_');
        if (parts.Length < 5) return false;

        var publisherId = parts[^1];
        var name = string.Join('_', parts.Take(parts.Length - 4));
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(publisherId)) return false;

        familyName = $"{name}_{publisherId}";
        return true;
    }

    /// <summary>SystemApps folders carry the family name itself (name_publisherId). Only for removing package rules:
    /// matching rules by it would merge every program of such a package into one rule.</summary>
    public static bool TryGetSystemAppsFamilyName(string? path, out string familyName)
    {
        familyName = "";
        if (!TryGetWindowsAppsRootAndFullName(path, out var appsRoot, out var fullName)
            || !appsRoot.Equals(PackageRoots[1].TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;
        var parts = fullName.Split('_');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) return false;
        familyName = fullName;
        return true;
    }

    /// <summary>Only WindowsApps: a SystemApps folder holds unrelated system programs (Search, touch keyboard, Windows Backup),
    /// which must not share one program's rule.</summary>
    public static bool TryGetPackageDir(string? path, out string packageDir)
    {
        packageDir = "";
        if (!TryGetWindowsAppsRootAndFullName(path, out var appsRoot, out var fullName)
            || !appsRoot.Equals(PackageRoots[0].TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;
        packageDir = Path.Combine(appsRoot, fullName);
        return true;
    }

    /// <summary>The folders of the package's other installed versions beside this one, which itself may be gone.</summary>
    public static IEnumerable<string> OtherVersionDirs(string packageDir)
    {
        var fullName = Path.GetFileName(packageDir);
        if (Path.GetDirectoryName(packageDir) is not { } root || !FamilyFromFullName(fullName, out var family)) return [];
        return Directory.EnumerateDirectories(root, fullName[..fullName.IndexOf('_')] + "*")
            .Where(dir => !dir.Equals(packageDir, StringComparison.OrdinalIgnoreCase)
                && FamilyFromFullName(Path.GetFileName(dir), out var other) && other.Equals(family, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryGetPackageFullName(string? path, out string fullName)
        => TryGetWindowsAppsRootAndFullName(path, out _, out fullName);

    /// <summary>Admin-only roots: a "WindowsApps" folder elsewhere (e.g. %TEMP%) could borrow an allowed Store app's identity and rule.</summary>
    private static readonly string[] PackageRoots =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") + "\\",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps") + "\\",
    };

    private static bool TryGetWindowsAppsRootAndFullName(string? path, out string appsRoot, out string fullName)
    {
        appsRoot = "";
        fullName = "";
        if (string.IsNullOrWhiteSpace(path)) return false;

        string normalized;
        try { normalized = Path.GetFullPath(path.Replace('/', '\\')); }
        catch { return false; }

        var root = PackageRoots.FirstOrDefault(r => normalized.StartsWith(r, StringComparison.OrdinalIgnoreCase));
        if (root == null) return false;

        appsRoot = normalized[..(root.Length - 1)];
        var rest = normalized[root.Length..];
        var slash = rest.IndexOf('\\');
        fullName = slash < 0 ? rest : rest[..slash];
        if (string.IsNullOrEmpty(fullName) ||
            fullName.Equals("Deleted", StringComparison.OrdinalIgnoreCase) ||
            fullName.Equals("DeletedAllUserPackages", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
