using System.Diagnostics;
using System.Security.Principal;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>A program without admin rights must not borrow the app's elevation or redirect its data. Nothing here touches the firewall.</summary>
public sealed class StartupSecurity203Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public StartupSecurity203Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void AnUnelevatedProcessDoesNotCountAsTheApp()
    {
        // The tests normally run unelevated, like a copy started with RunAsInvoker.
        Assert.Equal(Environment.IsPrivilegedProcess, ProcessElevation.IsElevated(Environment.ProcessId));
        Assert.False(ProcessElevation.IsElevated(-1));
    }

    [Fact]
    public void VariablesThatLoadForeignCodeAreRecognised()
    {
        static Func<string, string?> Env(params (string Name, string Value)[] vars) =>
            name => vars.FirstOrDefault(v => v.Name == name).Value;

        Assert.False(StartupHelper.HasCodeInjectionVariable(Env()));
        Assert.False(StartupHelper.HasCodeInjectionVariable(Env(("CORECLR_ENABLE_PROFILING", "0"), ("COR_ENABLE_PROFILING", "0"), ("DOTNET_STARTUP_HOOKS", ""))));
        Assert.True(StartupHelper.HasCodeInjectionVariable(Env(("DOTNET_STARTUP_HOOKS", @"C:\Users\x\hook.dll"))));
        Assert.True(StartupHelper.HasCodeInjectionVariable(Env(("DOTNET_ADDITIONAL_DEPS", @"C:\Users\x\deps.json"))));
        Assert.True(StartupHelper.HasCodeInjectionVariable(Env(("CORECLR_ENABLE_PROFILING", "1"))));
        Assert.True(StartupHelper.HasCodeInjectionVariable(Env(("COR_ENABLE_PROFILING", "1"))));
    }

    [Fact]
    public void HardenRefusesADataFolderThatStaysALink()
    {
        var target = Path.Combine(_dir, "target");
        Directory.CreateDirectory(target);
        var link = Path.Combine(_dir, "GimboWall");
        // Junctions need no administrator rights, unlike symbolic links.
        using (var mklink = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!)
        {
            mklink.StandardOutput.ReadToEnd();
            mklink.WaitForExit();
            Assert.Equal(0, mklink.ExitCode);
        }

        // Elevated, Harden replaces the link with a real folder; without admin rights it stays and must be refused.
        using var identity = WindowsIdentity.GetCurrent();
        var admin = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        Assert.Equal(admin, DataFolderSecurity.Harden(link));
        Assert.True(DataFolderSecurity.Harden(target));
    }

    [Fact]
    public void OnlyAnUnelevatedTestRunTrustsItsOwnUserAsEngineOwner()
    {
        Assert.Equal(!Environment.IsPrivilegedProcess, EngineOwnership.IsTrustedOwner(WindowsIdentity.GetCurrent().User));
    }
}
