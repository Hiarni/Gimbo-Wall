using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using GimboWall.Common;

namespace GimboWall.Service.Wfp;

public static class HostAppResolver
{
    private static readonly Regex WebViewExeName = new(
        // A name with a space comes in quotes, around the value or the whole switch.
        @"""--webview-exe-name=(?<n>[^""]+)""|--webview-exe-name=(?:""(?<n>[^""]+)""|(?<n>[^\s""]+))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex UserDataDir = new(
        @"--user-data-dir=(?:""([^""]+)""|([^\s]+))",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsSharedRuntime(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        // Only the WebView2 helper: the parent PID can be faked, so full Edge started "under" an allowed app could carry data out headless.
        if (!Path.GetFileName(path).Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase)) return false;

        // Any program can be named like the runtime: only Microsoft's folders under Program Files hold the real one.
        // shortcut: per-user, preview and fixed-version runtimes (%LocalAppData%\Microsoft\EdgeWebView, Edge SxS, app-bundled)
        // are user-writable and so are not resolved, they get a prompt of their own; upgrade with a signature check if that annoys.
        string full;
        try { full = Path.GetFullPath(path); }
        catch { return false; }
        return MicrosoftRoots.Any(root => full.StartsWith(root, StringComparison.OrdinalIgnoreCase));
    }

    // Read once: asked per log row (LogStats.ProgramKey), each folder lookup costs a shell call.
    private static readonly string[] MicrosoftRoots = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
        .Select(Environment.GetFolderPath)
        .Where(dir => dir.Length > 0)
        .Select(dir => Path.Combine(dir, "Microsoft") + "\\")
        .ToArray();

    /// <summary>Maps a WebView2/Edge helper PID back to the host app that launched it.</summary>
    public static bool TryResolveHost(int pid, string? path, out string hostPath, out int hostPid)
    {
        hostPath = path ?? "";
        hostPid = pid;
        if (!IsSharedRuntime(path)) return false;

        var cmd = GetCommandLine(pid);
        if (string.IsNullOrEmpty(cmd)) return false;

        // Anyone can put any host name on a command line: the host only counts if it started the helper.
        var ancestors = Ancestors(pid);

        var exeMatch = WebViewExeName.Match(cmd);
        if (exeMatch.Success)
        {
            var hostName = Path.GetFileNameWithoutExtension(exeMatch.Groups["n"].Value);
            foreach (var p in Process.GetProcessesByName(hostName))
            {
                try
                {
                    if (!ancestors.Contains(p.Id)) continue;
                    var img = ProcessIdentity.GetImagePath(p.Id);
                    if (!string.IsNullOrEmpty(img))
                    {
                        hostPath = img;
                        hostPid = p.Id;
                        return true;
                    }
                }
                finally { p.Dispose(); }
            }
        }

        var dirMatch = UserDataDir.Match(cmd);
        if (dirMatch.Success)
        {
            var dir = dirMatch.Groups[1].Success ? dirMatch.Groups[1].Value : dirMatch.Groups[2].Value;
            if (!PackagePath.TryGetFamilyName(dir, out var pfn))
            {
                var packages = dir.IndexOf(@"\Packages\", StringComparison.OrdinalIgnoreCase);
                if (packages >= 0) pfn = dir[(packages + @"\Packages\".Length)..].Split('\\')[0];
            }
            // Like the exe name, the folder only names a package: one of its processes must have started the helper.
            if (!string.IsNullOrEmpty(pfn))
            {
                foreach (var ancestor in ancestors)
                {
                    var img = ProcessIdentity.GetImagePath(ancestor);
                    if (img != null && PackagePath.TryGetFamilyName(img, out var fam) &&
                        fam.Equals(pfn, StringComparison.OrdinalIgnoreCase))
                    {
                        hostPath = img;
                        hostPid = ancestor;
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// A WebView2 network process runs under the runtime's browser process, which the host app started.
    /// shortcut: a parent that already exited may have its PID reused; compare start times if that is ever abused.
    /// </summary>
    internal static HashSet<int> Ancestors(int pid)
    {
        var result = new HashSet<int>();
        for (var i = 0; i < 4; i++)
        {
            pid = ParentPid(pid);
            if (pid <= 4 || !result.Add(pid)) break;
        }
        return result;
    }

    private static int ParentPid(int pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == 0) return 0;
        try
        {
            var info = new ProcessBasicInformation();
            // 0 = ProcessBasicInformation
            return NtQueryInformationProcess(h, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _) == 0
                ? (int)info.InheritedFromUniqueProcessId
                : 0;
        }
        catch { return 0; }
        finally { CloseHandle(h); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public nint ExitStatus;
        public nint PebBaseAddress;
        public nint AffinityMask;
        public nint BasePriority;
        public nint UniqueProcessId;
        public nint InheritedFromUniqueProcessId;
    }

    public static List<int> FindHelperPids(string hostAppPath)
    {
        var result = new List<int>();
        var hostName = Path.GetFileName(hostAppPath);
        PackagePath.TryGetFamilyName(hostAppPath, out var pfn);
        try
        {
            foreach (var p in Process.GetProcessesByName("msedgewebview2"))
            {
                try
                {
                    var cmd = GetCommandLine(p.Id);
                    if (string.IsNullOrEmpty(cmd)) continue;
                    var named = (!string.IsNullOrEmpty(hostName) && NamesHost(cmd, hostName))
                        || (!string.IsNullOrEmpty(pfn) && cmd.Contains(pfn, StringComparison.OrdinalIgnoreCase));
                    // Like TryResolveHost: any command line can name any host, so only helpers the host started are killed.
                    if (named && Ancestors(p.Id).Any(a => IsHostImage(ProcessIdentity.GetImagePath(a), hostAppPath, pfn)))
                        result.Add(p.Id);
                }
                finally { p.Dispose(); }
            }
        }
        catch { }

        return result;
    }

    /// <summary>The helper's --webview-exe-name is exactly this host: Teams.exe must not match ms-teams.exe.</summary>
    internal static bool NamesHost(string commandLine, string hostName)
        => WebViewExeName.Match(commandLine) is { Success: true } m
            && Path.GetFileNameWithoutExtension(m.Groups["n"].Value).Equals(Path.GetFileNameWithoutExtension(hostName), StringComparison.OrdinalIgnoreCase);

    private static bool IsHostImage(string? image, string hostAppPath, string? pfn)
        => image != null && (image.Equals(hostAppPath, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(pfn) && PackagePath.TryGetFamilyName(image, out var fam) && fam.Equals(pfn, StringComparison.OrdinalIgnoreCase)));

    public static void TerminateHelpers(string hostAppPath)
    {
        foreach (var pid in FindHelperPids(hostAppPath))
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                p.Kill(entireProcessTree: true);
            }
            catch { }
        }
    }

    public static string? GetCommandLine(int pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == 0) return null;
        try
        {
            NtQueryInformationProcess(h, 60, nint.Zero, 0, out int len);
            if (len <= 0) return null;
            var buf = Marshal.AllocHGlobal(len);
            try
            {
                var st = NtQueryInformationProcess(h, 60, buf, len, out _);
                if (st != 0) return null;
                var us = Marshal.PtrToStructure<UnicodeString>(buf);
                if (us.Buffer == 0 || us.Length == 0) return null;
                return Marshal.PtrToStringUni(us.Buffer, us.Length / 2);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return null; }
        finally { CloseHandle(h); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public nint Buffer;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint processHandle, int processInformationClass, nint processInformation, int processInformationLength, out int returnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint processHandle, int processInformationClass, ref ProcessBasicInformation processInformation, int processInformationLength, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);
}
