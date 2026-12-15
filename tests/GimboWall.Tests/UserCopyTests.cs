using System.IO;
using System.Security.Principal;
using GimboWall.Common.Models;
using GimboWall.Service.Rules;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class UserCopyTests
{
    [Fact]
    public void CopiesOnlyGoToTheSecuredFolderAndReplaceTheOldOne()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            // Without admin rights the folder cannot be secured, so nothing is written for another program to read.
            Assert.Throws<IOException>(() => ShellOpen.CreateUserCopy("test-copy.log", out _));
            return;
        }
        string first, second;
        using (var a = ShellOpen.CreateUserCopy("test-copy-a.log", out first)) a.WriteByte(1);
        using (var b = ShellOpen.CreateUserCopy("test-copy-b.log", out second)) b.WriteByte(2);
        Assert.False(File.Exists(first));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(second));
        File.Delete(second);
    }

    [Fact]
    public void AFreshAllowForgetsTheHashAndSignerOfAnEarlierOne()
    {
        var dir = Directory.CreateTempSubdirectory("GimboWall-upsert-").FullName;
        try
        {
            var store = new RuleStore(Path.Combine(dir, "rules.json"));
            const string exe = @"C:\Tools\tool.exe";
            store.Upsert(new AppRule { AppPath = exe, Verdict = Verdict.Allow });
            store.UpdateMetadata(new AppRule { AppPath = exe, LastKnownHash = "AA", LastKnownSigner = "X" });

            store.Upsert(new AppRule { AppPath = exe, Verdict = Verdict.Allow, LastKnownHash = "AA", LastKnownSigner = "X" });
            Assert.True(store.TryGet(exe, out var kept));
            Assert.Equal("AA", kept.LastKnownHash); // still allowed: nothing is forgotten

            store.Upsert(kept with { Verdict = Verdict.Block });
            store.Upsert(kept with { Verdict = Verdict.Allow });
            Assert.True(store.TryGet(exe, out var fresh));
            Assert.Null(fresh.LastKnownHash);
            Assert.Null(fresh.LastKnownSigner);
        }
        finally { Directory.Delete(dir, true); }
    }
}
