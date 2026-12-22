using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>A rule following a Store app into its new version folder.</summary>
public sealed class FollowUpdateTests : IDisposable
{
    private static readonly string Apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
    private static readonly string Old = Path.Combine(Apps, @"Pub.App_1.0.0.0_x64__abc123\app.exe");
    private static readonly string Now = Path.Combine(Apps, @"Pub.App_2.0.0.0_x64__abc123\app.exe");
    private readonly string _dir = Directory.CreateTempSubdirectory("gw-follow-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private FirewallService Service()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        svc.Store.Upsert(new AppRule { AppPath = Old, Verdict = Verdict.Allow, PackageFamilyName = "Pub.App_abc123" });
        svc.ReapplyAllowRules();
        Assert.True(svc.IsSynced(Old));
        return svc;
    }

    /// <summary>The old path stayed "synced": the next full sync removed it as gone, and with it the new version's package block.</summary>
    [Fact]
    public void TheSyncedPathMovesWithTheRule()
    {
        var svc = Service();

        var moved = svc.FollowUpdate(Now, svc.Store.All.Single());

        Assert.Equal(Now, moved!.AppPath);
        Assert.False(svc.IsSynced(Old));
        Assert.True(svc.IsSynced(Now));
    }

    /// <summary>A block of the updated program was saved on the old version's path: the next sync took it away again.</summary>
    [Fact]
    public void AVerdictForTheUpdatedProgramIsSavedOnItsNewPath()
    {
        if (UpdatedProgram(Verdict.Allow) is not var (svc, old, now)) return;

        svc.SetVerdict(now, Verdict.Block);

        Assert.Equal(now, svc.Store.All.Single().AppPath);
        Assert.Equal(Verdict.Block, svc.Store.All.Single().Verdict);
        Assert.True(svc.IsSynced(now));
        Assert.False(svc.IsSynced(old));
    }

    /// <summary>Only an allow followed the update: a blocked program got through on another app's allow for the new version's path.</summary>
    [Fact]
    public void ABlockFollowsTheUpdateToo()
    {
        if (UpdatedProgram(Verdict.Block) is not var (svc, old, now)) return;

        svc.LayBlockOnOtherProgram(now, 0);

        Assert.Equal(now, svc.Store.All.Single().AppPath);
        Assert.Equal(Verdict.Block, svc.Store.All.Single().Verdict);
        Assert.True(svc.IsSynced(now));
        Assert.False(svc.IsSynced(old));
    }

