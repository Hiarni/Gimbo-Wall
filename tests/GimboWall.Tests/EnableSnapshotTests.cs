using GimboWall.Common.Models;
using GimboWall.Service.Engine;

namespace GimboWall.Tests;

public class EnableSnapshotTests
{
    private static AppRule Rule(string path, Verdict verdict) =>
        new() { AppPath = path, Verdict = verdict, InboundVerdict = verdict, OutboundVerdict = verdict };

    [Fact]
    public void AnEnableAppliesTheRulesAsTheyAreNotAsTheyWereAtItsStart()
    {
        var snapshot = new[] { Rule(@"C:\A\a.exe", Verdict.Allow), Rule(@"C:\B\b.exe", Verdict.Allow), Rule(@"C:\C\c.exe", Verdict.Block) };
        // Meanwhile a.exe was blocked and b.exe removed from the list.
        var now = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase)
        {
            [@"C:\A\a.exe"] = Rule(@"C:\A\a.exe", Verdict.Block),
            [@"C:\C\c.exe"] = Rule(@"C:\C\c.exe", Verdict.Block),
        };
        bool TryGet(string path, out AppRule rule) => now.TryGetValue(path, out rule!);

        var applied = FirewallService.StillCurrent(snapshot, TryGet, killswitch: false).ToList();
        Assert.Equal([@"C:\A\a.exe", @"C:\C\c.exe"], applied.Select(r => r.AppPath));
        Assert.Equal(Verdict.Block, applied[0].EffectiveOutboundVerdict);

        // A block turned into an allow meanwhile still lays no allow under the killswitch.
        now[@"C:\C\c.exe"] = Rule(@"C:\C\c.exe", Verdict.Allow);
        Assert.Equal([@"C:\A\a.exe"], FirewallService.StillCurrent(snapshot, TryGet, killswitch: true).Select(r => r.AppPath));
    }
}
