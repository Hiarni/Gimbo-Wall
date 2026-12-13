using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.UI.Services;
using Change = GimboWall.UI.Services.AppInfoMonitorService.SignerChange;

namespace GimboWall.Tests;

/// <summary>Decisions of the firewall self-check and of the signer watch.</summary>
public class SelfCheckTests
{
    private static FirewallRuleInfo Rule(string name, string? app = @"C:\Tools\tool.exe", bool outbound = true, bool allow = true, bool enabled = true)
        => new(name, app, outbound, allow, enabled);

    [Fact]
    public void OnlyNewEnabledForeignOutboundAllowRulesAreReported()
    {
        var builtIn = Rule("Core Networking - DNS (UDP-Out)", @"%SystemRoot%\system32\svchost.exe");
        var builtInDisabled = Rule("Remote Assistance (TCP-Out)", enabled: false);
        var known = ForeignRuleWatch.BaselineKeys([builtIn, builtInDisabled]).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var current = new[]
        {
            builtIn,
            builtInDisabled with { Enabled = true },          // known from the baseline, even though it was off
            Rule("Sneaky Updater"),                           // new foreign allow -> reported
            Rule("Sneaky Updater"),                           // same rule twice (TCP + UDP) -> once
            Rule("GimboWall-Allow-tool~1234abcd"),            // own rule
            Rule("New But Disabled", enabled: false),
            Rule("New Inbound", outbound: false),
            Rule("New Block", allow: false),
            Rule("Any Program", app: null),                   // a rule for all programs is reported too
        };

        var found = ForeignRuleWatch.FindNew(current, known);

        Assert.Equal(["Sneaky Updater", "Any Program"], found.Select(r => r.Name));
    }

    [Fact]
    public void ReportedRulesAreNotReportedAgain()
    {
        var rule = Rule("Sneaky Updater");
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ForeignRuleWatch.Key(rule) };

        Assert.Empty(ForeignRuleWatch.FindNew([rule], known));
    }

    [Theory]
    [InlineData("Contoso Ltd", "Contoso Ltd", Change.None)]
    [InlineData(null, null, Change.None)]                      // unsigned stays unsigned
    [InlineData(null, "Contoso Ltd", Change.Remember)]         // first seen, or unsigned -> signed
    [InlineData("Contoso Ltd", "contoso ltd", Change.None)]
    [InlineData("Contoso Ltd", "Evil Corp", Change.Revoke)]
    [InlineData("Contoso Ltd", null, Change.Revoke)]           // lost its signature
    public void SignerChangeOfAnAllowedProgram(string? lastKnown, string? current, Change expected)
        => Assert.Equal(expected, AppInfoMonitorService.EvaluateSigner(lastKnown, current));

    [Fact]
    public void AnAllowWithoutSignerGetsItsBaselineAndABlockDoesNot()
    {
        var dir = Directory.CreateTempSubdirectory("GimboWall-signer-").FullName;
        try
        {
            // ping.exe is signed through the Windows catalog, so it has a readable signer.
            var allowed = Path.Combine(Environment.SystemDirectory, "ping.exe");
            var blocked = Path.Combine(Environment.SystemDirectory, "tracert.exe");
            var store = new RuleStore(Path.Combine(dir, "rules.json"));
            store.Upsert(new AppRule { AppPath = allowed, Verdict = Verdict.Allow });
            store.Upsert(new AppRule { AppPath = blocked, Verdict = Verdict.Block });

            AppInfoMonitorService.RecordMissingSigner(allowed, store);
            AppInfoMonitorService.RecordMissingSigner(blocked, store);

            Assert.True(store.TryGet(allowed, out var a));
            Assert.False(string.IsNullOrEmpty(a.LastKnownSigner));
            Assert.True(store.TryGet(blocked, out var b));
            Assert.Null(b.LastKnownSigner);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
