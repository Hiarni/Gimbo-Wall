using System.Xml.Linq;
using GimboWall.Service.Wfp;
using GimboWall.Common;

namespace GimboWall.Tests;

/// <summary>
/// The recovery watchdog restores the firewall policy when GimboWall dies; a broken task definition or script
/// would silently leave the machine in default-deny without any way to recover.
/// </summary>
public class PolicyRecoveryTests
{
    [Fact]
    public void TheTaskDefinitionIsValidXml()
    {
        var xml = PolicyRecovery.BuildTaskXml();
        var document = XDocument.Parse(xml);

        Assert.Equal("Task", document.Root!.Name.LocalName);
        Assert.Equal("http://schemas.microsoft.com/windows/2004/02/mit/task", document.Root.Name.NamespaceName);
    }

    [Fact]
    public void TheTaskRunsAsSystemWithTheHighestPrivileges()
    {
        var document = XDocument.Parse(PolicyRecovery.BuildTaskXml());
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        var principal = document.Descendants(ns + "UserId").Single().Value;
        Assert.Equal("S-1-5-18", principal);

        var runLevel = document.Descendants(ns + "RunLevel").Single().Value;
        Assert.Equal("HighestAvailable", runLevel);
    }

    [Fact]
    public void TheTaskRepeatsEveryTwoMinutes()
    {
        var document = XDocument.Parse(PolicyRecovery.BuildTaskXml());
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        var interval = document.Descendants(ns + "Interval").Single().Value;
        Assert.Equal("PT2M", interval);
    }

    [Fact]
    public void TheTaskPointsToTheRecoveryScript()
    {
        var document = XDocument.Parse(PolicyRecovery.BuildTaskXml());
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        var command = document.Descendants(ns + "Command").Single().Value;
        // The full path, so a powershell.exe placed on the PATH is never run as SYSTEM.
        Assert.Equal(GimboWall.Common.SystemTools.PowerShell, command);
        Assert.True(Path.IsPathFullyQualified(command));

        var arguments = document.Descendants(ns + "Arguments").Single().Value;
        Assert.Contains("recovery.ps1", arguments);
        Assert.Contains("-NonInteractive", arguments);
    }

