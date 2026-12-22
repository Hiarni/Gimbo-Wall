using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>
/// "Allow temporarily" is offered on blocked rules. When it runs out the block has to come
/// back; deleting the rule would silently turn a permanent block into a prompt.
/// The engine is never enabled here, so no firewall rule is touched.
/// </summary>
public class TemporaryAllowTests : IDisposable
{
    private const string App = @"C:\Apps\Demo.exe";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly FirewallService _svc;

    public TemporaryAllowTests()
    {
        Directory.CreateDirectory(_dir);
        _svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    private AppRule Rule() => _svc.Store.TryGet(App, out var r) ? r : throw new InvalidOperationException("no rule");

    [Fact]
    public void EditingATemporaryAllowStillBringsTheBlockBack()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Block);
        var until = DateTime.UtcNow.AddMinutes(30);
        _svc.AllowUntil(App, Direction.Outbound, until);

        // Saving the edit dialog keeps the expiry, so it must keep what the rule goes back to.
        _svc.UpdateRule(App, Verdict.Allow, Verdict.Allow, expiresUtc: until);
        Assert.Equal(Verdict.Block, Rule().PreviousOutboundVerdict);

        _svc.UpdateRule(App, Verdict.Allow, Verdict.Allow, expiresUtc: DateTime.UtcNow.AddMinutes(-1));
        _svc.RemoveExpiredRules();
        Assert.Equal(Verdict.Block, Rule().EffectiveOutboundVerdict);
        Assert.Equal(Verdict.Block, Rule().EffectiveInboundVerdict);
    }

    /// <summary>"End now" from a menu opened before the allow ran out deleted the block it had gone back to.</summary>
    [Fact]
    public void EndingATemporaryAllowThatAlreadyRanOutKeepsTheBlock()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Block);
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddMinutes(30));
        Assert.True(_svc.EndTimedAllow(App));
        Assert.Equal(Verdict.Block, Rule().EffectiveOutboundVerdict);

        Assert.False(_svc.EndTimedAllow(App));
        Assert.Equal(Verdict.Block, Rule().EffectiveOutboundVerdict);
        Assert.Null(Rule().ExpiresUtc);
    }

    [Fact]
    public void ABlockComesBackWhenTheTemporaryAllowRunsOut()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Block);

        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddMinutes(30));
        Assert.Equal(Verdict.Allow, Rule().EffectiveOutboundVerdict);

        // Extending it keeps what it goes back to.
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddMinutes(-1));
        _svc.RemoveExpiredRules();

        var rule = Rule();
        Assert.Null(rule.ExpiresUtc);
        Assert.Equal(Verdict.Block, rule.EffectiveOutboundVerdict);
        Assert.Equal(Verdict.Block, rule.EffectiveInboundVerdict);
    }

    [Fact]
    public void ADirectionNeverDecidedAsksAgainAfterTheTemporaryAllow()
    {
        // Allowed outbound, inbound never decided: inbound asks on its first attempt.
        _svc.UpdateRule(App, Verdict.Block, Verdict.Allow, inboundUndecided: true);
        Assert.True(Rule().AsksFor(Direction.Inbound));

        _svc.AllowUntil(App, Direction.Inbound, DateTime.UtcNow.AddMinutes(-1));
        _svc.RemoveExpiredRules();

        var rule = Rule();
        Assert.Equal(Verdict.Allow, rule.EffectiveOutboundVerdict);
        Assert.True(rule.AsksFor(Direction.Inbound));
    }

    [Fact]
    public void ATemporaryAllowWithoutAnEarlierRuleIsRemoved()
    {
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddMinutes(-1));
        _svc.RemoveExpiredRules();

        Assert.False(_svc.Store.TryGet(App, out _));
    }
}
