using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>A request answered later from the notifications decides the direction that asked, not always outbound.</summary>
public class PendingDirectionTests : IDisposable
{
    private const string App = @"C:\Apps\Demo.exe";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly FirewallService _svc;

    public PendingDirectionTests()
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
    public void AllowingAnInboundRequestOpensOnlyInbound()
    {
        _svc.DecideLater(App, inbound: true, allow: true);
        Assert.Equal(Verdict.Allow, Rule().EffectiveInboundVerdict);
        Assert.Equal(Verdict.Block, Rule().EffectiveOutboundVerdict);
        Assert.True(Rule().AsksFor(Direction.Outbound));
    }

    [Fact]
    public void BlockingAnInboundRequestKeepsTheOutboundAllow()
    {
        _svc.SetVerdict(App, Verdict.Allow);
        _svc.DecideLater(App, inbound: true, allow: false);
        Assert.Equal(Verdict.Allow, Rule().EffectiveOutboundVerdict);
        Assert.Equal(Verdict.Block, Rule().EffectiveInboundVerdict);
        Assert.False(Rule().AsksFor(Direction.Inbound));
    }

    [Fact]
    public void AnOutboundAllowLeavesTheInboundRequestOpen()
    {
        Assert.False(_svc.IsDecided(App, Direction.Inbound));
        _svc.DecideLater(App, inbound: false, allow: true);
        Assert.True(_svc.IsDecided(App, Direction.Outbound));
        Assert.False(_svc.IsDecided(App, Direction.Inbound));
        _svc.DecideLater(App, inbound: true, allow: false);
        Assert.True(_svc.IsDecided(App, Direction.Inbound));
    }

    /// <summary>An answer for the other direction would end the running one-time allow.</summary>
    [Fact]
    public void ARunningOneTimeAllowSettlesBothDirections()
    {
        _svc.AllowRequest(new ConnectionEvent { AppPath = App, RemoteAddress = "1.2.3.4" }, alsoInbound: false, permanent: false);
        Assert.True(_svc.IsDecided(App, Direction.Inbound));
    }

    /// <summary>Allowing the other direction for good saved the hour-long outbound allow along, without its end.</summary>
    [Fact]
    public void AnInboundAllowDoesNotMakeATimedOutboundAllowPermanent()
    {
        _svc.SetVerdict(App, Verdict.Block);
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddHours(1));
        _svc.DecideLater(App, inbound: true, allow: true);
        Assert.Equal(Verdict.Allow, Rule().EffectiveInboundVerdict);
        Assert.Equal(Verdict.Block, Rule().EffectiveOutboundVerdict);
        Assert.False(Rule().AsksFor(Direction.Outbound));
        Assert.Null(Rule().ExpiresUtc);
    }

    [Theory]
    [InlineData(Verdict.Block, Verdict.Block)]
    [InlineData(Verdict.Allow, Verdict.Allow)]
    public void AnInboundBlockDoesNotMakeATimedOutboundAllowPermanent(Verdict before, Verdict after)
    {
        _svc.UpdateRule(App, Verdict.Block, before);
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddHours(1));
        _svc.DecideLater(App, inbound: true, allow: false);
        Assert.Equal(Verdict.Block, Rule().EffectiveInboundVerdict);
        Assert.Equal(after, Rule().EffectiveOutboundVerdict);
        Assert.Null(Rule().ExpiresUtc);
    }

    [Theory]
    [InlineData(Verdict.Block, Verdict.Block)]
    [InlineData(Verdict.Allow, Verdict.Allow)]
    public void AnOutboundAllowDoesNotMakeATimedInboundAllowPermanent(Verdict before, Verdict after)
    {
        _svc.UpdateRule(App, before, Verdict.Block);
        _svc.AllowUntil(App, Direction.Inbound, DateTime.UtcNow.AddHours(1));
        _svc.DecideLater(App, inbound: false, allow: true);
        Assert.Equal(Verdict.Allow, Rule().EffectiveOutboundVerdict);
        Assert.Equal(after, Rule().EffectiveInboundVerdict);
        Assert.Null(Rule().ExpiresUtc);
    }

    [Fact]
    public void AListTheFileIsAheadOfIsNotCurrent()
    {
        _svc.SetVerdict(App, Verdict.Allow);
        Assert.True(_svc.Store.IsCurrent());
        var file = Path.Combine(_dir, "rules.json");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        Assert.False(_svc.Store.IsCurrent());
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(new RuleStore(file).IsCurrent());
    }

    [Fact]
    public void BothDirectionsKeepTheirOwnEntry()
    {
        var path = Path.Combine(_dir, "notifications.json");
        var store = new NotificationStore(path);
        store.Add(AppNotificationKind.PendingDecision, App, "Demo", "1.2.3.4:443");
        store.Add(AppNotificationKind.PendingDecision, App, "Demo", "5.6.7.8:50000", inbound: true);
        store.Add(AppNotificationKind.PendingDecision, App, "Demo", "5.6.7.9:50000", inbound: true);
        Assert.Equal([true, false], new NotificationStore(path).All.Select(n => n.Inbound).ToArray());
    }
}
