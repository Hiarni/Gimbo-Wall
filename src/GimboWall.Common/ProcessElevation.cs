using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GimboWall.Common;

/// <summary>
/// Gimbo Wall always runs elevated. A copy started without admin rights (RunAsInvoker, for instance)
/// is not the app and must not count as one.
/// </summary>
public static class ProcessElevation
{
    /// <summary>False when the process is gone or its token cannot be read.</summary>
    public static bool IsElevated(int pid)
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
}
