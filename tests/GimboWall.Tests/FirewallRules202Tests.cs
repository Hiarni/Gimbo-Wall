using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.Service.Wfp;
using static GimboWall.Tests.FirewallStateTests;

namespace GimboWall.Tests;

/// <summary>
/// Profile on/off restore, Git companions with a rule of their own, reused PIDs and one-time allows of another
/// instance. The engine is never enabled here, so no firewall rule is touched.
/// </summary>
[Collection("ConnectionLog")]
public class FirewallRules202Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly FirewallService _svc;

    public FirewallRules202Tests()
    {
        Directory.CreateDirectory(_dir);
        BlockedLog.PathOverride = Path.Combine(_dir, "blocked.log");
        _svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
    }

    public void Dispose()
    {
        BlockedLog.PathOverride = null;
        ConnectionLogReader.Reset();
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void AProfileTheUserHadOffIsSwitchedOffAgain()
    {
        var policy = new FakePolicy();
        policy.FirewallEnabled[2] = false;
        policy.DefaultInboundAction[4] = 1;
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();

        RealFirewall.CaptureProfiles(policy, captured);
        RealFirewall.ApplyProfileActions(policy, 0, 0);
        RealFirewall.RestoreProfiles(policy, captured);

        Assert.False(policy.FirewallEnabled[2]);
        Assert.True(policy.FirewallEnabled[1]);
        Assert.True(policy.FirewallEnabled[4]);
        Assert.Equal(1, policy.DefaultInboundAction[4]);
        Assert.All(policy.DefaultOutboundAction.Values, v => Assert.Equal(1, v));
    }

    [Fact]
    public void WindowsOwnBlockDialogIsOffWhileProtectedAndComesBackAsItWas()
    {
        var policy = new FirewallStateTests.FakePolicy();
        policy.NotificationsDisabled[1] = true;
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();

        RealFirewall.CaptureProfiles(policy, captured);
        RealFirewall.ApplyProfileActions(policy, 0, 0);
        Assert.All(policy.NotificationsDisabled.Values, Assert.True);

        RealFirewall.RestoreProfiles(policy, captured);
        Assert.True(policy.NotificationsDisabled[1]);
        Assert.False(policy.NotificationsDisabled[2]);
        Assert.False(policy.NotificationsDisabled[4]);

        RealFirewall.ApplyProfileActions(policy, 0, 0);
        RealFirewall.RestoreProfiles(policy, []);
        Assert.All(policy.NotificationsDisabled.Values, Assert.False);
    }

    [Fact]
    public void WithoutACaptureNoProfileIsSwitchedOff()
    {
        var policy = new FakePolicy();

        RealFirewall.RestoreProfiles(policy, []);

        Assert.All(policy.FirewallEnabled.Values, Assert.True);
    }

    [Fact]
    public void ACompanionWithItsOwnRuleKeepsIt()
    {
        const string git = @"C:\Program Files\Git\cmd\git.exe";
        const string curl = @"C:\Program Files\Git\mingw64\bin\curl.exe";
        const string remote = @"C:\Program Files\Git\mingw64\libexec\git-core\git-remote-https.exe";
        string[] paths = [git, curl, remote];

        Assert.Equal([git, remote], RealFirewall.WithoutOwnRules(git, paths, p => p == curl || p == git));
        Assert.Equal(paths, RealFirewall.WithoutOwnRules(git, paths, null));
        // Also asked about running one-time allows when a rule goes: a.exe ending must not close b.exe, but does close itself.
        Assert.Equal([git], RealFirewall.WithoutOwnRules(git, paths, _ => true));
    }

    [Fact]
    public void OnlyTheExactPathCountsAsOwnRule()
    {
        const string ssh = @"C:\Program Files\Git\usr\bin\ssh.exe";
        _svc.UpdateRule(ssh, Verdict.Allow, Verdict.Allow);

        Assert.True(RealFirewall.HasOwnRule!(ssh.ToUpperInvariant()));
        Assert.False(RealFirewall.HasOwnRule!(@"C:\Program Files\Git\cmd\git.exe"));
    }

    [Fact]
    public void APidIsOnlyKeptWhileItRunsTheSameProgram()
    {
        var self = Environment.ProcessPath!;

        Assert.Equal(Environment.ProcessId, FirewallService.PidIfSameProgram(self.ToUpperInvariant(), Environment.ProcessId));
        Assert.Equal(0, FirewallService.PidIfSameProgram(@"C:\Apps\Other.exe", Environment.ProcessId));
        Assert.Equal(0, FirewallService.PidIfSameProgram(self, 0));
    }

    [Fact]
    public void AnotherInstanceDoesNotEndTheOneTimeAllow()
    {
        var self = Environment.ProcessPath!;
        _svc.AllowRequest(Event(self, Environment.ProcessId), alsoInbound: false, permanent: false);

        Assert.False(_svc.TryGetSession(self, Environment.ProcessId + 4, out _));
        Assert.True(_svc.TryGetSession(self, Environment.ProcessId, out var verdict));
        Assert.Equal(Verdict.Allow, verdict);
    }

    [Fact]
    public void AnAllowOnceCoversASecondCopyAgainstAHold()
    {
        var self = Environment.ProcessPath!;
        Assert.False(_svc.HasAllowOnceFor(self));
        _svc.AllowRequest(Event(self, Environment.ProcessId), alsoInbound: false, permanent: false);
        Assert.True(_svc.HasAllowOnceFor(self));
    }

    /// <summary>The session knew no direction: laying the saved rule again closed a one-time inbound allow, and a second
    /// one-time allow outbound closed the first one's inbound.</summary>
    [Fact]
    public void AOneTimeAllowKeepsTheDirectionsItOpened()
    {
        var self = Environment.ProcessPath!;
        _svc.AllowRequest(Event(self, Environment.ProcessId) with { Direction = Direction.Inbound }, alsoInbound: false, permanent: false);

        Assert.True(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Inbound));
        Assert.False(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Outbound));

        _svc.AllowRequest(Event(self, Environment.ProcessId), alsoInbound: false, permanent: false);
        Assert.True(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Inbound));
        Assert.True(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Outbound));
    }

    /// <summary>A block set since through a sibling of the package (its rule is shared, its session is not dropped) must not
    /// be undone by the one-time direction laid again.</summary>
    [Fact]
    public void AOneTimeDirectionEndsWithALaterDecision()
    {
        var self = Environment.ProcessPath!;
        _svc.AllowRequest(Event(self, Environment.ProcessId) with { Direction = Direction.Inbound }, alsoInbound: false, permanent: false);
        Assert.True(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Inbound));

        _svc.Store.Upsert(new AppRule { AppPath = self, Verdict = Verdict.Block });
        Assert.False(_svc.OnceAllowCovers(self, Environment.ProcessId, Direction.Inbound));

        var asking = new AppRule { AppPath = self, Verdict = Verdict.Block, OutboundVerdict = Verdict.Allow };
        Assert.True(FirewallService.OnceAllowOpens(true, asking, Direction.Inbound));
        Assert.True(FirewallService.OnceAllowOpens(true, null, Direction.Inbound));
        Assert.False(FirewallService.OnceAllowOpens(true, asking with { InboundVerdict = Verdict.Block }, Direction.Inbound));
    }

    /// <summary>Blocking one SystemApps program took the package allow from a sibling still on a one-time allow.</summary>
    [Fact]
    public void ASiblingsOneTimeAllowKeepsThePackageAllow()
    {
        var family = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps", "MicrosoftWindows.Client.CBS_cw5n1h2txyewy");
        var searchHost = Path.Combine(family, "SearchHost.exe");
        var textInput = Path.Combine(family, "TextInputHost.exe");
        _svc.AllowRequest(Event(searchHost, 0), alsoInbound: false, permanent: false);

        var open = _svc.OnceAllowsAsRules();
        Assert.True(FirewallService.OtherAllowsPackage(textInput, null, inbound: false, open));
        Assert.False(FirewallService.OtherAllowsPackage(textInput, null, inbound: true, open));
    }

    /// <summary>A one-time inbound allow laid over by its package's rule asked again (the rule asks inbound), the card was
    /// dropped (a session runs), so the program stayed blocked; now the block event lays the allow again.</summary>
    [Fact]
    public void ABlockInADirectionOfARunningOneTimeAllowIsNotAskedAgain()
    {
        var self = Environment.ProcessPath!;
        _svc.Store.Upsert(new AppRule { AppPath = self, Verdict = Verdict.Block, OutboundVerdict = Verdict.Allow });
        const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        // Start would watch the event log; only the link to the service is needed.
        typeof(ConnectionMonitor).GetField("_svc", priv)!.SetValue(_svc.Monitor, _svc);
        var skip = typeof(ConnectionMonitor).GetMethod("ShouldSkipPrompt", priv)!;
        bool Skips() => (bool)skip.Invoke(_svc.Monitor, [self, Environment.ProcessId, (Direction?)Direction.Inbound])!;

        Assert.False(Skips());
        _svc.AllowRequest(Event(self, Environment.ProcessId) with { Direction = Direction.Inbound }, alsoInbound: false, permanent: false);
        Assert.True(Skips());
    }

    private static ConnectionEvent Event(string app, int pid) => new()
    {
        AppPath = app,
        RemoteAddress = "93.184.216.34",
        RemotePort = 443,
        Protocol = "TCP",
        Direction = Direction.Outbound,
        ProcessId = pid,
    };
}
