using GimboWall.Service.Engine;

namespace GimboWall.Tests;

/// <summary>Fixes of 2.1.1 in the engine. The engine is never enabled here, so no firewall rule is touched.</summary>
public class Fixes211EngineTests
{
    [Fact]
    public void ALostAllowIsAppliedAgainOnlyAfterThePause()
    {
        var applied = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var t0 = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(FirewallService.ReapplyDue(applied, "app", t0));
        Assert.False(FirewallService.ReapplyDue(applied, "APP", t0.AddSeconds(29)));
        // Once per session before: an allow a racing hold had overwritten never came back.
        Assert.True(FirewallService.ReapplyDue(applied, "app", t0.AddSeconds(30)));
        // A clock set back must not stop the healing until it catches up.
        Assert.True(FirewallService.ReapplyDue(applied, "app", t0.AddHours(-1)));
        Assert.True(FirewallService.ReapplyDue(applied, "other", t0));
    }
}
