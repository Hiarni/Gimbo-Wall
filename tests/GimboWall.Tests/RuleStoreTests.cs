using GimboWall.Common.Models;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

public class RuleStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public RuleStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "rules.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void ReplaceAll_SkipsAnUnusablePath_AndKeepsTheOthers()
    {
        var store = new RuleStore(_path);
        store.ReplaceAll([new AppRule { AppPath = @"C:\Apps\Good.exe" }, new AppRule { AppPath = "C:\\Bad\0.exe" }]);

        Assert.True(store.TryGet(@"C:\Apps\Good.exe", out _));
        Assert.Single(store.All);
    }

    [Fact]
    public void AnUnknownPathHasNoRule()
    {
        var store = new RuleStore(_path);
        Assert.False(store.TryGet(@"C:\Apps\Unknown.exe", out _));
    }

    [Fact]
    public void ARuleIsFoundByItsExactPath()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe", Verdict = Verdict.Allow });

        Assert.True(store.TryGet(@"C:\Apps\Demo.exe", out var rule));
        Assert.Equal(Verdict.Allow, rule.Verdict);
    }

    [Fact]
    public void ThePathIsMatchedCaseInsensitively()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe", Verdict = Verdict.Allow });

        Assert.True(store.TryGet(@"C:\APPS\demo.EXE", out var rule));
        Assert.Equal(Verdict.Allow, rule.Verdict);
    }

    [Fact]
    public void AStoreAppIsFoundByItsPackageFamilyName()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule
        {
            AppPath = @"C:\Program Files\WindowsApps\Demo_1.0_x64__publisher\Demo.exe",
            Verdict = Verdict.Allow,
            PackageFamilyName = "Demo_publisher",
        });

        // A different version of the same package resolves to the same rule.
        Assert.True(store.TryGet(@"C:\Program Files\WindowsApps\Demo_2.0_x64__publisher\Demo.exe", out var rule));
        Assert.Equal(Verdict.Allow, rule.Verdict);
    }

    [Fact]
    public void AWebView2RuleSurvivesARuntimeUpdate()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule
        {
            AppPath = @"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\120.0.1.2\msedgewebview2.exe",
            Verdict = Verdict.Allow,
        });

        Assert.True(store.TryGet(@"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\121.0.2.3\msedgewebview2.exe", out var rule));
        Assert.Equal(Verdict.Allow, rule.Verdict);
    }

    [Fact]
    public void ADefenderRuleSurvivesAPlatformUpdate()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule
        {
            AppPath = @"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.24010.2-0\MsMpEng.exe",
            Verdict = Verdict.Allow,
        });

        Assert.True(store.TryGet(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.24011.3-0\MsMpEng.exe", out var rule));
        Assert.Equal(Verdict.Allow, rule.Verdict);
    }

    [Fact]
    public void AFakeDefenderFolderDoesNotInheritTheDefenderRule()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var store = new RuleStore(_path);
        store.Upsert(new AppRule
        {
            AppPath = Path.Combine(programData, @"Microsoft\Windows Defender\Platform\4.18.24010.2-0\MsMpEng.exe"),
            Verdict = Verdict.Allow,
        });

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.False(store.TryGet(Path.Combine(localAppData, @"Windows Defender\MsMpEng.exe"), out _));
        Assert.False(store.TryGet(Path.Combine(localAppData, @"Microsoft\Windows Defender\Platform\1.0\MsMpEng.exe"), out _));
        Assert.False(store.TryGet(Path.Combine(programData, @"Microsoft\Windows Defender\Platform\..\..\..\Evil\MsMpEng.exe"), out _));
        Assert.True(store.TryGet(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MsMpEng.exe"), out _));
    }

    [Fact]
    public void AFakeWindowsAppsFolderDoesNotInheritAStoreAppRule()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule
        {
            AppPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsApps\Demo_1.0.0.0_x64__publisher\Demo.exe"),
            Verdict = Verdict.Allow,
            PackageFamilyName = "Demo_publisher",
        });

        Assert.False(store.TryGet(@"C:\Users\Demo\AppData\Local\Temp\WindowsApps\Demo_1.0.0.0_x64__publisher\x.exe", out _));
    }

    [Fact]
    public void OnlyTheSystemSmartScreenSharesItsRule()
    {
        var system = Path.Combine(Environment.SystemDirectory, "smartscreen.exe");
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = system, Verdict = Verdict.Allow });

        Assert.True(store.TryGet(system, out _));
        Assert.False(store.TryGet(@"C:\Users\Demo\AppData\Local\Temp\smartscreen.exe", out _));
    }

    [Fact]
    public void UpdatingMetadataKeepsTheCurrentVerdict()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe", Verdict = Verdict.Allow });
        Assert.True(store.TryGet(@"C:\Apps\Demo.exe", out var stale));

        // The user blocks the program while the metadata update still holds the old copy.
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe", Verdict = Verdict.Block });
        store.UpdateMetadata(stale with { LastKnownVersion = "2.0", Verdict = Verdict.Allow });

        Assert.True(store.TryGet(@"C:\Apps\Demo.exe", out var rule));
        Assert.Equal(Verdict.Block, rule.Verdict);
        Assert.Equal("2.0", rule.LastKnownVersion);
    }

    [Fact]
    public void UpdatingMetadataDoesNotBringBackARemovedRule()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Gone.exe", Verdict = Verdict.Allow });
        Assert.True(store.TryGet(@"C:\Apps\Gone.exe", out var stale));
        store.Remove(@"C:\Apps\Gone.exe");

        store.UpdateMetadata(stale with { LastKnownVersion = "2.0" });

        Assert.False(store.TryGet(@"C:\Apps\Gone.exe", out _));
    }

    [Fact]
    public void ConcurrentChangesAreAllPersisted()
    {
        var store = new RuleStore(_path);
        Parallel.For(0, 50, i => store.Upsert(new AppRule { AppPath = $@"C:\Apps\App{i}.exe", Verdict = Verdict.Allow }));

        var reloaded = new RuleStore(_path);
        Assert.Equal(50, reloaded.All.Count);
    }

    [Fact]
    public void RulesArePersistedAndReloaded()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Persisted.exe", Verdict = Verdict.Block });

        var reloaded = new RuleStore(_path);
        Assert.True(reloaded.TryGet(@"C:\Apps\Persisted.exe", out var rule));
        Assert.Equal(Verdict.Block, rule.Verdict);
    }

    [Fact]
    public void RemovedRulesAreNoLongerFound()
    {
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Gone.exe", Verdict = Verdict.Block });
        store.Remove(@"C:\Apps\Gone.exe");

        Assert.False(store.TryGet(@"C:\Apps\Gone.exe", out _));
    }

    [Fact]
    public void ABrokenRulesFileIsKeptBeforeItIsOverwritten()
    {
        File.WriteAllText(_path, "[{\"AppPath\": broken");

        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\New.exe", Verdict = Verdict.Allow });

        var copy = Assert.Single(Directory.GetFiles(_dir, "rules.json.corrupt-*"));
        Assert.Equal("[{\"AppPath\": broken", File.ReadAllText(copy));
    }

    [Fact]
    public void ReloadIfChangedPicksUpAFileWrittenByAnotherHost()
    {
        var store = new RuleStore(_path);
        Assert.False(store.ReloadIfChanged());

        File.WriteAllText(_path, "[{\"AppPath\":\"C:\\\\Apps\\\\Other.exe\",\"Verdict\":1}]");
        File.SetLastWriteTimeUtc(_path, DateTime.UtcNow.AddSeconds(1));

        Assert.True(store.ReloadIfChanged());
        Assert.True(store.TryGet(@"C:\Apps\Other.exe", out var rule));
        Assert.Equal(Verdict.Block, rule.Verdict);
    }

    [Fact]
    public void ARuleFromAnOlderFileWithoutExpiryNeverExpires()
    {
        File.WriteAllText(_path, "[{\"AppPath\":\"C:\\\\Apps\\\\Old.exe\",\"Verdict\":0}]");

        var store = new RuleStore(_path);

        Assert.True(store.TryGet(@"C:\Apps\Old.exe", out var rule));
        Assert.Null(rule.ExpiresUtc);
        Assert.False(rule.IsExpired(DateTime.MaxValue));
    }

    [Fact]
    public void OnlyTheRunOutTimeLimitedRuleIsExpiredAfterReload()
    {
        var now = DateTime.UtcNow;
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Done.exe", Verdict = Verdict.Allow, ExpiresUtc = now.AddMinutes(-1) });
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Running.exe", Verdict = Verdict.Allow, ExpiresUtc = now.AddMinutes(14) });
        store.Upsert(new AppRule { AppPath = @"C:\Apps\Forever.exe", Verdict = Verdict.Allow });

        var expired = new RuleStore(_path).All.Where(r => r.IsExpired(now)).Select(r => r.AppPath).ToList();

        Assert.Equal([@"C:\Apps\Done.exe"], expired);
    }

    /// <summary>One entry with an empty path stopped the load halfway: the rules after it were missing, and the next save
    /// wrote the partial list over the file.</summary>
    [Fact]
    public void AnUnusableEntryDoesNotCostTheRulesAfterIt()
    {
        const string Json = "[{\"AppPath\":\"C:\\\\Apps\\\\A.exe\"},{\"AppPath\":\"\"},null,{\"AppPath\":\"C:\\\\Apps\\\\B.exe\"}]";
        File.WriteAllText(_path, Json);

        var store = new RuleStore(_path);
        Assert.Equal(2, store.All.Count);
        store.Upsert(new AppRule { AppPath = @"C:\Apps\C.exe" });
        Assert.Equal(3, new RuleStore(_path).All.Count);

        // The service picks up the app's file the same way.
        File.WriteAllText(_path, Json);
        File.SetLastWriteTimeUtc(_path, DateTime.UtcNow.AddMinutes(1));
        Assert.True(store.ReloadIfChanged());
        Assert.Equal(2, store.All.Count);
    }

    /// <summary>The service withdrew an allow (signer check); the app, holding its old copy, saved any other change and
    /// brought the allow back.</summary>
    [Fact]
    public void AWriteTakesInWhatTheOtherProcessWroteFirst()
    {
        var app = new RuleStore(_path);
        app.Upsert(new AppRule { AppPath = @"C:\Apps\Swapped.exe", Verdict = Verdict.Allow });
        var service = new RuleStore(_path);

        service.Remove(@"C:\Apps\Swapped.exe");
        File.SetLastWriteTimeUtc(_path, DateTime.UtcNow.AddMinutes(1));
        app.Upsert(new AppRule { AppPath = @"C:\Apps\Other.exe" });

        var saved = new RuleStore(_path).All.Select(r => r.AppPath).ToList();
        Assert.Equal([@"C:\Apps\Other.exe"], saved);

        // Taken in by that write, the change is still reported once: the owner lays the rules on it.
        service.Upsert(new AppRule { AppPath = @"C:\Apps\Third.exe" });
        File.SetLastWriteTimeUtc(_path, DateTime.UtcNow.AddMinutes(2));
        app.Upsert(new AppRule { AppPath = @"C:\Apps\Fourth.exe" });
        Assert.True(app.ReloadIfChanged());
        Assert.False(app.ReloadIfChanged());
    }

    /// <summary>Held by a scanner at start, rules.json gave an empty list, and the first new rule was saved over all the others.</summary>
    [Fact]
    public void ARulesFileHeldAtStartIsNotOverwritten()
    {
        new RuleStore(_path).Upsert(new AppRule { AppPath = @"C:\Apps\Kept.exe", Verdict = Verdict.Allow });
        RuleStore store;
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = new RuleStore(_path);
            Assert.True(store.LoadFailed);
            Assert.False(store.Upsert(new AppRule { AppPath = @"C:\Apps\New.exe" }));
        }
        Assert.Single(new RuleStore(_path).All);

        // Readable again: the next write takes the file in first and keeps both.
        Assert.True(store.Upsert(new AppRule { AppPath = @"C:\Apps\New.exe" }));
        Assert.False(store.LoadFailed);
        Assert.Equal(2, new RuleStore(_path).All.Count);
    }

    /// <summary>A block given while rules.json was held at start was dropped by the reload once the file opened, and its Windows rule with it.</summary>
    [Fact]
    public void ADecisionWhileTheFileWasHeldSurvivesTheReload()
    {
        new RuleStore(_path).Upsert(new AppRule { AppPath = @"C:\Apps\Kept.exe", Verdict = Verdict.Allow });
        RuleStore store;
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = new RuleStore(_path);
            Assert.False(store.Upsert(new AppRule { AppPath = @"C:\Apps\Kept.exe", Verdict = Verdict.Block }));
            Assert.False(store.Upsert(new AppRule { AppPath = @"C:\Apps\New.exe", Verdict = Verdict.Block }));
        }

        Assert.True(store.ReloadIfChanged());

        Assert.True(store.TryGet(@"C:\Apps\New.exe", out var mine));
        Assert.Equal(Verdict.Block, mine.Verdict);
        Assert.True(store.TryGet(@"C:\Apps\Kept.exe", out var newer));
        Assert.Equal(Verdict.Block, newer.Verdict);
        var saved = new RuleStore(_path);
        Assert.Equal(2, saved.All.Count);
        Assert.True(saved.TryGet(@"C:\Apps\Kept.exe", out var onDisk));
        Assert.Equal(Verdict.Block, onDisk.Verdict);
    }

    /// <summary>Held at start and broken once it opened: every save failed for the session, and the broken file stayed.</summary>
    [Fact]
    public void AFileHeldAtStartAndBrokenAfterIsReplacedByTheNextSave()
    {
        new RuleStore(_path).Upsert(new AppRule { AppPath = @"C:\Apps\Kept.exe" });
        RuleStore store;
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
            store = new RuleStore(_path);
        File.WriteAllText(_path, "{ broken");

        store.ReloadIfChanged();

        Assert.False(store.LoadFailed);
        Assert.True(store.Upsert(new AppRule { AppPath = @"C:\Apps\New.exe" }));
    }

    /// <summary>Removing several rules wrote back the app's whole copy: an allow the service had withdrawn meanwhile returned.</summary>
    [Fact]
    public void RemovingSeveralRulesKeepsWhatTheOtherProcessChanged()
    {
        var app = new RuleStore(_path);
        app.Upsert(new AppRule { AppPath = @"C:\Apps\Withdrawn.exe", Verdict = Verdict.Allow });
        app.Upsert(new AppRule { AppPath = @"C:\Apps\Gone.exe" });
        var service = new RuleStore(_path);

        service.Upsert(new AppRule { AppPath = @"C:\Apps\Withdrawn.exe", Verdict = Verdict.Block });
        File.SetLastWriteTimeUtc(_path, DateTime.UtcNow.AddMinutes(1));
        app.RemoveWhere(r => r.AppPath.EndsWith("Gone.exe"));

        var saved = new RuleStore(_path);
        Assert.False(saved.TryGet(@"C:\Apps\Gone.exe", out _));
        Assert.True(saved.TryGet(@"C:\Apps\Withdrawn.exe", out var kept));
        Assert.Equal(Verdict.Block, kept.Verdict);
    }

    private static readonly string Apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");

    /// <summary>After a Store update the allow was laid on 2.0 while the rule kept 1.0: blocking from the list reached only 1.0.</summary>
    [Fact]
    public void AnUpdatedStoreAppTakesItsRuleAlong()
    {
        var old = Path.Combine(Apps, @"Pub.App_1.0.0.0_x64__abc123\app.exe");
        var now = Path.Combine(Apps, @"Pub.App_2.0.0.0_x64__abc123\app.exe");
        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = old, Verdict = Verdict.Allow, PackageFamilyName = "Pub.App_abc123" });

        Assert.True(GimboWall.Service.Engine.FirewallService.IsSameFileOfNewerVersion(old, now));
        Assert.Equal(now, store.MoveTo(old, now)!.AppPath);

        var reloaded = new RuleStore(_path);
        Assert.Equal(now, Assert.Single(reloaded.All).AppPath);
        Assert.Equal(Verdict.Allow, reloaded.All.Single().Verdict);
    }

    [Fact]
    public void AnotherProgramOfThePackageKeepsItsOwnRule()
    {
        var helper = Path.Combine(Apps, @"Pub.App_1.0.0.0_x64__abc123\helper.exe");
        var app = Path.Combine(Apps, @"Pub.App_2.0.0.0_x64__abc123\app.exe");
        Assert.False(GimboWall.Service.Engine.FirewallService.IsSameFileOfNewerVersion(helper, app));
        Assert.False(GimboWall.Service.Engine.FirewallService.IsSameFileOfNewerVersion(app, app));

        var store = new RuleStore(_path);
        store.Upsert(new AppRule { AppPath = helper });
        store.Upsert(new AppRule { AppPath = app });
        Assert.Null(store.MoveTo(helper, app));
    }
}
