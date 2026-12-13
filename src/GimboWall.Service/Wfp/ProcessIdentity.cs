using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using GimboWall.Common;
using Microsoft.Win32;

namespace GimboWall.Service.Wfp;

public static class ProcessIdentity
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const int AppmodelErrorNoPackage = 15700;
    private const int ErrorInsufficientBuffer = 122;
    private const uint TcpStateDeleteTcb = 12;
    private const uint TcpStateSynSent = 3;
    private const uint TcpStateEstablished = 5;

    public static string? GetImagePath(int pid)
    {
        if (pid <= 0) return null;
        var h = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (h == 0) return FallbackMainModule(pid);
        try
        {
            var size = 32768;
            var sb = new StringBuilder(size);
            if (QueryFullProcessImageName(h, 0, sb, ref size) && size > 0)
                return sb.ToString();
        }
        finally { CloseHandle(h); }

        return FallbackMainModule(pid);
    }

    public static bool TryGetPackageFamilyName(int pid, string? path, out string familyName)
    {
        familyName = "";
        if (pid > 0 && TryGetPackageFamilyNameFromPid(pid, out familyName))
            return true;
        return PackagePath.TryGetFamilyName(path, out familyName);
    }

    /// <summary>
    /// Store firewall rules key off the AppContainer SID (S-1-15-2-...), not the family name.
    /// </summary>
    public static bool TryGetPackageSid(string? packageFamilyName, out string sid)
        => TryGetPackageSid(packageFamilyName, out sid, out _);

    public static bool TryGetPackageSid(string? packageFamilyName, out string sid, out string userSid)
    {
        sid = "";
        userSid = "";
        if (string.IsNullOrWhiteSpace(packageFamilyName)) return false;
        if (packageFamilyName.StartsWith("S-1-15-2-", StringComparison.OrdinalIgnoreCase))
        {
            sid = packageFamilyName;
            return true;
        }

        // 1. Try HKCU AppContainer Mappings (fastest and exact for current user's installed store apps)
        try
        {
            const string mapPath = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppContainer\Mappings";
            using var hkcu = Registry.CurrentUser.OpenSubKey(mapPath);
            if (hkcu != null)
            {
                foreach (var sub in hkcu.GetSubKeyNames())
                {
                    using var sk = hkcu.OpenSubKey(sub);
                    var moniker = sk?.GetValue("Moniker") as string;
                    if (!string.IsNullOrEmpty(moniker) && moniker.Equals(packageFamilyName, StringComparison.OrdinalIgnoreCase))
                    {
                        sid = sub;
                        return true;
                    }
                }
            }
        }
        catch { }

        // 2. Try across all user profiles in Registry.Users (for elevated service running as SYSTEM)
        try
        {
            var uKey = Registry.Users;
            foreach (var uSub in uKey.GetSubKeyNames())
            {
                if (!uSub.StartsWith("S-1-5-21-", StringComparison.OrdinalIgnoreCase) || uSub.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase))
                    continue;
                var path = $@"{uSub}\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppContainer\Mappings";
                using var map = uKey.OpenSubKey(path);
                if (map == null) continue;
                foreach (var sub in map.GetSubKeyNames())
                {
                    using var sk = map.OpenSubKey(sub);
                    var moniker = sk?.GetValue("Moniker") as string;
                    if (!string.IsNullOrEmpty(moniker) && moniker.Equals(packageFamilyName, StringComparison.OrdinalIgnoreCase))
                    {
                        sid = sub;
                        userSid = uSub;
                        return true;
                    }
                }
            }
        }
        catch { }

        // 3. Fallback: derive AppContainer SID from package moniker
        var hr = DeriveAppContainerSidFromAppContainerName(packageFamilyName, out var psid);
        if (hr != 0 || psid == 0) return false;
        try
        {
            if (!ConvertSidToStringSid(psid, out var str) || str == 0) return false;
            try
            {
                sid = Marshal.PtrToStringUni(str) ?? "";
                return !string.IsNullOrEmpty(sid);
            }
            finally { LocalFree(str); }
        }
        finally { FreeSid(psid); }
    }

    public static void TerminateTcpConnections(int pid, string? appPath)
    {
        var pids = new HashSet<int>();
        if (pid > 0) pids.Add(pid);

        if (!string.IsNullOrEmpty(appPath))
        {
            try
            {
                TryGetPackageFamilyName(pid, appPath, out var pfn);
                var name = Path.GetFileNameWithoutExtension(appPath);
                if (!string.IsNullOrEmpty(name))
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            // Another program with the same file name keeps its connections.
                            TryGetPackageFamilyNameFromPid(p.Id, out var otherPfn);
                            if (IsSameApp(GetImagePath(p.Id), otherPfn, appPath, pfn)) pids.Add(p.Id);
                        }
                        finally { p.Dispose(); }
                    }
                }
            }
            catch { }
        }

        foreach (var id in pids)
        {
            DeleteTcpRowsForPid(id);
        }
    }

    /// <summary>Same package family for Store apps, otherwise the same image path.</summary>
    internal static bool IsSameApp(string? imagePath, string? imagePackageFamily, string appPath, string? packageFamily)
    {
        if (!string.IsNullOrEmpty(packageFamily) && packageFamily.Equals(imagePackageFamily, StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.IsNullOrEmpty(imagePath)) return false;
        try { return Path.GetFullPath(imagePath).Equals(Path.GetFullPath(appPath), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static void TerminateAllNonSelfConnections()
    {
        var ownPid = Process.GetCurrentProcess().Id;
        nint table = 0;
        try
        {
            int size = 0;
            GetExtendedTcpTable(nint.Zero, ref size, false, 2, 5, 0);
            if (size <= 0) return;
            table = Marshal.AllocHGlobal(size);
            if (GetExtendedTcpTable(table, ref size, false, 2, 5, 0) != 0) return;
            int count = Marshal.ReadInt32(table);
            nint row = table + 4;
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
            for (int i = 0; i < count; i++)
            {
                var r = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(row + i * rowSize);
                var pid = (int)r.owningPid;
                if (pid == ownPid || pid <= 4) continue;
                if (r.state != TcpStateSynSent && r.state != TcpStateEstablished) continue;
                var del = new MIB_TCPROW
                {
                    state = TcpStateDeleteTcb,
                    localAddr = r.localAddr,
                    localPort = r.localPort,
                    remoteAddr = r.remoteAddr,
                    remotePort = r.remotePort
                };
                SetTcpEntry(ref del);
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { if (table != 0) Marshal.FreeHGlobal(table); }
    }

    private static bool TryGetPackageFamilyNameFromPid(int pid, out string familyName)
    {
        familyName = "";
        var h = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (h == 0) return false;
        try
        {
            uint len = 0;
            var hr = GetPackageFamilyName(h, ref len, nint.Zero);
            if (hr == AppmodelErrorNoPackage) return false;
            if (hr != ErrorInsufficientBuffer && hr != 0) return false;
            if (len == 0) return false;
            var sb = new StringBuilder((int)len);
            hr = GetPackageFamilyName(h, ref len, sb);
            if (hr != 0) return false;
            familyName = sb.ToString();
            return !string.IsNullOrEmpty(familyName);
        }
        catch { return false; }
        finally { CloseHandle(h); }
    }

    /// <summary>mDNS, LLMNR, SSDP, WSD and NetBIOS: browsers and many apps bind them without being a server.</summary>
    private static readonly int[] DiscoveryPorts = [137, 138, 1900, 3702, 5353, 5355];

    /// <summary>
    /// Ports on which the process waits for connections from other computers: listening
    /// TCP and bound UDP, IPv4 and IPv6. Sorted, without duplicates.
    /// </summary>
    public static List<(string Protocol, int Port)> GetListeningPorts(int pid) =>
        ReadBoundEndpoints(pid)
            .Where(e => IsReachableFromOutside(e.Udp, e.Address, e.Port))
            .Select(e => (Protocol: e.Udp ? "UDP" : "TCP", e.Port))
            .Distinct()
            .OrderBy(e => e.Protocol, StringComparer.Ordinal).ThenBy(e => e.Port)
            .ToList();

    /// <summary>Loopback is always allowed, and high UDP ports are short-lived client sockets.</summary>
    internal static bool IsReachableFromOutside(bool udp, IPAddress address, int port) =>
        !IPAddress.IsLoopback(address)
        && !(udp && port >= 49152)
        && Array.IndexOf(DiscoveryPorts, port) < 0;

    internal static List<(bool Udp, IPAddress Address, int Port)> ReadBoundEndpoints(int pid)
    {
        var list = new List<(bool, IPAddress, int)>();
        if (pid <= 0) return list;
        foreach (var udp in new[] { false, true })
            foreach (var v6 in new[] { false, true })
                ReadBoundTable(udp, v6, pid, list);
        return list;
    }

    private static void ReadBoundTable(bool udp, bool v6, int pid, List<(bool, IPAddress, int)> list)
    {
        // Row size and byte offsets of address, port and owning PID in
        // MIB_TCPROW_OWNER_PID, MIB_TCP6ROW_OWNER_PID, MIB_UDPROW_OWNER_PID, MIB_UDP6ROW_OWNER_PID.
        var (rowSize, addrOff, portOff, pidOff) = (udp, v6) switch
        {
            (false, false) => (24, 4, 8, 20),
            (false, true) => (56, 0, 20, 52),
            (true, false) => (12, 0, 4, 8),
            _ => (28, 0, 20, 24),
        };
        var family = v6 ? 23 : 2;
        // TCP_TABLE_OWNER_PID_LISTENER = 3, UDP_TABLE_OWNER_PID = 1
        uint Query(nint t, ref int s) => udp
            ? GetExtendedUdpTable(t, ref s, false, family, 1, 0)
            : GetExtendedTcpTable(t, ref s, false, family, 3, 0);

        nint table = 0;
        try
        {
            int size = 0;
            var r = Query(0, ref size);
            // The table can grow between the size query and the read.
            for (var i = 0; i < 3 && r == ErrorInsufficientBuffer; i++)
            {
                if (table != 0) Marshal.FreeHGlobal(table);
                table = Marshal.AllocHGlobal(size);
                r = Query(table, ref size);
            }
            if (r != 0 || table == 0) return;

            int count = Marshal.ReadInt32(table);
            for (int i = 0; i < count; i++)
            {
                var row = table + 4 + i * rowSize;
                if (Marshal.ReadInt32(row + pidOff) != pid) continue;
                var raw = Marshal.ReadInt32(row + portOff);
                var port = ((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF);
                IPAddress address;
                if (v6)
                {
                    var bytes = new byte[16];
                    Marshal.Copy(row + addrOff, bytes, 0, 16);
                    address = new IPAddress(bytes);
                }
                else
                {
                    address = new IPAddress((uint)Marshal.ReadInt32(row + addrOff));
                }
                list.Add((udp, address, port));
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { if (table != 0) Marshal.FreeHGlobal(table); }
    }

    private static string? FallbackMainModule(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.MainModule?.FileName; }
        catch { return null; }
    }

    private static void DeleteTcpRowsForPid(int pid)
    {
        nint table = 0;
        try
        {
            int size = 0;
            GetExtendedTcpTable(nint.Zero, ref size, false, 2, 5, 0);
            if (size <= 0) return;
            table = Marshal.AllocHGlobal(size);
            if (GetExtendedTcpTable(table, ref size, false, 2, 5, 0) != 0) return;
            int count = Marshal.ReadInt32(table);
            nint row = table + 4;
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
            for (int i = 0; i < count; i++)
            {
                var r = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(row + i * rowSize);
                if ((int)r.owningPid != pid) continue;
                if (r.state != TcpStateSynSent && r.state != TcpStateEstablished) continue;
                var del = new MIB_TCPROW
                {
                    state = TcpStateDeleteTcb,
                    localAddr = r.localAddr,
                    localPort = r.localPort,
                    remoteAddr = r.remoteAddr,
                    remotePort = r.remotePort
                };
                SetTcpEntry(ref del);
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { if (table != 0) Marshal.FreeHGlobal(table); }
    }



    [DllImport("userenv.dll", CharSet = CharSet.Unicode)]
    private static extern int DeriveAppContainerSidFromAppContainerName(string pszAppContainerName, out nint ppsidAppContainerSid);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertSidToStringSid(nint sid, out nint stringSid);

    [DllImport("advapi32.dll")]
    private static extern nint FreeSid(nint pSid);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(nint hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPackageFamilyName")]
    private static extern int GetPackageFamilyName(nint hProcess, ref uint packageFamilyNameLength, nint packageFamilyName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPackageFamilyName")]
    private static extern int GetPackageFamilyName(nint hProcess, ref uint packageFamilyNameLength, StringBuilder packageFamilyName);

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable(nint pTable, ref int pdwSize, bool sort, int family, int tableClass, int reserved);

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedUdpTable(nint pTable, ref int pdwSize, bool sort, int family, int tableClass, int reserved);

    [DllImport("iphlpapi.dll")]
    private static extern uint SetTcpEntry(ref MIB_TCPROW pTcpRow);

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
        public uint owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW
    {
        public uint state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
    }
}
