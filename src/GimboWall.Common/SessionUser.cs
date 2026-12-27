using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace GimboWall.Common;

/// <summary>The account logged on to this desktop. Another one than the process runs as when UAC was answered with a separate administrator account.</summary>
public static class SessionUser
{
    /// <summary>Null when Windows does not tell.</summary>
    public static SecurityIdentifier? Sid
    {
        get
        {
            try
            {
                return Query(WTSUserName) is { Length: > 0 } user
                    ? (SecurityIdentifier)new NTAccount(Query(WTSDomainName) ?? "", user).Translate(typeof(SecurityIdentifier))
                    : null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"SessionUser: unknown: {ex.Message}");
                return null;
            }
        }
    }

    private static string? Query(int what)
    {
        if (!WTSQuerySessionInformationW(IntPtr.Zero, WTS_CURRENT_SESSION, what, out var buffer, out _)) return null;
        try { return Marshal.PtrToStringUni(buffer); }
        finally { WTSFreeMemory(buffer); }
    }

    private const int WTS_CURRENT_SESSION = -1;
    private const int WTSUserName = 5;
    private const int WTSDomainName = 7;

    [DllImport("wtsapi32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool WTSQuerySessionInformationW(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    private static extern void WTSFreeMemory(IntPtr memory);
}
