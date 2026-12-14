using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using GimboWall.Common;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace GimboWall.UI.Services;

public static class StartupHelper
{
    private const string TaskName = "GimboWall";
    private const string AppName = "Gimbo Wall";

    public static bool IsStartupEnabled() => ScheduledTask.Exists(TaskName);

    /// <summary>
    /// A running copy of this same executable counts as the first instance. Any program may create the
    /// global single-instance mutex first, and quitting on its word would leave the network unguarded,
    /// so a held mutex only counts together with another Gimbo Wall process (installed plus portable copy).
    /// </summary>
    public static bool IsAnotherInstanceRunning(bool mutexHeldByOther)
    {
        var running = new List<(int, string?)>();
        try
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath)))
            {
                using (p)
                {
                    // Gimbo Wall always runs elevated: a look-alike started without admin rights must not stop us.
                    if (p.Id != Environment.ProcessId && !IsElevated(p.Id)) continue;
                    string? path = null;
                    try { path = p.MainModule?.FileName; } catch { }
                    running.Add((p.Id, path));
                }
            }
        }
        catch { }
        return IsAnotherInstance(Environment.ProcessPath, Environment.ProcessId, mutexHeldByOther, running);
    }

    private static bool IsElevated(int pid)
    {
        using var process = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (process.IsInvalid || !OpenProcessToken(process, 0x0008 /* TOKEN_QUERY */, out var token)) return false;
        using (token) return GetTokenInformation(token, 20 /* TokenElevation */, out var elevated, sizeof(int), out _) && elevated != 0;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, int access, out SafeAccessTokenHandle token);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int infoClass, out int info, int length, out int returned);

    internal static bool IsAnotherInstance(string? ownPath, int ownPid, IEnumerable<(int Pid, string? Path)> processes) =>
        ownPath != null && processes.Any(p => p.Pid != ownPid && string.Equals(p.Path, ownPath, StringComparison.OrdinalIgnoreCase));

    /// <param name="processes">The running processes with this executable's name.</param>
    internal static bool IsAnotherInstance(string? ownPath, int ownPid, bool mutexHeldByOther, IReadOnlyCollection<(int Pid, string? Path)> processes) =>
        IsAnotherInstance(ownPath, ownPid, processes) || (mutexHeldByOther && processes.Any(p => p.Pid != ownPid));

    /// <summary>
    /// Returns false when no task was created because the app lies in a folder that
    /// programs without administrator rights may write to.
    /// </summary>
    public static bool SetStartupEnabled(bool enable, bool startMinimized = true)
    {
        try
        {
            if (enable)
            {
                var exePath = ResolveStartupExecutable();
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    // Elevated apps require a Scheduled Task with HIGHEST runlevel to start at logon without UAC prompts
                    return CreateScheduledTask(exePath, startMinimized);
                }
            }
            else
            {
                ScheduledTask.Delete(TaskName);
            }
        }
        catch { }
        return true;
    }

    /// <summary>
    /// Removes a logon task that starts the app from an unsafe folder, as 1.0.0 created
    /// them without checking. Returns true when it removed one.
    /// </summary>
    public static bool RemoveTaskAtUnsafeLocation()
    {
        var command = GetScheduledTaskCommand();
        if (command == null || IsSecureLocation(command)) return false;
        ScheduledTask.Delete(TaskName);
        return true;
    }

    private static readonly SecurityIdentifier[] TrustedWriters =
    [
        new(WellKnownSidType.BuiltinAdministratorsSid, null),
        new(WellKnownSidType.LocalSystemSid, null),
        new(WellKnownSidType.CreatorOwnerSid, null),
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"), // TrustedInstaller
    ];

    // Write, append, delete, change permissions, take ownership, plus GENERIC_WRITE and GENERIC_ALL.
    private const int ReplaceRights = 0x2 | 0x4 | 0x40 | 0x10000 | 0x40000 | 0x80000 | 0x40000000 | 0x10000000;

    // On a parent folder: delete child, delete (rename), change permissions, take ownership, GENERIC_ALL.
    // Creating entries there is harmless, as long as nobody can move the existing folder away.
    private const int MoveAwayRights = 0x40 | 0x10000 | 0x40000 | 0x80000 | 0x10000000;

    /// <summary>
    /// A task with highest rights runs whatever file sits at its path. The file and its folder
    /// (which covers the DLLs next to it) must only be changeable by administrators, and no
    /// parent folder up to the drive may let anyone else rename or delete the way to it.
    /// </summary>
    internal static bool IsSecureLocation(string exePath)
    {
        try
        {
            var dir = new DirectoryInfo(Path.GetDirectoryName(exePath)!);
            if (!IsProtectedFromNonAdmins(new FileInfo(exePath).GetAccessControl()) ||
                !IsProtectedFromNonAdmins(dir.GetAccessControl()))
                return false;
            for (var parent = dir.Parent; parent != null; parent = parent.Parent)
                if (!IsSafeParent(parent.GetAccessControl())) return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// False when the owner is not a trusted writer (an owner may always rewrite the
    /// permissions) or an allow entry lets anyone but administrators, SYSTEM, TrustedInstaller or
    /// CREATOR OWNER change, replace or re-permission the entry. Inherit-only entries count
    /// too: on a folder they reach the files inside it.
    /// </summary>
    internal static bool IsProtectedFromNonAdmins(FileSystemSecurity security) =>
        IsProtected(security, ReplaceRights, includeInheritOnly: true);

    /// <summary>
    /// A parent folder only has to keep others from moving its child away. Its inherit-only
    /// entries are left out: they reach the folders below, whose own entries are checked.
    /// </summary>
    internal static bool IsSafeParent(FileSystemSecurity security) =>
        IsProtected(security, MoveAwayRights, includeInheritOnly: false);

    private static bool IsProtected(FileSystemSecurity security, int rights, bool includeInheritOnly)
    {
        if (security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !TrustedWriters.Contains(owner))
            return false;
        foreach (FileSystemAccessRule rule in security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow) continue;
            if (!includeInheritOnly && rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)) continue;
            if (((int)rule.FileSystemRights & rights) == 0) continue;
            if (!TrustedWriters.Contains(rule.IdentityReference)) return false;
        }
        return true;
    }

    /// <summary>
    /// Self-healing synchronization: if startup is enabled, ensures the scheduled task is configured
    /// with the correct XML settings (Normal priority, no battery/timeout restrictions, and correct arguments).
    /// </summary>
    public static void EnsureTaskConfigured(bool startMinimized)
    {
        try
        {
            if (!IsStartupEnabled()) return;

            var exePath = ResolveStartupExecutable();
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return;

            CreateScheduledTask(exePath, startMinimized);
        }
        catch { }
    }

    /// <summary>
    /// Executable the logon task must launch. A development build (bin\Debug or bin\Release)
    /// never claims the task: it is left pointing at the installed app, so starting the app from
    /// the IDE does not make Windows launch the build output at every logon.
    /// </summary>
    internal static string? ResolveStartupExecutable()
    {
        var current = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrEmpty(current))
            return FindInstalledExecutable();

        if (!IsDevelopmentBuild(current))
            return current;

        return FindInstalledExecutable();
    }

    internal static bool IsDevelopmentBuild(string exePath) =>
        exePath.Contains(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) ||
        exePath.Contains(@"\bin\Release\", StringComparison.OrdinalIgnoreCase);

    private static string? FindInstalledExecutable()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(programFiles))
        {
            var defaultPath = Path.Combine(programFiles, AppName, "GimboWall.exe");
            if (File.Exists(defaultPath))
                return defaultPath;
        }

        // Custom install folders are resolved through the registered uninstall entry.
        var installLocation = FindRegisteredInstallLocation();
        if (!string.IsNullOrEmpty(installLocation))
        {
            var registeredPath = Path.Combine(installLocation, "GimboWall.exe");
            if (File.Exists(registeredPath))
                return registeredPath;
        }

        return null;
    }

    private static string? FindRegisteredInstallLocation()
    {
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (uninstall == null) continue;

                    foreach (var name in uninstall.GetSubKeyNames())
                    {
                        using var entry = uninstall.OpenSubKey(name);
                        if (entry == null) continue;

                        var displayName = entry.GetValue("DisplayName") as string;
                        if (string.IsNullOrEmpty(displayName) ||
                            !displayName.Contains(AppName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        var location = entry.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(location))
                            return location.Trim().Trim('"');
                    }
                }
                catch { }
            }
        }

        return null;
    }

    /// <summary>Returns false when the location of <paramref name="exePath"/> is not safe.</summary>
    private static bool CreateScheduledTask(string exePath, bool startMinimized = true)
    {
        if (!IsSecureLocation(exePath)) return false;
        ScheduledTask.Register(TaskName, BuildTaskXml(exePath, startMinimized), asSystem: false);
        return true;
    }

    /// <summary>Program the existing logon task starts, or null when there is none or it cannot be read.</summary>
    private static string? GetScheduledTaskCommand()
    {
        try
        {
            var serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType == null) return null;
            dynamic service = Activator.CreateInstance(serviceType)!;
            service.Connect();
            dynamic task = service.GetFolder(@"\").GetTask(TaskName);
            string path = task.Definition.Actions.Item(1).Path;
            return Environment.ExpandEnvironmentVariables(path).Trim().Trim('"');
        }
        catch
        {
            return null;
        }
    }

    private static string BuildTaskXml(string exePath, bool startMinimized)
    {
        var escapedPath = SecurityElement.Escape(exePath);
        var argsXml = startMinimized ? "<Arguments>--minimized</Arguments>" : string.Empty;

        return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>Gimbo Wall</Author>
    <Description>Gimbo Wall Application Firewall Startup</Description>
    <URI>\{TaskName}</URI>
  </RegistrationInfo>
  <Principals>
    <Principal id=""Author"">
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>4</Priority>
  </Settings>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
    </LogonTrigger>
  </Triggers>
  <Actions Context=""Author"">
    <Exec>
      <Command>{escapedPath}</Command>
      {argsXml}
    </Exec>
  </Actions>
</Task>";
    }
}