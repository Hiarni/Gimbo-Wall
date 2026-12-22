using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using GimboWall.Common;
using GimboWall.Common.IO;

namespace GimboWall.Service.Wfp;

/// <summary>
/// If Gimbo Wall dies (crash, kill, power loss) its default-deny policy stays and the PC is offline for no visible reason:
/// a scheduled task restores the policy once no engine is alive (stale heartbeat file).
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

    /// <summary>A system-wide change the recovery script undoes if the process dies.</summary>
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

    /// <summary>Stays armed while protection is on; removed once it is cleanly turned off.</summary>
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

    /// <summary>Arms the task again when it is gone or switched off (by a tuning tool or the user, or its first arm failed).</summary>
    public static void EnsureArmed()
    {
        if (!ScheduledTask.Exists(TaskName, enabled: true)) Arm();
    }

    /// <summary>A run that passed its checks before this owner took over restores for seconds more (outbound open, profiles
    /// back, their file deleted): a capture meanwhile would save its half-reset policy as the user's. At most its time limit.</summary>
    public static void WaitWhileRecovering() => WaitWhile(() => ScheduledTask.IsRunning(TaskName), TimeSpan.FromMinutes(2));

    internal static void WaitWhile(Func<bool> running, TimeSpan max)
    {
        var until = Environment.TickCount64 + (long)max.TotalMilliseconds;
        while (running() && Environment.TickCount64 < until) Thread.Sleep(250);
    }

    internal static string BuildRecoveryScript()
    {
        return string.Join(Environment.NewLine, new[]
        {
            "$ErrorActionPreference = 'SilentlyContinue'",
            $"$heartbeat = '{HeartbeatPath}'",
            "if (Test-Path $heartbeat) {",
            // UTC: local times jump back an hour when summer time ends. A heartbeat from the future (clock set back) proves nothing.
            "    $age = [DateTime]::UtcNow - (Get-Item $heartbeat).LastWriteTimeUtc",
            $"    if ($age.TotalMinutes -ge 0 -and $age.TotalMinutes -lt {HeartbeatMaxAge.TotalMinutes:0.##}) {{ exit 0 }}",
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
            // Without a heartbeat the owner gave up (its restore failed): then a running service or app is no reason to wait.
            "if (Test-Path $heartbeat) {",
            "    if ((Get-Service -Name 'GimboWall').Status -eq 'Running') { exit 0 }",
            "    $programDir = (Join-Path $env:ProgramFiles 'Gimbo Wall') + '\\'",
            "    if (Get-Process -Name 'GimboWall' | Where-Object { $_.Path -and $_.Path.StartsWith($programDir, [System.StringComparison]::OrdinalIgnoreCase) }) { exit 0 }",
            "}",
            "& \"$env:SystemRoot\\System32\\netsh.exe\" advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound | Out-Null",
            "Get-NetFirewallRule -DisplayName 'GimboWall-Block-*' | Remove-NetFirewallRule",
            "Get-NetFirewallRule -DisplayName 'GimboWall-Killswitch-*' | Remove-NetFirewallRule",
            $"$auditMarker = '{AuditMarkerPath}'",
            "if (Test-Path $auditMarker) {",
            "    & \"$env:SystemRoot\\System32\\auditpol.exe\" /set /subcategory:\"{0CCE9226-69AE-11D9-BED3-505054503030}\" /failure:disable | Out-Null",
            // Kept after a failure: the next enable then knows the auditing is ours and turns it off with the protection.
            "    if ($LASTEXITCODE -eq 0) { Remove-Item $auditMarker -Force }",
            "}",
            // Bring back the user's profile state and Windows' "blocked some features" notice, or the next enable captures ours as the user's.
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
            // Done once outbound is open: a task left armed would block inbound and reset the notice every 2 minutes. The next enable arms it again.
            // Only on proof: errors are silenced, so a failed read must not count as open, and an owner starting meanwhile
            // has armed the task again and writes a fresh heartbeat.
            "$read = @(Get-NetFirewallProfile)",
            "$age = [DateTime]::UtcNow - (Get-Item $heartbeat).LastWriteTimeUtc",
            $"$fresh = (Test-Path $heartbeat) -and $age.TotalMinutes -ge 0 -and $age.TotalMinutes -lt {HeartbeatMaxAge.TotalMinutes:0.##}",
            "if ($read.Count -ge 3 -and -not ($read | Where-Object { $_.DefaultOutboundAction -eq 'Block' }) -and -not $fresh) {",
            $"    & \"$env:SystemRoot\\System32\\schtasks.exe\" /Delete /TN '{TaskName}' /F | Out-Null",
            "}",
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
