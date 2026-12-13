using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class PromptHintsTests
{
    private static AppRule Rule(string path, Verdict verdict, string? signer) =>
        new() { AppPath = path, Verdict = verdict, LastKnownSigner = signer };

    [Fact]
    public void SamePublisher_ListsOtherAllowedProgramsOfThatSignerOnly()
    {
        var a = Rule(@"C:\Apps\a.exe", Verdict.Allow, "Mozilla Corporation");
        var rules = new[]
        {
            a,
            Rule(@"C:\Apps\self.exe", Verdict.Allow, "Mozilla Corporation"),   // the asking program itself
            Rule(@"C:\Apps\blocked.exe", Verdict.Block, "Mozilla Corporation"),
            Rule(@"C:\Apps\other.exe", Verdict.Allow, "Someone Else"),
            Rule(@"C:\Apps\unsigned.exe", Verdict.Allow, null),
        };

        Assert.Equal(a.DisplayName, PromptHints.SamePublisherAllowed(rules, @"C:\APPS\SELF.EXE", "mozilla corporation"));
        Assert.Null(PromptHints.SamePublisherAllowed(rules, @"C:\Apps\x.exe", "Nobody"));
    }

    [Fact]
    public void SamePublisher_ShowsTwoNamesAndCountsTheRest()
    {
        var rules = Enumerable.Range(1, 5).Select(i => Rule($@"C:\Apps\app{i}.exe", Verdict.Allow, "Microsoft Windows")).ToList();
        var text = PromptHints.SamePublisherAllowed(rules, @"C:\Apps\new.exe", "Microsoft Windows")!;
        Assert.StartsWith($"{rules[0].DisplayName}, {rules[1].DisplayName} ", text);
        Assert.DoesNotContain(rules[2].DisplayName, text);
        Assert.Contains("3", text);
    }

    [Fact]
    public void OtherAppsReached_CountsDistinctOtherAllowedProgramsForThatAddress()
    {
        static ConnectionLogEntry E(string app, string ip, Verdict v) => new() { AppPath = app, RemoteAddress = ip, Verdict = v };
        var log = new[]
        {
            E(@"C:\Apps\a.exe", "1.2.3.4", Verdict.Allow),
            E(@"c:\apps\a.exe", "1.2.3.4", Verdict.Allow),     // same program, other casing
            E(@"C:\Apps\b.exe", "1.2.3.4", Verdict.Allow),
            E(@"C:\Apps\c.exe", "1.2.3.4", Verdict.Block),
            E(@"C:\Apps\d.exe", "5.6.7.8", Verdict.Allow),
            E(@"C:\Apps\self.exe", "1.2.3.4", Verdict.Allow),
        };

        Assert.Equal(2, PromptHints.OtherAppsReached(log, "1.2.3.4", @"C:\Apps\self.exe"));
        Assert.Equal(0, PromptHints.OtherAppsReached(log, "9.9.9.9", @"C:\Apps\self.exe"));
    }
}
