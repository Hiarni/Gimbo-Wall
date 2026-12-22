using System.Diagnostics;
using System.IO;
using System.Text;
using GimboWall.Common.IO;

namespace GimboWall.Common;

/// <summary>Root-folder tasks via the COM API, schtasks.exe as fallback. Never throws.</summary>
public static class ScheduledTask
{
    private const int SchtasksTimeoutMs = 8000;

    /// <summary>Creates or replaces the task; a SYSTEM task runs with the highest rights, any other as the logged-on user.</summary>
    public static bool Register(string name, string xml, bool asSystem)
    {
        try
        {
            var rootFolder = GetRootFolder();
            if (rootFolder != null)
            {
                // 6 = TASK_CREATE_OR_UPDATE, 5 = TASK_LOGON_SERVICE_ACCOUNT, 3 = TASK_LOGON_INTERACTIVE_TOKEN
                rootFolder.RegisterTask(name, xml, 6, null, null, asSystem ? 5 : 3, null);
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ScheduledTask: COM registration of '{name}' failed: {ex.Message}");
        }

        string? xmlFile = null;
        try
        {
            xmlFile = NewXmlFile();
            Directory.CreateDirectory(DataFolderSecurity.DataDirectory);
            File.WriteAllText(xmlFile, xml, Encoding.Unicode);
            return RunSchtasks(CreateArguments(name, xmlFile, asSystem));
        }
        catch { return false; }
        finally
        {
            if (xmlFile != null)
            {
                try { File.Delete(xmlFile); } catch { }
            }
        }
    }

    public static void Delete(string name)
    {
        try
        {
            var rootFolder = GetRootFolder();
            if (rootFolder != null)
            {
                rootFolder.DeleteTask(name, 0);
                return;
            }
        }
        catch (Exception ex) when (IsMissing(ex)) { return; }
        catch { }

        RunSchtasks(["/Delete", "/TN", name, "/F"]);
    }

    /// <summary>True while an instance of the task runs (state 4); false when it cannot be read.</summary>
    public static bool IsRunning(string name)
    {
        try
        {
            if (GetRootFolder() is not { } root) return false;
            object? task = root.GetTask(name);
            return task is not null && (int)((dynamic)task).State == 4;
        }
        catch { return false; }
    }

    /// <param name="enabled">Counts a task that is switched off as missing.</param>
    public static bool Exists(string name, bool enabled = false)
    {
        try
        {
            object? task = GetRootFolder()?.GetTask(name);
            if (task != null) return !enabled || (bool)((dynamic)task).Enabled;
        }
        catch (Exception ex) when (IsMissing(ex)) { return false; }
        catch { }

        return RunSchtasks(["/Query", "/TN", name]);
    }

    /// <summary>The scheduler answered "no such task": schtasks.exe is only the fallback when it cannot be asked, starting it
    /// on every app start (autostart off) looks suspicious to heuristic scanners.</summary>
    internal static bool IsMissing(Exception ex) =>
        ex.HResult is unchecked((int)0x80070002) or unchecked((int)0x80070003);

    /// <summary>Admin-only data folder, not %TEMP%: a user could swap the definition of a task that runs elevated.</summary>
    internal static string NewXmlFile() =>
        Path.Combine(DataFolderSecurity.DataDirectory, $"task-{Guid.NewGuid():N}.xml");

    internal static List<string> CreateArguments(string name, string xmlFile, bool asSystem)
    {
        var args = new List<string> { "/Create", "/TN", name, "/XML", xmlFile, "/F" };
        if (asSystem) args.AddRange(["/RU", "SYSTEM", "/RL", "HIGHEST"]);
        return args;
    }

    private static dynamic? GetRootFolder()
    {
        var serviceType = Type.GetTypeFromProgID("Schedule.Service");
        if (serviceType == null) return null;
        dynamic service = Activator.CreateInstance(serviceType)!;
        service.Connect();
        return service.GetFolder(@"\");
    }

    /// <summary>True only when schtasks finished in time with exit code 0.</summary>
    private static bool RunSchtasks(IEnumerable<string> arguments)
    {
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
            foreach (var argument in arguments) psi.ArgumentList.Add(argument);

            using var p = Process.Start(psi);
            if (p == null) return false;
            if (!p.WaitForExit(SchtasksTimeoutMs)) { try { p.Kill(); } catch { } return false; }
            return p.ExitCode == 0;
        }
        catch { return false; }
    }
}
