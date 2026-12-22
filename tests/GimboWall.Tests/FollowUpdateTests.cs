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
