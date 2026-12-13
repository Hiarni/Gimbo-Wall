using System.IO;

namespace GimboWall.Common;

/// <summary>
/// Full paths of the Windows tools started with administrator rights. A bare name is
/// resolved through the current directory and PATH, where another program could
/// place its own netsh.exe or powershell.exe.
/// </summary>
public static class SystemTools
{
    public static readonly string Netsh = Path.Combine(Environment.SystemDirectory, "netsh.exe");
    public static readonly string Auditpol = Path.Combine(Environment.SystemDirectory, "auditpol.exe");
    public static readonly string Schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
    public static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
}
