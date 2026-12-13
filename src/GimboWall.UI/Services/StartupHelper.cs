using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using GimboWall.Common;
using Microsoft.Win32;

namespace GimboWall.UI.Services;

public static class StartupHelper
{
    private const string TaskName = "GimboWall";
    private const string LegacyRunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "Gimbo Wall";

    public static bool IsStartupEnabled()
    {
        try
        {
            // 1. Primary check: Task Scheduler task exists
            if (IsScheduledTaskPresent())
                return true;

            // 2. Fallback check: Legacy Registry Run key
            using var key = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, writable: false);
            if (key != null)
            {
                var val = key.GetValue(AppName) as string;
                if (!string.IsNullOrWhiteSpace(val))
                    return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Returns false when no task was created because the app lies in a folder that
    /// programs without administrator rights may write to.
    /// </summary>
    public static bool SetStartupEnabled(bool enable, bool startMinimized = true)
    {
        try
        {
            // Clean up any legacy registry Run entries to avoid duplicate/conflicting startup attempts
            CleanupLegacyRunKeys();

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
                DeleteScheduledTask();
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
        DeleteScheduledTask();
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
            CleanupLegacyRunKeys();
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

    private static bool IsScheduledTaskPresent()
    {
        try
        {
            var serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType != null)
            {
                dynamic service = Activator.CreateInstance(serviceType)!;
                service.Connect();
                dynamic rootFolder = service.GetFolder(@"\");
                try
                {
                    dynamic task = rootFolder.GetTask(TaskName);
                    if (task != null) return true;
                }
                catch { }
            }
        }
        catch { }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SystemTools.Schtasks,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("/Query");
            psi.ArgumentList.Add("/TN");
            psi.ArgumentList.Add(TaskName);

            using var p = Process.Start(psi);
            if (p == null) return false;
            p.WaitForExit(3000);
            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Returns false when the location of <paramref name="exePath"/> is not safe.</summary>
    private static bool CreateScheduledTask(string exePath, bool startMinimized = true)
    {
        if (!IsSecureLocation(exePath)) return false;
        try
        {
            var xml = BuildTaskXml(exePath, startMinimized);

            // 1. Try Windows Task Scheduler COM API (fastest, in-process, zero CLI parsing glitches)
            if (TryRegisterViaCom(xml))
                return true;

            // 2. Fallback to schtasks.exe using native /XML parameter
            TryRegisterViaSchtasks(xml);
        }
        catch { }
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

    private static bool TryRegisterViaCom(string xml)
    {
        try
        {
            var serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType == null) return false;
            dynamic service = Activator.CreateInstance(serviceType)!;
            service.Connect();
            dynamic rootFolder = service.GetFolder(@"\");
            // 6 = TASK_CREATE_OR_UPDATE, 3 = TASK_LOGON_INTERACTIVE_TOKEN
            rootFolder.RegisterTask(TaskName, xml, 6, null, null, 3, null);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryRegisterViaSchtasks(string xml)
    {
        string? tempFile = null;
        try
        {
            tempFile = Path.Combine(Path.GetTempPath(), $"GimboWall_Task_{Guid.NewGuid():N}.xml");
            File.WriteAllText(tempFile, xml, System.Text.Encoding.Unicode);

            var psi = new ProcessStartInfo
            {
                FileName = SystemTools.Schtasks,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("/Create");
            psi.ArgumentList.Add("/TN");
            psi.ArgumentList.Add(TaskName);
            psi.ArgumentList.Add("/XML");
            psi.ArgumentList.Add(tempFile);
            psi.ArgumentList.Add("/F");

            using var p = Process.Start(psi);
            if (p == null) return false;
            p.WaitForExit(5000);
            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (tempFile != null && File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch { }
            }
        }
    }

    private static void DeleteScheduledTask()
    {
        try
        {
            // 1. Try COM deletion
            var serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType != null)
            {
                dynamic service = Activator.CreateInstance(serviceType)!;
                service.Connect();
                dynamic rootFolder = service.GetFolder(@"\");
                try
                {
                    rootFolder.DeleteTask(TaskName, 0);
                    return;
                }
                catch { }
            }
        }
        catch { }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SystemTools.Schtasks,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("/Delete");
            psi.ArgumentList.Add("/TN");
            psi.ArgumentList.Add(TaskName);
            psi.ArgumentList.Add("/F");

            using var p = Process.Start(psi);
            p?.WaitForExit(5000);
        }
        catch { }
    }

    private static void CleanupLegacyRunKeys()
    {
        try
        {
            using var hkcu = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, writable: true);
            hkcu?.DeleteValue(AppName, throwOnMissingValue: false);
        }
        catch { }

        try
        {
            using var hklm = Registry.LocalMachine.OpenSubKey(LegacyRunKeyPath, writable: true);
            hklm?.DeleteValue(AppName, throwOnMissingValue: false);
        }
        catch { }

        try
        {
            var startupLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GimboWall.lnk");
            if (File.Exists(startupLnk))
            {
                File.Delete(startupLnk);
            }
        }
        catch { }
    }
}