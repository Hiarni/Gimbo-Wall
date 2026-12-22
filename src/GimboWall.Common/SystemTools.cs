using System.Diagnostics;
using System.IO;

namespace GimboWall.Common;

/// <summary>Full paths of tools started elevated: a bare name resolves via the current directory and PATH, where a program could plant its own netsh.exe.</summary>
public static class SystemTools
{
    public static readonly string Netsh = Path.Combine(Environment.SystemDirectory, "netsh.exe");
    public static readonly string Auditpol = Path.Combine(Environment.SystemDirectory, "auditpol.exe");
    public static readonly string Schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
    public static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

    /// <summary>Standard output of <paramref name="psi"/> (both outputs redirected), or null when it fails or outlasts
    /// <paramref name="timeoutMs"/>. Read while waiting: a synchronous read before the wait never times out on a hung tool.</summary>
    public static string? RunCapture(ProcessStartInfo psi, int timeoutMs)
    {
        try
        {
            using var p = Process.Start(psi);
            if (p == null) return null;
            var output = p.StandardOutput.ReadToEndAsync();
            // Drained too: a full error pipe would stall the tool until the timeout.
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(entireProcessTree: true); } catch { } return null; }
            return output.Wait(2000) ? output.Result : null;
        }
        catch { return null; }
    }
}
