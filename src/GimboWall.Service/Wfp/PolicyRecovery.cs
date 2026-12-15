using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using GimboWall.Common;
using GimboWall.Common.IO;

namespace GimboWall.Service.Wfp;

/// <summary>
/// Crash recovery for the default-deny firewall policy.
///
/// GimboWall switches the machine-wide profile policy to "block inbound, block outbound".
/// If the process dies (crash, forced kill, power loss) the policy stays applied and the
/// host loses outbound connectivity with no visible cause. To avoid that, a scheduled task
/// runs periodically and restores the policy, but only when no engine is alive.
///
/// Liveness is detected with a heartbeat file written by the running engine. A stale
/// heartbeat means the owner is gone, so the recovery script restores the policy.
/// </summary>
public static class PolicyRecovery
{
    private const string TaskName = "GimboWall Recovery";
    private const string HeartbeatFileName = "engine-heartbeat.txt";
    private const string ScriptFileName = "recovery.ps1";
    private const string AuditMarkerFileName = "restore-audit.txt";

    /// <summary>How long a heartbeat stays valid. The recovery task runs every 2 minutes.</summary>
    private static readonly TimeSpan HeartbeatMaxAge = TimeSpan.FromMinutes(3);

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall");

    public static string HeartbeatPath => Path.Combine(DataDirectory, HeartbeatFileName);
    public static string ScriptPath => Path.Combine(DataDirectory, ScriptFileName);

    /// <summary>Marker written when GimboWall enables a system audit subcategory on its own.</summary>
    public static string AuditMarkerPath => Path.Combine(DataDirectory, AuditMarkerFileName);