    /// <summary>A rule on a version that is gone, and the program in its folder now. Needs one that is really there:
    /// the WebView2 runtime is part of Windows 11. Null without it.</summary>
    private (FirewallService Service, string Old, string Now)? UpdatedProgram(Verdict verdict)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\EdgeWebView\Application");
        var now = Directory.Exists(root) ? Directory.GetFiles(root, "msedgewebview2.exe", SearchOption.AllDirectories).FirstOrDefault() : null;
        if (now == null) return null;
        var old = Path.Combine(root, "1.0.0.0", "msedgewebview2.exe");
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        svc.Store.Upsert(new AppRule { AppPath = old, Verdict = verdict });
        svc.ReapplyAllowRules();
        return (svc, old, now);
    }

    /// <summary>Another program of the package connected first after an update: the new version was opened while the rule stayed on
    /// the old path, where a later change in the list did not reach it.</summary>
    [Fact]
    public void TheRuleMovesWhenAnotherProgramConnectsFirst()
    {
        var svc = Service();
        var helper = Path.Combine(Path.GetDirectoryName(Now)!, "helper.exe");

        svc.LaySavedRule(helper, 0);

        Assert.StartsWith(Path.GetDirectoryName(Now)!, svc.Store.All.Single().AppPath);
        Assert.False(svc.IsSynced(Old));
    }

    /// <summary>The update renamed the main program: a verdict for the new one was saved beside the old rule and contradicted it.</summary>
    [Fact]
    public void ARenamedProgramTakesTheRuleOver()
    {
        var svc = Service();
        var renamed = Path.Combine(Path.GetDirectoryName(Now)!, "new.exe");

        svc.SetVerdict(renamed, Verdict.Block);

        var rule = svc.Store.All.Single();
        Assert.Equal(renamed, rule.AppPath);
        Assert.Equal(Verdict.Block, rule.Verdict);

        // From a list drawn before: it removed nothing, and the rule stayed.
        svc.RemoveRule(Old);
        Assert.Empty(svc.Store.All);
    }

    /// <summary>The renamed program was measured by the old one's signer: the next check withdrew the allow as "signer changed".</summary>
    [Fact]
    public void ARenamedProgramDoesNotInheritTheSigner()
    {
        var svc = Service();
        svc.Store.UpdateMetadata(svc.Store.All.Single() with { LastKnownSigner = "Contoso", LastKnownHash = "AB" });

        svc.LaySavedRule(Path.Combine(Path.GetDirectoryName(Now)!, "new.exe"), 0);

        Assert.Null(svc.Store.All.Single().LastKnownSigner);
        Assert.Null(svc.Store.All.Single().LastKnownHash);
    }

    /// <summary>The same program in its new version is still held to its signer.</summary>
    [Fact]
    public void AnUpdatedProgramKeepsItsSigner()
    {
        var svc = Service();
        svc.Store.UpdateMetadata(svc.Store.All.Single() with { LastKnownSigner = "Contoso" });

        Assert.Equal("Contoso", svc.FollowUpdate(Now, svc.Store.All.Single())!.LastKnownSigner);
    }

    /// <summary>A backup from before an update: the new version's path is out of the list, but the package's rule still covers it.
    /// Removing it took the package block along.</summary>
    [Fact]
    public void ARestoredOlderVersionStillCoversTheNewOne()
    {
        var svc = Service();

        Assert.True(svc.TryGetLaidRule(Now, out var rule));
        Assert.Equal(Old, rule.AppPath);
        Assert.False(svc.TryGetLaidRule(@"C:\Other\app.exe", out _));
    }

    /// <summary>The user's own block of the shared runtime counts more than an allowed host app.</summary>
    [Fact]
    public void ABlockedHelperStaysBlocked()
    {
        var svc = Service();
        const string helper = @"C:\Runtime\msedgewebview2.exe";
        Assert.True(svc.HelperMayPass(helper, Old, 0));
        Assert.False(svc.HelperMayPass(helper, @"C:\Other\app.exe", 0));

        svc.Store.Upsert(new AppRule { AppPath = helper, Verdict = Verdict.Block });

        Assert.False(svc.HelperMayPass(helper, Old, 0));
    }

    [Fact]
    public void OtherVersionsArePackagesOfTheSameFamily()
    {
        string Dir(string name) => Directory.CreateDirectory(Path.Combine(_dir, "apps", name)).FullName;
        var v2 = Dir("Pub.App_2.0.0.0_x64__abc123");
        Dir("Pub.App_1.0.0.0_x64__other");
        Dir("Pub.AppX_1.0.0.0_x64__abc123");
        Dir("Pub.App");
        var gone = Path.Combine(_dir, "apps", "Pub.App_1.0.0.0_x64__abc123");

        Assert.Equal([v2], GimboWall.Common.PackagePath.OtherVersionDirs(gone));
        Assert.Empty(GimboWall.Common.PackagePath.OtherVersionDirs(v2));
    }

    /// <summary>A held program stayed "held" for good when its answer went to the package's rule: it was never held again.</summary>
    [Fact]
    public void TheAnsweredProgramIsNoLongerHeld()
    {
        var svc = Service();
        var sibling = Path.Combine(Path.GetDirectoryName(Old)!, @"tools\helper.exe");

        svc.SetVerdict(sibling, Verdict.Block);
        svc.UpdateRule(sibling, Verdict.Block, Verdict.Allow);

        Assert.False(svc.IsPendingHold(sibling));
        Assert.False(svc.IsPendingHold(Old));
    }

    /// <summary>Programs deeper in a package follow its verdict once they have a rule, or a block would leave their allow.</summary>
    [Fact]
    public void OnlyDeeperProgramsWithARuleFollowThePackage()
    {
        string a = @"C:\pkg\sub\a.exe", b = @"C:\pkg\sub\b.exe";
        var names = new List<string>();
        Assert.Empty(GimboWall.Service.Wfp.RealFirewall.ProgramsWithRule([a, b], n => { names.Add(n); return false; }));
        var inboundBlockOfB = names[^1];

        Assert.Equal([b], GimboWall.Service.Wfp.RealFirewall.ProgramsWithRule([a, b], n => n == inboundBlockOfB));
    }

    /// <summary>A verdict for another program of the package was laid on that one alone: the list showed the first as blocked, its allow stayed.</summary>
    [Fact]
    public void AVerdictForAnotherProgramOfThePackageGoesToTheRulesProgram()
    {
        var svc = Service();
        var sibling = Path.Combine(Path.GetDirectoryName(Old)!, @"tools\helper.exe");

        svc.SetVerdict(sibling, Verdict.Block);
        Assert.False(svc.IsSynced(sibling));
        Assert.Equal(Verdict.Block, svc.Store.All.Single().Verdict);
        Assert.Equal(Old, svc.Store.All.Single().AppPath);

        svc.UpdateRule(sibling, Verdict.Block, Verdict.Allow);
        Assert.False(svc.IsSynced(sibling));
        Assert.Equal(Verdict.Allow, svc.Store.All.Single().OutboundVerdict);
    }

    /// <summary>Removed just before the move: the old copy's allow was laid on the new version and never taken away.</summary>
    [Fact]
    public void ARuleRemovedMeanwhileLaysNothing()
    {
        var svc = Service();
        var copy = svc.Store.All.Single();
        svc.Store.Remove(Old);

        Assert.Null(svc.FollowUpdate(Now, copy));
    }
}
