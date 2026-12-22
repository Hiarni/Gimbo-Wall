using GimboWall.Common.Models;
using GimboWall.Service.Engine;

namespace GimboWall.Tests;

public class EnableSnapshotTests
{
    private static AppRule Rule(string path, Verdict verdict) =>
        new() { AppPath = path, Verdict = verdict, InboundVerdict = verdict, OutboundVerdict = verdict };

    /// <summary>Removing a program's rules before its saved rule goes in cut it off for seconds at every handover.</summary>
    [Fact]
    public void ALeftoverOneTimeAllowOfAProgramWithASavedRuleIsNotRemovedFirst()
    {
        var leftovers = new Dictionary<string, string> { [@"C:\A\a.exe"] = "", [@"c:\b\B.EXE"] = "", [@"C:\C\c.exe"] = "" };
        var laid = new[] { Rule(@"C:\B\b.exe", Verdict.Allow), Rule(@"C:\D\d.exe", Verdict.Block) };

        Assert.Equal([@"C:\A\a.exe", @"C:\C\c.exe"], FirewallService.LeftoversToClear(leftovers, laid).Select(l => l.Path));
        // Under the killswitch no allow is laid: its one-time allow must go.
        Assert.Equal(leftovers.Keys, FirewallService.LeftoversToClear(leftovers, []).Select(l => l.Path));
    }

