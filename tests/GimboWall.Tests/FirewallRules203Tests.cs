using GimboWall.Service.Engine;
using GimboWall.Service.Wfp;
using static GimboWall.Tests.FirewallStateTests;

namespace GimboWall.Tests;

/// <summary>
/// Shared hosts never allowed, Git companions only from Program Files, profile restore under Group Policy,
/// derived Store SIDs and the risky baseline rules. No firewall rule is touched here.
/// </summary>
public class FirewallRules203Tests
{
    private static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    [Fact]
    public void SvchostSpelledAnotherWayIsStillASharedHost()
    {
        Assert.True(RealFirewall.IsSharedServiceHost(@"%SystemRoot%\System32\svchost.exe"));
        Assert.True(RealFirewall.IsSharedServiceHost(@"\\?\" + Path.Combine(Environment.SystemDirectory, "svchost.exe")));
        Assert.True(RealFirewall.IsSharedServiceHost(@"system"));
        Assert.False(RealFirewall.IsSharedServiceHost(@"%SystemRoot%\System32\ping.exe"));
    }

    [Fact]
    public void DefenderProgramsAreRecognisedForNoBlockRule()
    {
        Assert.True(RealFirewall.IsDefenderProgram(Path.Combine(ProgramFiles, "Windows Defender", "MsMpEng.exe")));
        Assert.True(RealFirewall.IsDefenderProgram(@"c:\programdata\microsoft\windows defender\platform\4.18.26110.10-0\nissrv.exe"));
        Assert.False(RealFirewall.IsDefenderProgram(Path.Combine(ProgramFiles, "Windows Defender Fake.exe")));
        Assert.False(RealFirewall.IsDefenderProgram(Path.Combine(ProgramFiles, "Mozilla Firefox", "firefox.exe")));
        Assert.False(RealFirewall.IsDefenderProgram("System"));
    }

    [Fact]
    public void OnlyRulesThatTakeEffectAreOffered()
    {
        var svchost = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "svchost.exe");
        var defender = Path.Combine(ProgramFiles, "Windows Defender", "MsMpEng.exe");
        var firefox = Path.Combine(ProgramFiles, "Mozilla Firefox", "firefox.exe");

        Assert.False(RealFirewall.CanAllow(svchost));
        Assert.False(RealFirewall.CanBlock(svchost));
        Assert.True(RealFirewall.CanAllow("System"));
        Assert.False(RealFirewall.CanBlock("System"));
        Assert.True(RealFirewall.CanAllow(defender));
        Assert.False(RealFirewall.CanBlock(defender));
        Assert.True(RealFirewall.CanAllow(firefox));
        Assert.True(RealFirewall.CanBlock(firefox));
    }

    [Fact]
    public void GitCompanionsOnlyComeFromProgramFiles()
    {
        Assert.True(RealFirewall.IsUnderProgramFiles(Path.Combine(ProgramFiles, "Git")));
        Assert.True(RealFirewall.IsUnderProgramFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Git")));
        Assert.False(RealFirewall.IsUnderProgramFiles(ProgramFiles));
        Assert.False(RealFirewall.IsUnderProgramFiles(ProgramFiles + "X\\Git"));
        Assert.False(RealFirewall.IsUnderProgramFiles(Path.Combine(ProgramFiles, @"..\Users\Public\Git")));
        Assert.False(RealFirewall.IsUnderProgramFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"gitkraken\Git")));
    }

    /// <summary>libexec\git-core sits in mingw64 and made it the root; a side program such as gpg.exe dragged all of Git's
    /// network programs along; and allowing ssh.exe alone opened git-remote-https.exe of a blocked Git.</summary>
    [Fact]
    public void GitCompanionsComeFromTheGitRootAndOnlyForItsGitExe()
    {
        var git = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"), "Git");
        try
        {
            Directory.CreateDirectory(Path.Combine(git, "cmd"));
            Directory.CreateDirectory(Path.Combine(git, "mingw64", "libexec", "git-core"));

            var group = RealFirewall.GitCompanions(Path.Combine(git, @"mingw64\bin\git.exe"));
            Assert.NotNull(group);
            Assert.Contains(Path.Combine(git, @"usr\bin\ssh.exe"), group);
            Assert.Contains(Path.Combine(git, @"mingw64\libexec\git-core\git-remote-https.exe"), group);
            Assert.NotNull(RealFirewall.GitCompanions(Path.Combine(git, @"cmd\git.exe")));

            Assert.Null(RealFirewall.GitCompanions(Path.Combine(git, @"mingw64\libexec\git-core\git-remote-https.exe")));
            Assert.Null(RealFirewall.GitCompanions(Path.Combine(git, @"usr\bin\ssh.exe")));
            Assert.Null(RealFirewall.GitCompanions(Path.Combine(git, @"mingw64\bin\curl.exe")));

            Assert.Null(RealFirewall.GitCompanions(Path.Combine(git, @"usr\bin\gpg.exe")));
            Assert.Null(RealFirewall.GitCompanions(@"C:\Tools\demo.exe"));
        }
        finally
        {
            try { Directory.Delete(Path.GetDirectoryName(git)!, recursive: true); } catch { }
        }
    }

    [Fact]
    public void UnderAGroupPolicyOverrideNoProfileIsSwitchedOff()
    {
        var policy = new FakePolicy { LocalPolicyModifyState = 1 };
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> { [1] = (0, true, false), [2] = (0, false, false), [4] = (1, true, false) };

        RealFirewall.RestoreProfiles(policy, captured);

        Assert.All(policy.FirewallEnabled.Values, Assert.True);
        Assert.Equal(1, policy.DefaultInboundAction[4]);
    }

    [Fact]
    public void TheStoreSidIsDerivedNotReadFromTheRegistry()
    {
        const string pfn = "Microsoft.WindowsCalculator_8wekyb3d8bbwe";

        Assert.True(ProcessIdentity.TryGetPackageSid(pfn, out var sid, out var userSid));
        Assert.StartsWith("S-1-15-2-", sid);
        // Only the registry mappings named a user; the derived SID holds for every user.
        Assert.Equal("", userSid);
        Assert.True(ProcessIdentity.TryGetPackageSid(pfn.ToUpperInvariant(), out var again));
        Assert.Equal(sid, again);
    }

    [Fact]
    public void TheBaselineNamesRulesOpenToAnyProgramOrToAUserFolder()
    {
        var user = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        FirewallRuleInfo Rule(string name, string? app, bool builtIn = false, bool scoped = false, bool enabled = true)
            => new(name, app, Outbound: true, Allow: true, enabled, builtIn, scoped);

        var rules = new[]
        {
            Rule("Any Program", null),                                                   // reported
            Rule("Chat App", Path.Combine(user, @"Chat\chat.exe")),                      // reported
            Rule("Chat App", Path.Combine(user, @"Chat\chat.exe")),                      // TCP + UDP -> once
            Rule("Env Updater", @"%LOCALAPPDATA%\Updater\up.exe"),                       // reported
            Rule("Installed Tool", Path.Combine(ProgramFiles, @"Tool\tool.exe")),
            Rule("Core Networking - ICMPv6-Out", null, builtIn: true),
            Rule("Store App", null, scoped: true),
            Rule("Old Chat", Path.Combine(user, @"Old\chat.exe"), enabled: false),
            Rule("GimboWall-Allow-chat~1234abcd", Path.Combine(user, @"Chat\chat.exe")),
        };

        Assert.Equal(["Any Program", "Chat App", "Env Updater"], ForeignRuleWatch.RiskyAtBaseline(rules).Select(r => r.Name));
    }
}
