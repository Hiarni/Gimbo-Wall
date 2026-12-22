using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>Own Windows rules nobody saved any more go at the next enable, and a late check never undoes the user's newer word.</summary>
public class OrphanedRuleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly FirewallService _svc;

    public OrphanedRuleTests()
    {
        Directory.CreateDirectory(_dir);
        _svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("GimboWall-Allow-demo~0123456789abcdef", @"C:\Apps\demo.exe", true, true)]       // cleared from the list, the allow stayed
    [InlineData("GimboWall-Allow-demo~0123456789abcdef-in", @"C:\Apps\demo.exe", true, true)]
    [InlineData("GimboWall-Block-demo~0123456789abcdef", @"C:\Apps\demo.exe", true, false)]      // a hold: only blocks
    [InlineData("GimboWall-Block-demo~0123456789abcdef", @"C:\Apps\demo.exe", false, true)]      // the version before an update
    [InlineData("GimboWall-Allow-GimboWall~0123456789abcdef", @"D:\Portable\GimboWall.exe", true, false)]
    [InlineData("GimboWall-Allow-MsMpEng~0123456789abcdef", @"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.1\MsMpEng.exe", true, false)]
    [InlineData("GimboWall-Allow-Core-DNS-UDP", null, false, false)]
    [InlineData("GimboWall-Killswitch-BlockAll-Out", null, false, false)]
    [InlineData("GimboWall-Allow-Pkg-Kept.App_abc", null, false, false)]
    [InlineData("GimboWall-Allow-Pkg-Kept.App_abc-in", null, false, false)]
    [InlineData("GimboWall-Allow-Pkg-Gone.App_abc-in", null, false, true)]
    [InlineData("GimboWall-Block-Pkg-Gone.App_abc", null, false, false)]
    [InlineData("GimboWall-Allow-demo~0123456789abcdef", null, true, false)]                     // unreadable: stays
    public void OnlyLeftoversGo(string name, string? program, bool exists, bool orphan)
        => Assert.Equal(orphan, RealFirewall.IsOrphan(name, () => program, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Kept.App_abc" }, _ => exists));

    [Fact]
    public void ACheckThatTookSecondsKeepsABlockSetMeanwhile()
    {
        const string app = @"C:\Apps\Demo.exe";
        _svc.SetVerdict(app, Verdict.Block);
        Assert.False(_svc.RevokeAllow(app));
        Assert.True(_svc.Store.TryGet(app, out _));
        _svc.SetVerdict(app, Verdict.Allow);
        Assert.True(_svc.RevokeAllow(app));
        Assert.False(_svc.Store.TryGet(app, out _));
        Assert.False(_svc.RevokeAllow(app));
    }

    /// <summary>The swap was judged on the rule read before the user's block: the block went with it.</summary>
    [Fact]
    public void ASwapNoticedAfterABlockLeavesTheBlock()
    {
        var exe = Path.Combine(_dir, "demo.exe");
        File.WriteAllBytes(exe, [0x4D, 0x5A, 1]);
        _svc.Store.Upsert(new AppRule { AppPath = exe, Verdict = Verdict.Allow, LastKnownSigner = "Some Publisher", LastKnownHash = "00" });
        Assert.True(_svc.Store.TryGet(exe, out var before));
        _svc.SetVerdict(exe, Verdict.Block);

        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        Assert.Null(SignerCheck.Run(ref before, _svc, notifications));
        Assert.True(_svc.Store.TryGet(exe, out var now));
        Assert.Equal(Verdict.Block, now.Verdict);
        Assert.Empty(notifications.All);
    }
}