    /// <summary>A leftover of a Store app whose package has a saved rule (a sibling's) leaves the package rules: removing them
    /// dropped the sibling's package block. A package nobody lays loses its rules.</summary>
    [Fact]
    public void ALeftoverKeepsThePackageRulesOfAPackageWithASavedRule()
    {
        var leftovers = new Dictionary<string, string>
        {
            [@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe"] = "Contoso.App_8wekyb3d8bbwe",
            [@"D:\WindowsApps\Fabrikam.Tool_2.0.0.0_x64__8wekyb3d8bbwe\Tool.exe"] = "Fabrikam.Tool_8wekyb3d8bbwe",
        };
        var laid = new[] { Rule(@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\Helper.exe", Verdict.Block) with { PackageFamilyName = "contoso.app_8wekyb3d8bbwe" } };

        Assert.Equal(
            [(@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe", null), (@"D:\WindowsApps\Fabrikam.Tool_2.0.0.0_x64__8wekyb3d8bbwe\Tool.exe", "Fabrikam.Tool_8wekyb3d8bbwe")],
            FirewallService.LeftoversToClear(leftovers, laid).ToList<(string, string?)>());
    }

    /// <summary>A restore ends the one-time allows of programs with a rule before or after it, and those a rule covers by its
    /// package or version folder; any other runs on and its end removes it with the package name it keeps.</summary>
    [Fact]
    public void ARestoreEndsOnlyTheOneTimeAllowsARuleTakesOver()
    {
        List<(string Key, string? Pfn)> sessions = [(@"c:\free.exe", null), (@"c:\ruled.exe", "Ruled_x"), (@"c:\webview\131\w.exe", null)];
        var ruled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\Ruled.exe" };

        Assert.Equal([(@"c:\ruled.exe", "Ruled_x")], FirewallService.SessionsEndedByReplace(sessions, ruled, _ => false));
        Assert.Equal([(@"c:\ruled.exe", "Ruled_x"), (@"c:\webview\131\w.exe", null)],
            FirewallService.SessionsEndedByReplace(sessions, ruled, k => k.Contains("webview")));
    }

    /// <summary>A Store app on another drive has no package name in its path: the list keeps the one the process gave, or the
    /// next enable leaves its package allow behind and "once" becomes "always".</summary>
    [Fact]
    public void TheListOfOneTimeAllowsKeepsThePackageName()
    {
        var leftovers = FirewallService.ParseOnceAllowList(
        [
            @"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe",
            @"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe" + "\tContoso.App_8wekyb3d8bbwe",
            @"d:\windowsapps\contoso.app_1.0.0.0_x64__8wekyb3d8bbwe\APP.exe",
            @"C:\Tools\tool.exe",
            "",
        ]);

        Assert.Equal(2, leftovers.Count);
        Assert.Equal("Contoso.App_8wekyb3d8bbwe", leftovers[@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe"]);
        Assert.Equal("", leftovers[@"C:\Tools\tool.exe"]);
    }

    /// <summary>Two programs of one SystemApps package share its package rule: ending one's allow must not take it from
    /// the other, but a sibling that only blocks must not keep it either.</summary>
    [Fact]
    public void ASystemAppsPackageAllowStaysOnlyWhileAnotherOfItsProgramsAllowsThatDirection()
    {
        var systemApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps");
        const string family = "MicrosoftWindows.Client.CBS_cw5n1h2txyewy";
        var searchHost = Path.Combine(systemApps, family, "SearchHost.exe");
        var textInput = Path.Combine(systemApps, family, "TextInputHost.exe");
        var allowed = Rule(textInput, Verdict.Allow);
        var outboundOnly = new AppRule { AppPath = textInput, Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };

        Assert.True(FirewallService.OtherAllowsPackage(searchHost, null, inbound: false, [allowed]));
        Assert.False(FirewallService.OtherAllowsPackage(searchHost, null, inbound: false, [Rule(textInput, Verdict.Block)]));
        Assert.True(FirewallService.OtherAllowsPackage(searchHost, null, inbound: false, [outboundOnly]));
        Assert.False(FirewallService.OtherAllowsPackage(searchHost, null, inbound: true, [outboundOnly]));
        Assert.False(FirewallService.OtherAllowsPackage(searchHost, null, inbound: false, [Rule(@"C:\A\a.exe", Verdict.Allow)]));
        Assert.False(FirewallService.OtherAllowsPackage(searchHost, null, inbound: false, []));
        Assert.False(FirewallService.OtherAllowsPackage(@"C:\A\a.exe", null, inbound: false, [allowed]));
    }

    /// <summary>A Store app on another drive has no family name in its path: deleting one of its two programs' rules
    /// took the package rule from the other.</summary>
    [Fact]
    public void AStoreAppPackageRuleStaysByItsSavedFamilyName()
    {
        const string family = "Contoso.App_8wekyb3d8bbwe";
        var other = Rule(@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\Helper.exe", Verdict.Allow) with { PackageFamilyName = family };

        Assert.True(FirewallService.OtherAllowsPackage(@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe", family, inbound: false, [other]));
        Assert.False(FirewallService.OtherAllowsPackage(@"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe", family, inbound: false,
            [Rule(@"D:\Other\x.exe", Verdict.Allow) with { PackageFamilyName = "Fabrikam.Other_8wekyb3d8bbwe" }]));
    }

    /// <summary>A prompt for the touch keyboard laid a package block that cut Search, which shares its package.</summary>
    [Fact]
    public void OnlyASystemAppsProgramLeavesItsPackageUnblocked()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        Assert.True(GimboWall.Service.Wfp.RealFirewall.SharesPackageRule(Path.Combine(windows, "SystemApps", "MicrosoftWindows.Client.CBS_cw5n1h2txyewy", "TextInputHost.exe")));
        Assert.False(GimboWall.Service.Wfp.RealFirewall.SharesPackageRule(Path.Combine(programFiles, "WindowsApps", "Microsoft.App_1.0.0.0_x64__8wekyb3d8bbwe", "App.exe")));
        Assert.False(GimboWall.Service.Wfp.RealFirewall.SharesPackageRule(@"C:\Tools\app.exe"));
    }

    /// <summary>"Allow once" inbound for a program allowed outbound only opened inbound; its end must close it again.</summary>
    [Fact]
    public void TheSavedRuleIsLaidAgainWhenAOneTimeAllowEnds()
    {
        var outboundOnly = new AppRule { AppPath = @"C:\A\a.exe", Verdict = Verdict.Allow, Direction = Direction.Outbound, OutboundVerdict = Verdict.Allow };
        var blocked = Rule(@"C:\B\b.exe", Verdict.Block);

        Assert.Equal((Verdict.Block, Verdict.Allow), FirewallService.SavedRuleAfterOnceAllow(outboundOnly, FirewallMode.Ask));
        Assert.Equal((Verdict.Block, Verdict.Block), FirewallService.SavedRuleAfterOnceAllow(blocked, FirewallMode.Killswitch));
        // The killswitch lays no allows: the rule's Windows rules go instead.
        Assert.Null(FirewallService.SavedRuleAfterOnceAllow(outboundOnly, FirewallMode.Killswitch));
    }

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

    [Fact]
    public void AChangeWhileARuleWentInIsLaidRightAfterIt()
    {
        var applied = Rule(@"C:\A\a.exe", Verdict.Allow);
        var now = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase) { [applied.AppPath] = applied };
        bool TryGet(string path, out AppRule rule) => now.TryGetValue(path, out rule!);

        Assert.Equal(FirewallService.RecheckResult.Keep, FirewallService.Recheck(applied, TryGet, killswitch: false, out _));

        now[applied.AppPath] = Rule(applied.AppPath, Verdict.Block);
        Assert.Equal(FirewallService.RecheckResult.Apply, FirewallService.Recheck(applied, TryGet, killswitch: false, out var later));
        Assert.Equal(Verdict.Block, later!.EffectiveOutboundVerdict);

        // A block turned into an allow: under the killswitch the block stays.
        var block = Rule(@"C:\B\b.exe", Verdict.Block);
        now[block.AppPath] = Rule(block.AppPath, Verdict.Allow);
        Assert.Equal(FirewallService.RecheckResult.Keep, FirewallService.Recheck(block, TryGet, killswitch: true, out _));
        Assert.Equal(FirewallService.RecheckResult.Apply, FirewallService.Recheck(block, TryGet, killswitch: false, out _));

        now.Remove(applied.AppPath);
        Assert.Equal(FirewallService.RecheckResult.Remove, FirewallService.Recheck(applied, TryGet, killswitch: false, out _));
    }

    /// <summary>A Store app's rule removed while it went in: the lookup fell back to another program of its package, and the
    /// removed allow stayed in Windows.</summary>
    [Fact]
    public void ARuleRemovedMeanwhileIsNotKeptForASiblingOfItsPackage()
    {
        var applied = Rule(@"C:\Program Files\WindowsApps\Pkg_1.0_x64__abc\p.exe", Verdict.Allow);
        var sibling = Rule(@"C:\Program Files\WindowsApps\Pkg_1.0_x64__abc\s.exe", Verdict.Block);
        bool TryGet(string path, out AppRule rule) { rule = sibling; return true; }

        Assert.Equal(FirewallService.RecheckResult.Remove, FirewallService.Recheck(applied, TryGet, killswitch: false, out _));
    }
}
