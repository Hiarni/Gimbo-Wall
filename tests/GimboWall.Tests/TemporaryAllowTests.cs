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

    /// <summary>The allow is withdrawn while "for one hour" waits its turn: afterwards it must not come back for good.</summary>
    [Fact]
    public async Task AnAllowWithdrawnMeanwhileDoesNotComeBackWhenTheTimeIsUp()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Allow);
        var gate = typeof(FirewallService).GetField("_ruleWriteLock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(_svc)!;
        using var held = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        var revoke = Task.Run(() => { lock (gate) { held.Set(); go.Wait(); return _svc.RevokeAllow(App); } });
        held.Wait();
        var allow = Task.Run(() => _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddHours(1)));
        await Task.Delay(300);
        go.Set();
        Assert.True(await revoke);
        await allow.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Null(Rule().PreviousOutboundVerdict);
    }

    /// <summary>A Store app on another drive has no family name in its path: an edit from the list (no live process) erased the learned one.</summary>
    [Fact]
    public void AnEditWithoutTheProcessKeepsTheLearnedFamilyName()
    {
        const string store = @"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe";
        _svc.Store.Upsert(new AppRule { AppPath = store, Verdict = Verdict.Allow, PackageFamilyName = "Contoso.App_8wekyb3d8bbwe" });

        _svc.UpdateRule(store, Verdict.Block, Verdict.Allow);
        Assert.True(_svc.Store.TryGet(store, out var edited));
        Assert.Equal("Contoso.App_8wekyb3d8bbwe", edited.PackageFamilyName);

        _svc.SetVerdict(store, Verdict.Block);
        Assert.True(_svc.Store.TryGet(store, out var blocked));
        Assert.Equal("Contoso.App_8wekyb3d8bbwe", blocked.PackageFamilyName);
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
