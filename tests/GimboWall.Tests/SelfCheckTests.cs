using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.UI.Services;
using Change = GimboWall.Service.Engine.SignerCheck.Change;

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

    [Fact]
    public void DefenderAndSmartScreenAreNeverHeld()
    {
        Assert.True(GimboWall.Service.Wfp.RealFirewall.HasCoreAllow(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.25000.1-0\MsMpEng.exe"));
        Assert.True(GimboWall.Service.Wfp.RealFirewall.HasCoreAllow(Path.Combine(Environment.SystemDirectory, "smartscreen.exe")));
        Assert.False(GimboWall.Service.Wfp.RealFirewall.HasCoreAllow(@"C:\Users\Public\smartscreen.exe"));   // a copy elsewhere is a normal program
        Assert.False(GimboWall.Service.Wfp.RealFirewall.HasCoreAllow(null));
    }

    [Fact]
    public void StoreAppRulesStayTheSameRuleAfterAnUpdate()
    {
        var before = Rule("Chat App", @"C:\Program Files\WindowsApps\Contoso.Chat_19.39161.4.0_x64__pzs8sxrjxfjjc\app\Chat.exe");
        var after = Rule("Chat App", @"C:\Program Files\WindowsApps\Contoso.Chat_19.40002.1.0_x64__pzs8sxrjxfjjc\app\Chat.exe");
        var terminal = Rule("@{Microsoft.WindowsTerminal_1.25.3521.0_x64__8wekyb3d8bbwe?ms-resource://Microsoft.WindowsTerminal/Resources/AppStoreName}", app: null);
        var terminalNew = terminal with { Name = terminal.Name.Replace("1.25.3521.0", "1.26.100.0") };
        var otherPublisher = Rule("Chat App", @"C:\Program Files\WindowsApps\Contoso.Chat_19.40002.1.0_x64__aaaaaaaaaaaaa\app\Chat.exe");
        var plainVersionFolder = Rule("Tool", @"C:\Tools\tool_1.2.3.4\tool.exe");

        var known = ForeignRuleWatch.BaselineKeys([before, terminal]).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Empty(ForeignRuleWatch.FindNew([after, terminalNew], known));
        Assert.Single(ForeignRuleWatch.FindNew([otherPublisher], known));     // another publisher is another app
        Assert.Equal(@"C:\Tools\tool_1.2.3.4\tool.exe", ForeignRuleWatch.Normalize(plainVersionFolder.AppPath)); // only package names
        // Older lists kept the version: they still match.
        Assert.Equal(ForeignRuleWatch.Key(after), ForeignRuleWatch.Normalize($"{before.Name}|{before.AppPath}|out"));
    }

    [Fact]
    public void RulesTheUserSwitchedOffAreSwitchedOffAgainWhenTheyComeBack()
    {
        var rule = Rule("Chat App", @"C:\Program Files\WindowsApps\Contoso.Chat_19.39161.4.0_x64__pzs8sxrjxfjjc\app\Chat.exe");
        var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ForeignRuleWatch.Key(rule) };
        var updated = rule with { AppPath = rule.AppPath!.Replace("19.39161.4.0", "19.40002.1.0") };

        var again = ForeignRuleWatch.KeptOff([updated, updated, rule with { Enabled = false }, Rule("Other")], disabled);

        Assert.Equal([updated.AppPath], again.Select(r => r.AppPath));
    }

    [Fact]
    public void ResetKeepsLanguageModeAndWindowsServicesAndChangesNothingElseOfProtection()
    {
        var current = new GimboWall.Common.Settings.AppSettings
        {
            Language = GimboWall.Common.I18n.Lang.De, FirewallMode = FirewallMode.Killswitch,
            AllowWindowsUpdate = false, AllowMicrosoftAccount = false, UiScale = 1.4, PlaySoundOnPrompt = false,
            BackupDirectory = @"D:\Sicherungen", RunAtStartup = false, BackupRetentionCount = 7,
        };
        var defaults = GimboWall.Common.Settings.AppSettings.DefaultsKeeping(current);
        var applied = new GimboWall.Common.Settings.AppSettings
        {
            Language = current.Language, FirewallMode = current.FirewallMode, AllowWindowsUpdate = false, AllowMicrosoftAccount = false,
            UiScale = 1.4, PlaySoundOnPrompt = false, BackupDirectory = current.BackupDirectory, RunAtStartup = false, BackupRetentionCount = 7,
        };
        applied.ApplyRestoredPreferences(defaults);

        Assert.Equal(GimboWall.Common.I18n.Lang.De, applied.Language);
        Assert.Equal(FirewallMode.Killswitch, applied.FirewallMode);
        Assert.False(applied.AllowWindowsUpdate);
        Assert.False(applied.AllowMicrosoftAccount);
        Assert.Equal(@"D:\Sicherungen", applied.BackupDirectory);
        Assert.Equal(7, applied.BackupRetentionCount);       // fewer would delete backups
        Assert.Equal(1.0, applied.UiScale);          // back to default
        Assert.True(applied.PlaySoundOnPrompt);
        Assert.True(applied.RunAtStartup);           // the default is on
    }

    [Theory]
    [InlineData("@{Microsoft.WindowsTerminal_1.25.3521.0_x64__8wekyb3d8bbwe?ms-resource://Microsoft.WindowsTerminal/Resources/AppStoreName}", "Microsoft.WindowsTerminal")]
    [InlineData("Chat App", "Chat App")]
    [InlineData(null, "")]
    public void StoreRuleNamesAreShownAsPackageName(string? name, string expected)
        => Assert.Equal(expected, GimboWall.UI.Dialogs.NotificationItemVm.RuleLabel(name));

    /// <summary>Windows ties a Store app's own rule to its package, which its interface does not show: it was reported as open to all programs.</summary>
    [Theory]
    [InlineData(null, "@{Pub.App_1.0.0.0_x64__8wekyb3d8bbwe?ms-resource://Pub.App/Name}", "NotifStoreApp")]
    [InlineData(null, "Open to all", "NotifAnyProgram")]
    public void AStoreRuleIsNotReportedAsOpenToAllPrograms(string? path, string name, string key)
        => Assert.Equal(GimboWall.Common.I18n.Strings.T(key), GimboWall.UI.Dialogs.NotificationItemVm.RuleTarget(path, name));

    [Theory]
    [InlineData("Contoso Ltd", "Contoso Ltd", Change.None)]
    [InlineData(null, null, Change.None)]                      // unsigned stays unsigned
    [InlineData(null, "Contoso Ltd", Change.Remember)]         // first seen, or unsigned -> signed
    [InlineData("Contoso Ltd", "contoso ltd", Change.None)]
    [InlineData("Contoso Ltd", "Evil Corp", Change.Revoke)]
    [InlineData("Contoso Ltd", null, Change.Revoke)]           // lost its signature
    public void SignerChangeOfAnAllowedProgram(string? lastKnown, string? current, Change expected)
        => Assert.Equal(expected, GimboWall.Service.Engine.SignerCheck.Evaluate(lastKnown, current));

}