    [Fact]
    public void TheRecoveryScriptRestoresTheFirewallPolicy()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound", script);
    }

    [Fact]
    public void TheRecoveryScriptRemovesTheRulesLeftBehind()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("Get-NetFirewallRule -DisplayName 'GimboWall-Block-*' | Remove-NetFirewallRule", script);
        Assert.Contains("Get-NetFirewallRule -DisplayName 'GimboWall-Killswitch-*' | Remove-NetFirewallRule", script);
    }

    [Fact]
    public void TheRecoveryScriptDoesNothingWhileTheEngineIsAlive()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("if (Test-Path $heartbeat) {", script);
        Assert.Contains("exit 0", script);
    }

    [Fact]
    public void TheHeartbeatAgeIgnoresTheEndOfSummerTime()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("[DateTime]::UtcNow - (Get-Item $heartbeat).LastWriteTimeUtc", script);
        Assert.Contains("$age.TotalMinutes -ge 0 -and", script);
    }

    [Fact]
    public void TheRecoveryScriptDoesNothingWhileAnEngineOwnsTheFirewall()
    {
        // After a sleep the heartbeat is stale although the engine is alive: the ownership decides.
        var script = PolicyRecovery.BuildRecoveryScript();
        var check = script.IndexOf(@"TryOpenExisting('Global\GimboWall_Engine_Ownership'", StringComparison.Ordinal);
        Assert.True(check >= 0);
        Assert.True(check < script.IndexOf("netsh.exe\" advfirewall", StringComparison.Ordinal));
        Assert.True(check < script.IndexOf("Remove-NetFirewallRule", StringComparison.Ordinal));
    }

    [Fact]
    public void TheRecoveryScriptDoesNothingWhileTheServiceOrTheInstalledAppRuns()
    {
        // After a sleep with a squatted semaphore the heartbeat is stale although an engine is alive.
        var script = PolicyRecovery.BuildRecoveryScript();
        var restore = script.IndexOf("netsh.exe\" advfirewall", StringComparison.Ordinal);
        var service = script.IndexOf("if ((Get-Service -Name 'GimboWall').Status -eq 'Running') { exit 0 }", StringComparison.Ordinal);
        var app = script.IndexOf("Get-Process -Name 'GimboWall' | Where-Object { $_.Path -and $_.Path.StartsWith($programDir", StringComparison.Ordinal);
        Assert.InRange(service, 0, restore);
        Assert.InRange(app, 0, restore);
        Assert.Contains("$programDir = (Join-Path $env:ProgramFiles 'Gimbo Wall') + '\\'", script);
    }

    [Fact]
    public void AFailedRestoreIsRetriedAlthoughTheServiceRuns()
    {
        // The owner clears the heartbeat when its restore fails: only a present heartbeat lets a running service or app wait.
        var script = PolicyRecovery.BuildRecoveryScript();
        var service = script.IndexOf("if ((Get-Service -Name 'GimboWall').Status -eq 'Running') { exit 0 }", StringComparison.Ordinal);
        var guard = script.LastIndexOf("if (Test-Path $heartbeat) {", service, StringComparison.Ordinal);
        Assert.True(guard > script.IndexOf("$owner = $null", StringComparison.Ordinal));
        var app = script.IndexOf("Get-Process -Name 'GimboWall'", StringComparison.Ordinal);
        Assert.True(script.IndexOf("\n}", app, StringComparison.Ordinal) < script.IndexOf("netsh.exe\" advfirewall", StringComparison.Ordinal));
    }

    [Fact]
    public void ANewOwnerWaitsForARecoveryRunButNotForever()
    {
        var calls = 0;
        PolicyRecovery.WaitWhile(() => ++calls < 3, TimeSpan.FromSeconds(10));
        Assert.Equal(3, calls);

        var started = Environment.TickCount64;
        PolicyRecovery.WaitWhile(() => true, TimeSpan.FromMilliseconds(300));
        Assert.InRange(Environment.TickCount64 - started, 250, 2000);
        Assert.False(ScheduledTask.IsRunning("GimboWall Test Task That Does Not Exist"));
    }

    [Fact]
    public void TheRecoveryTaskRemovesItselfOnceOutboundIsOpen()
    {
        // Left armed, it would set inbound to block and turn the notice back on every 2 minutes while protection stays off.
        var script = PolicyRecovery.BuildRecoveryScript();
        var delete = script.IndexOf("schtasks.exe\" /Delete /TN 'GimboWall Recovery' /F", StringComparison.Ordinal);
        Assert.True(delete > script.IndexOf("Remove-Item $profiles -Force", StringComparison.Ordinal));
        Assert.True(delete > script.IndexOf("DefaultOutboundAction -eq 'Block'", StringComparison.Ordinal));
        // A failed read (errors are silenced) or an owner that just started must not remove it.
        Assert.Contains("$read.Count -ge 3", script);
        Assert.Contains("-and -not $fresh) {", script);
        // A heartbeat from the future (clock set back) is no live owner: the task would run every 2 minutes on.
        Assert.Contains("$fresh = (Test-Path $heartbeat) -and $age.TotalMinutes -ge 0 -and", script);
    }

    [Fact]
    public void TheRecoveryScriptGivesBackTheUsersProfilesAndWindowsNotice()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("original-profiles.json'", script);
        Assert.Contains("-NotifyOnListen (Flag (-not $v.Item3))", script);
        Assert.Contains("-DefaultInboundAction $(if ($v.Item1 -eq 1) { 'Allow' } else { 'Block' })", script);
        Assert.Contains("if (-not $v.Item2 -and -not $gpOverride)", script);
        Assert.Contains("Remove-Item $profiles -Force", script); // else the next enable keeps the stale file
        Assert.True(script.IndexOf("Set-NetFirewallProfile", StringComparison.Ordinal) > script.IndexOf("netsh.exe\" advfirewall", StringComparison.Ordinal));
    }

    [Fact]
    public void TheRecoveryScriptRestoresTheAuditPolicyOnlyWhenGimboWallChangedIt()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("if (Test-Path $auditMarker) {", script);
        Assert.Contains("auditpol.exe\" /set", script);
        Assert.Contains("if ($LASTEXITCODE -eq 0) { Remove-Item $auditMarker -Force }", script);
    }

    /// <summary>A crash between the default-deny and saving "on" left a heartbeat: the recovery task waited for the running
    /// service or app for ever, while neither enabled. Both clear it while protection is off.</summary>
    [Fact]
    public void ServiceAndAppClearAStaleHeartbeatWhileProtectionIsOff()
    {
        var root = StringsTests.RepositoryRoot();
        Assert.Contains("if (_fw.IsEnabled) _fw.Disable();\r\n            // A crash",
            File.ReadAllText(Path.Combine(root, "src", "GimboWall.Service", "Worker.cs")).Replace("\r\n", "\n").Replace("\n", "\r\n"));
        Assert.Contains("else GimboWall.Service.Wfp.PolicyRecovery.ClearHeartbeat();",
            File.ReadAllText(Path.Combine(root, "src", "GimboWall.Service", "Worker.cs")));
        Assert.Contains("else GimboWall.Service.Wfp.PolicyRecovery.ClearHeartbeat();",
            File.ReadAllText(Path.Combine(root, "src", "GimboWall.UI", "MainWindow.xaml.cs")));
    }

    /// <summary>With hundreds of rules the service's stop outlasted both the setup's 15 seconds and the host's 30: the update
    /// gave up and left the service stopped, or replaced files still in use. Both wait the same 3 minutes now.</summary>
    [Fact]
    public void SetupAndServiceWaitTheSameForALongStop()
    {
        var root = StringsTests.RepositoryRoot();
        var setup = File.ReadAllText(Path.Combine(root, "GimboWall.iss"));
        // In PowerShell, so the setup window stays responsive, and until the process is gone.
        Assert.Contains("if Result = SERVICE_STOP_PENDING then", setup);
        Assert.Contains("WaitForStatus(''Stopped'', ''00:03:30'')", setup);
        // Past both waits a still running process stops the setup before any file is replaced; only the service's own, by the id
        // the service manager gave, as any user can start a program of that name.
        // From sc.exe, not WMI; checked by name, so an id reused meanwhile does not count.
        Assert.Contains("sc.exe queryex GimboWall", setup);
        Assert.Contains("Wait-Process -Id $id -Timeout 60", setup);
        Assert.Contains("Where-Object ProcessName -eq ''GimboWall.Service'') { exit 1 }", setup);
        // Without the closing exit 0 PowerShell reports the last failed command (no such service): every update would abort.
        Assert.Contains("{ exit 1 } }; exit 0\"", setup);
        // Files the stopping process still holds go at the next restart instead of staying for good.
        Assert.Contains("recursesubdirs createallsubdirs uninsrestartdelete", setup);
        // Uninstall goes on once the service manager says stopped: the Services app could not help the user anyway.
        Assert.Contains("if (ServiceState = SERVICE_STOPPED) or (GimboWallServiceState = SERVICE_STOPPED) then", setup);
        Assert.Contains("if ResultCode <> 0 then\n      Result := SERVICE_STOP_PENDING", setup.Replace("\r\n", "\n"));
        Assert.Contains("o.ShutdownTimeout = TimeSpan.FromMinutes(3)",
            File.ReadAllText(Path.Combine(root, "src", "GimboWall.Service", "Program.cs")));
    }

    /// <summary>A crashed service left the PC unprotected until the next boot once the recovery task opened the network.</summary>
    [Fact]
    public void SetupAndInstallScriptRestartTheServiceAfterACrash()
    {
        var root = StringsTests.RepositoryRoot();
        const string failure = "failure GimboWall reset= 86400 actions= restart/10000/restart/60000";
        Assert.Contains(failure, File.ReadAllText(Path.Combine(root, "GimboWall.iss")));
        Assert.Contains(failure.Replace("GimboWall", "$svcName"), File.ReadAllText(Path.Combine(root, "installer", "install.ps1")));
    }

    /// <summary>Uninstall set every profile to block inbound, over a user's "allow inbound" (home network services stopped).</summary>
    [Fact]
    public void UninstallOpensOutboundOnlyAndLeavesTheInboundSetting()
    {
        var iss = File.ReadAllText(Path.Combine(StringsTests.RepositoryRoot(), "GimboWall.iss"));
        var uninstall = iss[iss.IndexOf("[UninstallRun]", StringComparison.Ordinal)..];
        uninstall = uninstall[..uninstall.IndexOf("\n[", 1, StringComparison.Ordinal)];

        Assert.Contains("Set-NetFirewallProfile -All -DefaultOutboundAction Allow", uninstall);
        Assert.DoesNotContain("blockinbound", uninstall, StringComparison.OrdinalIgnoreCase);
    }
}
