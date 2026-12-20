using System.IO;

namespace GimboWall.Common;

/// <summary>Full paths of tools started elevated: a bare name resolves via the current directory and PATH, where a program could plant its own netsh.exe.</summary>
public static class SystemTools
{
    public static readonly string Netsh = Path.Combine(Environment.SystemDirectory, "netsh.exe");
    public static readonly string Auditpol = Path.Combine(Environment.SystemDirectory, "auditpol.exe");
    public static readonly string Schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
    public static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
}
