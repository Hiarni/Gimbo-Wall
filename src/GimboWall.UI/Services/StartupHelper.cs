using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Settings;
using Microsoft.Win32;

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
                    if (p.Id != Environment.ProcessId && !ProcessElevation.IsElevated(p.Id)) continue;
                    string? path = null;
                    try { path = p.MainModule?.FileName; } catch { }
                    running.Add((p.Id, path));
                }
            }
        }
        catch { }
        return IsAnotherInstance(Environment.ProcessPath, Environment.ProcessId, mutexHeldByOther, running);
    }

    internal static bool IsAnotherInstance(string? ownPath, int ownPid, IEnumerable<(int Pid, string? Path)> processes) =>
        ownPath != null && processes.Any(p => p.Pid != ownPid && string.Equals(p.Path, ownPath, StringComparison.OrdinalIgnoreCase));

    /// <param name="processes">The running processes with this executable's name.</param>
    internal static bool IsAnotherInstance(string? ownPath, int ownPid, bool mutexHeldByOther, IReadOnlyCollection<(int Pid, string? Path)> processes) =>
        IsAnotherInstance(ownPath, ownPid, processes) || (mutexHeldByOther && processes.Any(p => p.Pid != ownPid));

    private static readonly SemaphoreSlim TaskWrites = new(1, 1);

    /// <summary>Off the UI thread (schtasks.exe can take seconds while a scanner looks at it), one write at a time: the
    /// switch, a restore and a reset must not write the logon task over each other.</summary>
    public static async Task<string?> SetStartupEnabledAsync(bool enable, bool startMinimized)
    {
        await TaskWrites.WaitAsync();
        try { return await Task.Run(() => SetStartupEnabled(enable, startMinimized)); }
        finally { TaskWrites.Release(); }
    }

    /// <summary>Read in turn with the writes: read while the switch writes, the task is not there yet and the switch shows "off".</summary>
    public static async Task<bool> IsStartupEnabledAsync()
    {
        await TaskWrites.WaitAsync();
        try { return await Task.Run(IsStartupEnabled); }
        finally { TaskWrites.Release(); }
    }

    /// <summary>The start's self-healing, in turn with the switch: decided inside, a switch turned off meanwhile is not undone.</summary>
    public static void EnsureTaskWhileOn(AppSettings settings)
    {
        TaskWrites.Wait();
        try
        {
            if (settings.RunAtStartup || IsStartupEnabled()) EnsureTaskConfigured(settings.StartMinimized);
        }
        finally { TaskWrites.Release(); }
    }

    /// <summary>
    /// Null when it worked, else the text key of the problem: "UnsafeStartupLocation" when the app lies in a folder
    /// programs without administrator rights may write to, "StartupOtherAccount" when the task would belong to another account
    /// than the one that logs on, "StartupTaskFailed" when Windows refused the task.
    /// </summary>
    public static string? SetStartupEnabled(bool enable, bool startMinimized = true)
    {
        try
        {
            if (enable)
            {
                var exePath = ResolveStartupExecutable();
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    if (!SecureLocation.IsSecure(exePath)) return "UnsafeStartupLocation";
                    if (RunsAsOtherAccount()) return "StartupOtherAccount";
                    // Elevated apps require a Scheduled Task with HIGHEST runlevel to start at logon without UAC prompts
                    return CreateScheduledTask(exePath, startMinimized) ? null : "StartupTaskFailed";
                }
            }
            else
            {
                ScheduledTask.Delete(TaskName);
            }
            return null;
        }
        catch { return enable ? "StartupTaskFailed" : null; }
    }

    private static bool RunsAsOtherAccount()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return IsOtherAccount(identity.User, Common.SessionUser.Sid);
    }

    /// <summary>The task runs as the account that made it, and only while that one is logged on. In doubt it is tried.</summary>
    internal static bool IsOtherAccount(System.Security.Principal.SecurityIdentifier? process, System.Security.Principal.SecurityIdentifier? desktop) =>
        process != null && desktop != null && process != desktop;

    /// <summary>Removes a logon task that starts the app from an unsafe folder, as 1.0.0 created them without checking. True when it
    /// removed one that worked; one of a deleted copy goes too (anyone could put a program there), but autostart moves on to this copy.</summary>
    public static bool RemoveTaskAtUnsafeLocation()
    {
        var command = GetScheduledTaskCommand();
        if (command == null || SecureLocation.IsSecure(command)) return false;
        var worked = File.Exists(command);
        ScheduledTask.Delete(TaskName);
        return worked;
    }

    /// <summary>Self-heal: with startup enabled, makes sure the task has the right settings (Normal priority, no battery/timeout limits, correct arguments).</summary>
    public static void EnsureTaskConfigured(bool startMinimized)
    {
        try
        {
            // The caller checks the setting too: a task that is missing although autostart is on is created again.
            var exePath = ResolveStartupExecutable();
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return;
            // Starting a portable copy once must not take the logon start from the installed one; the settings switch still moves it.
            if (KeepsOtherCopy(GetScheduledTaskCommand(), exePath, File.Exists, FileVersionOf)) return;
            // Nor a start with another administrator's account the working task of the one who logs on.
            if (RunsAsOtherAccount()) return;

            CreateScheduledTask(exePath, startMinimized);
        }
        catch { }
    }

    /// <summary>An installed copy (its uninstaller beside it) keeps the task from a portable one and takes it from one.
    /// Between two of the same kind the newer keeps it, or logon would start an outdated version after a look at an old one.</summary>
    internal static bool KeepsOtherCopy(string? taskCommand, string exePath, Func<string, bool> fileExists, Func<string, Version?> versionOf)
    {
        if (string.IsNullOrEmpty(taskCommand) || string.Equals(taskCommand, exePath, StringComparison.OrdinalIgnoreCase) || !fileExists(taskCommand))
            return false;
        static string Uninstaller(string exe) => Path.Combine(Path.GetDirectoryName(exe) ?? "", "unins000.exe");
        bool otherInstalled = fileExists(Uninstaller(taskCommand)), selfInstalled = fileExists(Uninstaller(exePath));
        if (otherInstalled != selfInstalled) return otherInstalled;
        return versionOf(taskCommand) is { } other && versionOf(exePath) is { } own && other > own;
    }

    private static Version? FileVersionOf(string exe)
    {
        try { return Version.TryParse(FileVersionInfo.GetVersionInfo(exe).FileVersion, out var v) ? v : null; }
        catch { return null; }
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

    /// <summary>False when the location of <paramref name="exePath"/> is not safe or Windows refused the task.</summary>
    private static bool CreateScheduledTask(string exePath, bool startMinimized = true)
    {
        if (!SecureLocation.IsSecure(exePath)) return false;
        return ScheduledTask.Register(TaskName, BuildTaskXml(exePath, startMinimized), asSystem: false);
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