    /// <summary>
    /// Records that a system-wide setting was changed by GimboWall and must be put back
    /// if the process dies. The recovery script uses it to undo the change.
    /// </summary>
    public static void MarkSystemChange(string marker)
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.WriteAllText(Path.Combine(DataDirectory, marker + ".txt"), DateTime.UtcNow.ToString("O"), Encoding.UTF8);
        }
        catch { }
    }

    public static void ClearSystemChange(string marker)
    {
        try
        {
            var path = Path.Combine(DataDirectory, marker + ".txt");
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }

    /// <summary>Writes the heartbeat that proves an engine is alive and owns the policy.</summary>
    public static void WriteHeartbeat()
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.WriteAllText(HeartbeatPath, DateTime.UtcNow.ToString("O"), Encoding.UTF8);
        }
        catch { }
    }

    public static void ClearHeartbeat()
    {
        try
        {
            if (File.Exists(HeartbeatPath)) File.Delete(HeartbeatPath);
        }
        catch { }
    }

    /// <summary>
    /// Arms the recovery task. It is intentionally left armed while protection is on and
    /// removed once protection is cleanly turned off.
    /// </summary>
    public static bool Arm()
    {
        try
        {
            // Through a junction the script would land in a folder the user can write, and the task runs it as SYSTEM.
            if (DataFolderSecurity.IsReparsePoint(new DirectoryInfo(DataDirectory))) return false;
            // In a folder that could not be locked down another account may rewrite the script before SYSTEM runs it.
            if (!DataFolderSecurity.IsHardened) return false;
            WriteRecoveryScript();
            return ScheduledTask.Register(TaskName, BuildTaskXml(), asSystem: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"PolicyRecovery: could not arm the recovery task: {ex.Message}");
            return false;
        }
    }

    public static void Disarm() => ScheduledTask.Delete(TaskName);

    internal static string BuildRecoveryScript()
    {
        return string.Join(Environment.NewLine, new[]
        {
            "$ErrorActionPreference = 'SilentlyContinue'",
            $"$heartbeat = '{HeartbeatPath}'",
            "if (Test-Path $heartbeat) {",
            "    $age = (Get-Date) - (Get-Item $heartbeat).LastWriteTime",
            $"    if ($age.TotalMinutes -lt {HeartbeatMaxAge.TotalMinutes:0.##}) {{ exit 0 }}",
            "}",
            // A stale heartbeat alone is no proof (sleep, clock jump): the owner holds this semaphore until it lets go or dies.
            // Any user can create the name: it only counts when owned by Administrators or SYSTEM (a real one never shuts SYSTEM out).
            "$owner = $null",
            $"try {{ if ([System.Threading.Semaphore]::TryOpenExisting('{Engine.EngineOwnership.DefaultName}', [System.Security.AccessControl.SemaphoreRights]::ReadPermissions, [ref]$owner)) {{",
            "    $sid = $owner.GetAccessControl().GetOwner([System.Security.Principal.SecurityIdentifier]).Value; $owner.Dispose()",
            "    if ($sid -eq 'S-1-5-32-544' -or $sid -eq 'S-1-5-18') { exit 0 }",
            "} } catch [System.UnauthorizedAccessException] { } catch { exit 0 }",
            // A squatted semaphore hides a live engine after a sleep: the running service or installed app is in charge then.
            // Only admins can register the service or write that folder; a copy a user starts there can only keep the machine closed, never open it.
            "if ((Get-Service -Name 'GimboWall').Status -eq 'Running') { exit 0 }",
            "$programDir = (Join-Path $env:ProgramFiles 'Gimbo Wall') + '\\'",
            "if (Get-Process -Name 'GimboWall' | Where-Object { $_.Path -and $_.Path.StartsWith($programDir, [System.StringComparison]::OrdinalIgnoreCase) }) { exit 0 }",
            "& \"$env:SystemRoot\\System32\\netsh.exe\" advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound | Out-Null",
            "Get-NetFirewallRule -DisplayName 'GimboWall-Block-*' | Remove-NetFirewallRule",
            "Get-NetFirewallRule -DisplayName 'GimboWall-Killswitch-*' | Remove-NetFirewallRule",
            $"$auditMarker = '{AuditMarkerPath}'",
            "if (Test-Path $auditMarker) {",
            "    & \"$env:SystemRoot\\System32\\auditpol.exe\" /set /subcategory:\"{0CCE9226-69AE-11D9-BED3-505054503030}\" /failure:disable | Out-Null",
            "    Remove-Item $auditMarker -Force",
            "}",
            // Gimbo Wall switched the profiles on and Windows' own "blocked some features" notice off: the user's state comes back.
            // Without that, the next enable would capture Gimbo Wall's own settings as the user's.
            $"$profiles = '{RealFirewall.OriginalProfilesPath}'",
            "function Flag($on) { if ($on) { 'True' } else { 'False' } }",
            "if (Test-Path $profiles) {",
            "    $saved = Get-Content $profiles -Raw | ConvertFrom-Json",
            // Like RestoreProfiles: under a Group Policy override the captured on/off state is the policy's, not the user's.
            "    $gpOverride = (New-Object -ComObject HNetCfg.FwPolicy2).LocalPolicyModifyState -eq 1",
            "    foreach ($p in @(@('1', 'Domain'), @('2', 'Private'), @('4', 'Public'))) {",
            "        $v = $saved.($p[0]); if (-not $v) { continue }",
            "        Set-NetFirewallProfile -Name $p[1] -DefaultInboundAction $(if ($v.Item1 -eq 1) { 'Allow' } else { 'Block' }) -NotifyOnListen (Flag (-not $v.Item3))",
            "        if (-not $v.Item2 -and -not $gpOverride) { Set-NetFirewallProfile -Name $p[1] -Enabled False }",
            "    }",
            "    Remove-Item $profiles -Force",
            "} else { Set-NetFirewallProfile -All -NotifyOnListen True }",
            "exit 0",
        });
    }

    private static void WriteRecoveryScript()
    {
        Directory.CreateDirectory(DataDirectory);
        // A new file object: a handle another account kept open on the old file cannot reach it.
        AtomicFile.WriteAllText(ScriptPath, BuildRecoveryScript(), Encoding.UTF8);
    }

    internal static string BuildTaskXml()
    {
        var escapedScript = SecurityElement.Escape(ScriptPath);
        return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>Gimbo Wall</Author>
    <Description>Restores the Windows Firewall policy if Gimbo Wall stops unexpectedly</Description>
    <URI>\{TaskName}</URI>
  </RegistrationInfo>
  <Principals>
    <Principal id=""Author"">
      <UserId>S-1-5-18</UserId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <ExecutionTimeLimit>PT2M</ExecutionTimeLimit>
    <StartWhenAvailable>false</StartWhenAvailable>
    <Enabled>true</Enabled>
  </Settings>
  <Triggers>
    <TimeTrigger>
      <Repetition>
        <Interval>PT2M</Interval>
        <StopAtDurationEnd>false</StopAtDurationEnd>
      </Repetition>
      <StartBoundary>2020-01-01T00:00:00</StartBoundary>
      <Enabled>true</Enabled>
    </TimeTrigger>
  </Triggers>
  <Actions Context=""Author"">
    <Exec>
      <Command>{SecurityElement.Escape(SystemTools.PowerShell)}</Command>
      <Arguments>-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{escapedScript}""</Arguments>
    </Exec>
  </Actions>
</Task>";
    }
}
