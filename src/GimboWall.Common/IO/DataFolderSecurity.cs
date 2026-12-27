using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace GimboWall.Common.IO;

/// <summary>
/// SYSTEM and administrators only: in ProgramData any user may create the folder first and own it, and it holds the SYSTEM
/// recovery script. Even read access would let a program open a file exclusively and lock Gimbo Wall out of its rules.
/// </summary>
public static class DataFolderSecurity
{
    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall");

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    /// <summary>Never throws, changes nothing without admin rights. False for a link (the SYSTEM recovery script would land in its target) or a folder another account created and still holds open.</summary>
    public static bool Harden() => Harden(DataDirectory);

    /// <summary>True once this process has fully locked the folder down; only then may SYSTEM run scripts from it.</summary>
    public static bool IsHardened { get; private set; }

    /// <summary>Admin-written folder, readable by the account at this desktop only (the log names what it connected to), for copies opened with user rights (editor, Explorer), or null: in a user folder a link could bend the name onto any file this elevated app then overwrites.</summary>
    public static string? CopiesDirectory()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall-Copies");
        return Harden(root, SessionUser.Sid ?? new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null)) ? root : null;
    }

    internal static bool Harden(string root, SecurityIdentifier? reader = null, Action? beforeCreate = null)
    {
        var usersMayRead = reader != null;
        try
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                // The copies folder is only of use once secured: a folder users can write is just what it replaces.
                if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) return !usersMayRead && !File.Exists(root) && !IsReparsePoint(new DirectoryInfo(root));
            }

            // A planted folder may deny administrators every right but take-ownership, which needs this privilege.
            EnablePrivilege("SeTakeOwnershipPrivilege");

            var dacl = new DirectorySecurity();
            dacl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            dacl.SetOwner(Administrators);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            dacl.AddAccessRule(new FileSystemAccessRule(LocalSystem, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            dacl.AddAccessRule(new FileSystemAccessRule(Administrators, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            if (reader != null)
                dacl.AddAccessRule(new FileSystemAccessRule(reader, FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));

            var info = new DirectoryInfo(root);
            string? movedTo = null;
            // A planted junction would redirect the changes below to its target.
            if (IsReparsePoint(info)) info.Delete();
            // Another account's folder may hold write handles that survive any ACL change: move it aside (never delete) and start fresh.
            if (info.Exists && !HasTrustedOwner(info))
            {
                // Held open, it is not used at all: reset in place it would look trusted to the next start while the planter's handle can still write.
                if (!TryMoveAside(root, out movedTo)) return false;
                info = new DirectoryInfo(root);
            }
            // A plain file under the folder's name (any user may create one in ProgramData) would make every save fail.
            if (File.Exists(root))
            {
                if (!TryMoveAside(root, out movedTo)) return false;
                info = new DirectoryInfo(root);
            }
            // Created with its final permissions, so no other account can open it in between.
            beforeCreate?.Invoke();
            if (!info.Exists) info.Create(dacl);
            // Another account may plant the junction again between Delete and Create; once the real folder exists only administrators can remove it.
            if (IsReparsePoint(info))
            {
                Debug.WriteLine($"DataFolderSecurity: '{root}' is a link again, its target is left untouched.");
                return false;
            }
            // Create leaves an existing folder as it is: one planted since the check above may be held open.
            if (!HasTrustedOwner(info)) return false;

            // Owner first: only the owner is sure to be allowed to rewrite the DACL.
            var owner = new DirectorySecurity();
            owner.SetOwner(Administrators);
            info.SetAccessControl(owner);

            // Setting the DACL also pushes it down; a planted entry denying administrators makes that fail until reset too.
            bool daclSet;
            try
            {
                info.SetAccessControl(dacl);
                daclSet = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"DataFolderSecurity: first DACL write failed, retrying after the reset: {ex.Message}");
                daclSet = false;
            }

            ResetChildren(info);
            if (!daclSet) info.SetAccessControl(dacl);
            if (!usersMayRead) IsHardened = true;
            // Rules and settings seem gone otherwise (e.g. a folder copied back from a backup without admin rights): say where they are.
            if (movedTo != null && !usersMayRead)
                NoteMovedAside(root, movedTo);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"DataFolderSecurity: could not secure '{root}': {ex.Message}");
            // A real folder whose permissions could not be fixed is still used; a link or the copies folder is not.
            try { return !usersMayRead && Directory.Exists(root) && !IsReparsePoint(new DirectoryInfo(root)); } catch { return false; }
        }
    }

    internal static void NoteMovedAside(string root, string movedTo)
    {
        try
        {
            File.AppendAllText(Path.Combine(root, "error.log"),
                $"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)} [DataFolderSecurity] The data folder belonged to another account and was moved to {movedTo}; Gimbo Wall started with a fresh one.{Environment.NewLine}",
                Encoding.UTF8);
        }
        catch (Exception ex) { Debug.WriteLine($"DataFolderSecurity: could not note the moved folder: {ex.Message}"); }
    }

    internal static bool TryMoveAside(string root) => TryMoveAside(root, out _);

    /// <summary>Moves a planted folder aside; false when another program holds it (or an entry in it) open.</summary>
    internal static bool TryMoveAside(string root, out string? aside)
    {
        aside = $"{root}.untrusted-{Guid.NewGuid():N}";
        try
        {
            Directory.Move(root, aside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"DataFolderSecurity: '{root}' belongs to another account and is held open, it is not used: {ex.Message}");
            return false;
        }
        Debug.WriteLine($"DataFolderSecurity: '{root}' belonged to another account and was moved to '{aside}'.");
        return true;
    }

    private static bool HasTrustedOwner(DirectoryInfo info)
    {
        try
        {
            var owner = info.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
            return owner == Administrators || owner == LocalSystem;
        }
        catch
        {
            return false; // A folder that hides its owner from administrators is not ours.
        }
    }

    /// <summary>Reads the attributes fresh from disk; a junction or symbolic link counts, even when its target is gone.</summary>
    public static bool IsReparsePoint(DirectoryInfo info)
    {
        info.Refresh();
        return info.Exists && info.Attributes.HasFlag(FileAttributes.ReparsePoint);
    }

    /// <summary>Gives every entry to the administrators and drops explicit entries, so only inherited permissions apply.</summary>
    private static void ResetChildren(DirectoryInfo dir)
    {
        foreach (var entry in dir.EnumerateFileSystemInfos())
        {
            try
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    // Removes the link itself, never its target.
                    entry.Delete();
                    continue;
                }

                if (entry is DirectoryInfo sub)
                {
                    var owner = new DirectorySecurity();
                    owner.SetOwner(Administrators);
                    sub.SetAccessControl(owner);
                    var sec = sub.GetAccessControl();
                    ClearExplicitRules(sec);
                    sub.SetAccessControl(sec);
                    ResetChildren(sub);
                }
                else if (entry is FileInfo file)
                {
                    var owner = new FileSecurity();
                    owner.SetOwner(Administrators);
                    file.SetAccessControl(owner);
                    var sec = file.GetAccessControl();
                    ClearExplicitRules(sec);
                    file.SetAccessControl(sec);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"DataFolderSecurity: could not secure '{entry.FullName}': {ex.Message}");
            }
        }
    }

    private static void ClearExplicitRules(FileSystemSecurity sec)
    {
        sec.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
        foreach (FileSystemAccessRule rule in sec.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier)))
            sec.RemoveAccessRuleSpecific(rule);
    }

    /// <summary>Turns on a privilege the process token holds but has disabled (e.g. "SeSecurityPrivilege"). Silent when it is missing.</summary>
    public static void EnablePrivilege(string name)
    {
        if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var token)) return;
        try
        {
            if (!LookupPrivilegeValue(null, name, out var luid)) return;
            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = SE_PRIVILEGE_ENABLED };
            AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(token);
        }
    }

    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint SE_PRIVILEGE_ENABLED = 0x0002;

    // Pack = 4 matches the native layout, where the 64-bit LUID follows the count directly.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public long Luid;
        public uint Attributes;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string? systemName, string name, out long luid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges, ref TOKEN_PRIVILEGES newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);
}
