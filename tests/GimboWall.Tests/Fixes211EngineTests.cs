using GimboWall.Service.Engine;

namespace GimboWall.Tests;

/// <summary>The engine is never enabled here, so no firewall rule is touched.</summary>
public class Fixes211EngineTests
{
    [Fact]
    public void ALostAllowIsAppliedAgainOnlyAfterThePause()
    {
        var applied = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        var t0 = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(FirewallService.ReapplyDue(applied, "app", t0));
        Assert.False(FirewallService.ReapplyDue(applied, "APP", t0.AddSeconds(29)));
        // Not just once per session: an allow a racing hold overwrote must come back.
        Assert.True(FirewallService.ReapplyDue(applied, "app", t0.AddSeconds(30)));
        // A clock set back must not stop the healing until it catches up.
        Assert.True(FirewallService.ReapplyDue(applied, "app", t0.AddHours(-1)));
        Assert.True(FirewallService.ReapplyDue(applied, "other", t0));
    }
}
