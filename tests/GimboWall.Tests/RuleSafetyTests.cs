using System.Net;
using System.Net.Http;
using System.Reflection;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.Service.Wfp;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>Restore, sync and self-check against what the user decided. The engine is never enabled: no firewall rule is touched.</summary>
public sealed class RuleSafetyTests : IDisposable
{
    private const string App = @"C:\Apps\Demo.exe";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly string _rules;
    private readonly FirewallService _svc;

    public RuleSafetyTests()
    {
        Directory.CreateDirectory(_dir);
        _rules = Path.Combine(_dir, "rules.json");
        _svc = new FirewallService(new RuleStore(_rules));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void ARestoredTimedAllowThatRanOutIsClosedAtOnce()
    {
        _svc.ReplaceAllRules([new AppRule
        {
            AppPath = App, Verdict = Verdict.Allow, InboundVerdict = Verdict.Block, OutboundVerdict = Verdict.Allow,
            ExpiresUtc = DateTime.UtcNow.AddDays(-1), PreviousInboundVerdict = Verdict.Block, PreviousOutboundVerdict = Verdict.Block
        }]);
        Assert.True(_svc.Store.TryGet(App, out var rule));
        Assert.Equal((Verdict.Block, (DateTime?)null), (rule.EffectiveOutboundVerdict, rule.ExpiresUtc));
    }

    [Fact]
    public void ARestoredSvchostAllowIsNotShown()
    {
        var svchost = Path.Combine(Environment.SystemDirectory, "svchost.exe");
        _svc.ReplaceAllRules([new AppRule { AppPath = svchost, Verdict = Verdict.Allow, InboundVerdict = Verdict.Allow, OutboundVerdict = Verdict.Allow },
            new AppRule { AppPath = App, Verdict = Verdict.Allow, InboundVerdict = Verdict.Block, OutboundVerdict = Verdict.Allow }]);
        Assert.Equal(App, Assert.Single(_svc.Store.All).AppPath);
    }

    /// <summary>A block is laid before it is saved: the sync must not lay the allow it read before in between.</summary>
    [Fact]
    public async Task ASyncLaysNoRuleWhileOneIsBeingChanged()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Allow);
        var rule = Assert.Single(_svc.Store.All);
        var gate = typeof(FirewallService).GetField("_ruleWriteLock", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_svc)!;
        using var held = new ManualResetEventSlim();
        using var changed = new ManualResetEventSlim();
        var change = Task.Run(() => { lock (gate) { held.Set(); changed.Wait(); } });
        held.Wait();
        var sync = Task.Run(() => _svc.LayCurrent(rule, killswitch: false));
        try { Assert.NotSame(sync, await Task.WhenAny(sync, Task.Delay(300))); }
        finally { changed.Set(); }
        await sync.WaitAsync(TimeSpan.FromSeconds(10));
        await change;
    }

    /// <summary>Blocked from the list while "allow once" waited its turn: the prompt's answer is the older decision.</summary>
    [Fact]
    public async Task AnAllowOnceDoesNotGoOverABlockDecidedMeanwhile()
    {
        var gate = typeof(FirewallService).GetField("_ruleWriteLock", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_svc)!;
        using var held = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        var block = Task.Run(() => { lock (gate) { held.Set(); go.Wait(); _svc.UpdateRule(App, Verdict.Block, Verdict.Block); } });
        held.Wait();
        var ev = new ConnectionEvent { AppPath = App, RemoteAddress = "93.184.216.34", RemotePort = 443, Protocol = "TCP", Direction = Direction.Outbound };
        var once = Task.Run(() => _svc.AllowRequest(ev, alsoInbound: false, permanent: false));
        await Task.Delay(300);
        go.Set();
        await block;
        await once.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(_svc.HasAllowOnceFor(App));
    }

    /// <summary>A reload that gave up on a held file was followed by a save that waited, and wrote the older list over the newer file.</summary>
    [Fact]
    public async Task AReloadWaitsForTheHeldFile()
    {
        var mine = new RuleStore(_rules);
        mine.Upsert(new AppRule { AppPath = App, Verdict = Verdict.Block });
        await Task.Delay(50);
        new RuleStore(_rules).Upsert(new AppRule { AppPath = @"C:\Apps\Other.exe", Verdict = Verdict.Block });

        var held = File.Open(_rules, FileMode.Open, FileAccess.Read, FileShare.None);
        var reload = Task.Run(mine.ReloadIfChanged);
        await Task.Delay(300);
        held.Dispose();
        Assert.True(await reload);
        Assert.Contains(mine.All, r => r.AppPath == @"C:\Apps\Other.exe");
    }

    /// <summary>The file held for a moment while an older list is about to be saved: what the other process wrote stays.</summary>
    [Fact]
    public async Task AnOlderListWaitsForTheHeldFile()
    {
        var mine = new RuleStore(_rules);
        mine.Upsert(new AppRule { AppPath = App, Verdict = Verdict.Block });
        await Task.Delay(50);
        new RuleStore(_rules).Upsert(new AppRule { AppPath = @"C:\Apps\Other.exe", Verdict = Verdict.Block });

        var held = File.Open(_rules, FileMode.Open, FileAccess.Read, FileShare.None);
        var change = Task.Run(() => mine.RemoveWhere(r => r.AppPath == App));
        await Task.Delay(300);
        held.Dispose();
        await change;
        Assert.Equal(@"C:\Apps\Other.exe", Assert.Single(new RuleStore(_rules).All).AppPath);
    }

    [Fact]
    public void ACoreAllowGivesWayToTheUsersOwnRule()
    {
        Assert.False(RealFirewall.LaysCoreAllow("smartscreen.exe", _ => true));
        Assert.True(RealFirewall.LaysCoreAllow("smartscreen.exe", _ => false));
        Assert.True(RealFirewall.LaysCoreAllow("smartscreen.exe", null));
    }

    [Fact]
    public void AFirewallStateReadOnlyInPartIsNotTaken()
    {
        var policy = new FirewallStateTests.FakePolicy();
        policy.FirewallEnabled.Remove(4);
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        Assert.ThrowsAny<Exception>(() => RealFirewall.CaptureOriginalActions(policy, null, captured));
        Assert.Empty(captured);

        policy.FirewallEnabled[4] = false;
        RealFirewall.CaptureOriginalActions(policy, null, captured);
        Assert.False(captured[4].Enabled);
    }

    [Theory]
    [InlineData(@"E:\tool.exe", @"E:\", true)]
    [InlineData(@"E:\Tools\tool.exe", @"E:\", false)]
    public void AFileDirectlyOnAnotherDriveIsNotProvenGone(string path, string root, bool expected) =>
        Assert.Equal(expected, RuleCleanup.LiesInRootOfOtherDrive(path, root));

    [Fact]
    public void OnTheSystemDriveItIs()
    {
        var root = Path.GetPathRoot(Environment.SystemDirectory)!;
        Assert.False(RuleCleanup.LiesInRootOfOtherDrive(root + "tool.exe", root));
    }

    /// <summary>Seen first by its prompt, a program had no version and size in its rule until the next start.</summary>
    [Fact]
    public void AProgramSeenBeforeItsRuleStillGetsItsFileData()
    {
        var exe = Path.Combine(_dir, "demo.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), exe);
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        AppInfoMonitorService.Instance.InspectAppFile(exe, notifications, _svc);
        _svc.UpdateRule(exe, Verdict.Block, Verdict.Block);
        AppInfoMonitorService.Instance.InspectAppFile(exe, notifications, _svc);
        Assert.Equal(new FileInfo(exe).Length, Assert.Single(_svc.Store.All).LastKnownFileSize);
        Assert.Empty(notifications.All);
    }

    [Fact]
    public async Task AnEndlessAnswerToTheInternetCheckIsDropped()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var serve = Task.Run(async () =>
            {
                using var client = await listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[1024]);
                await stream.WriteAsync("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n"u8.ToArray());
                try { for (var i = 0; i < 100; i++) await stream.WriteAsync(new byte[1024]); } catch (IOException) { }
            });
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            await Assert.ThrowsAsync<HttpRequestException>(() => ConnectivityService.HttpClient.GetAsync($"http://127.0.0.1:{port}/"));
            await serve;
        }
        finally { listener.Stop(); }
    }
}
