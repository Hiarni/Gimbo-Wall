using System.Security.Principal;
using GimboWall.Service.Engine;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>A program without admin rights must not borrow trust or switch the engine off. Nothing here touches the firewall.</summary>
public sealed class ServiceSecurity202Tests : IDisposable
{
    private static readonly string ProgramFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    private static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    public void Dispose()
    {
        EngineOwnership.Release();
        EngineOwnership.Name = EngineOwnership.DefaultName;
    }

    [Fact]
    public void OnlyTheRuntimeInMicrosoftsProgramFilesFolderIsShared()
    {
        Assert.True(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFilesX86, @"Microsoft\EdgeWebView\Application\131.0.0.0\msedgewebview2.exe")));
        Assert.True(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFilesX86, @"Microsoft\EdgeWebView\Application\131.0.0.0\MSEDGEWEBVIEW2.EXE")));
        // The full browser is no helper (2.0.3): a faked parent would get it a permanent allow.
        Assert.False(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFiles, @"Microsoft\Edge\Application\msedge.exe")));

        Assert.False(HostAppResolver.IsSharedRuntime(Path.Combine(Path.GetTempPath(), @"x\msedgewebview2.exe")));
        Assert.False(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFilesX86, @"Microsoft\..\..\Users\Public\msedgewebview2.exe")));
        Assert.False(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFiles, @"Other\msedge.exe")));
        Assert.False(HostAppResolver.IsSharedRuntime(Path.Combine(ProgramFiles, @"Microsoft\Edge\Application\evil.exe")));
        Assert.False(HostAppResolver.IsSharedRuntime(@"msedgewebview2.exe"));
        Assert.False(HostAppResolver.IsSharedRuntime(null));
    }

    [Fact]
    public void OnlyAdministratorsOrSystemOwnTheEngineName()
    {
        Assert.True(EngineOwnership.IsTrustedOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null)));
        Assert.True(EngineOwnership.IsTrustedOwner(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null)));
        Assert.False(EngineOwnership.IsTrustedOwner(new SecurityIdentifier("S-1-5-21-1-2-3-1001")));
        Assert.False(EngineOwnership.IsTrustedOwner(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null)));
        Assert.False(EngineOwnership.IsTrustedOwner(null));
    }

    [Fact]
    public void APlantedObjectWithTheEngineNameDoesNotStopTheEngine()
    {
        EngineOwnership.Name = @"Local\GimboWallTest_" + Guid.NewGuid().ToString("N");
        // Not a semaphore at all: before, the host read this as "another host owns the engine" forever.
        using var planted = new Mutex(true, EngineOwnership.Name);

        Assert.True(EngineOwnership.TryAcquire());
        Assert.True(EngineOwnership.IsOwned);

        EngineOwnership.Release();
        Assert.False(EngineOwnership.IsOwned);
    }

    [Fact]
    public void ARecoveryScriptIgnoresAnEngineNameOwnedByAnyoneElse()
    {
        var script = PolicyRecovery.BuildRecoveryScript();
        Assert.Contains("GetOwner([System.Security.Principal.SecurityIdentifier])", script);
        Assert.Contains("if ($sid -eq 'S-1-5-32-544' -or $sid -eq 'S-1-5-18') { exit 0 }", script);
    }

    [Fact]
    public void OnlyOurOwnTwoProgramsInOurFolderAreOurs()
    {
        var dir = @"C:\Program Files\Gimbo Wall";
        Assert.True(EngineOwnership.IsExeIn(dir, @"C:\Program Files\Gimbo Wall\gimbowall.exe", "GimboWall.exe", "GimboWall.Service.exe"));
        Assert.True(EngineOwnership.IsExeIn(dir + "\\", @"C:\Program Files\Gimbo Wall\GimboWall.Service.exe", "GimboWall.exe", "GimboWall.Service.exe"));

        Assert.False(EngineOwnership.IsExeIn(dir, @"C:\Users\me\Downloads\GimboWall-stuff\x.exe", "GimboWall.exe", "GimboWall.Service.exe"));
        Assert.False(EngineOwnership.IsExeIn(dir, @"C:\Users\me\AppData\Local\Temp\GimboWall.exe", "GimboWall.exe"));
        Assert.False(EngineOwnership.IsExeIn(dir, @"C:\Program Files\Gimbo Wall\GimboWall.Service.exe", "GimboWall.exe"));
        Assert.False(EngineOwnership.IsExeIn(dir, @"C:\Program Files\Gimbo Wall\Sub\..\..\Other\GimboWall.exe", "GimboWall.exe"));
        Assert.False(EngineOwnership.IsExeIn(dir, null, "GimboWall.exe"));
        Assert.False(EngineOwnership.IsExeIn(dir, "", "GimboWall.exe"));
    }

    [Fact]
    public void TheOwnProgramsAreTheOnesNextToThisAssembly()
    {
        Assert.True(EngineOwnership.IsOwnExe(Path.Combine(AppContext.BaseDirectory, "GimboWall.Service.exe")));
        Assert.False(EngineOwnership.IsOwnExe(Path.Combine(Path.GetTempPath(), "GimboWall.exe")));
    }
}
