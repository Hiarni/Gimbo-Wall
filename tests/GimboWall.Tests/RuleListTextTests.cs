using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class RuleListTextTests : IDisposable
{
    private readonly Lang _previous = Strings.Current;
    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    public RuleListTextTests() => Strings.Current = Lang.De;

    public void Dispose() => Strings.Current = _previous;

    [Fact]
    public void LastActiveSaysNowWhileLiveAndHowLongAgoOtherwise()
    {
        Assert.Equal("Jetzt", AppRuleRow.FormatLastActive(Now.AddHours(-5), Now, live: true));
        Assert.Equal("vor 4 Min.", AppRuleRow.FormatLastActive(Now.AddMinutes(-4), Now, live: false));
        Assert.Equal("vor 2 Std.", AppRuleRow.FormatLastActive(Now.AddHours(-2.5), Now, live: false));
        Assert.Equal("–", AppRuleRow.FormatLastActive(null, Now, live: false));
    }

    [Fact]
    public void LastActiveTakesTheNewestOfSessionAndLog()
    {
        var activity = new ProcessActivityInfo(ProcessActivityLevel.Idle, 0, null, null, Now.AddHours(-3), DateTime.MinValue);

        Assert.Equal(Now.AddMinutes(-10), AppRuleRow.LastActiveUtc(activity, Now.AddMinutes(-10)));
        Assert.Equal(Now.AddHours(-3), AppRuleRow.LastActiveUtc(activity, null));
        Assert.Null(AppRuleRow.LastActiveUtc(activity with { LastActivityUtc = DateTime.MinValue }, null));
    }

    [Fact]
    public void TimedAllowNamesWhatComesAfter()
    {
        var rule = new AppRule { AppPath = @"C:\Apps\demo.exe", Verdict = Verdict.Allow, ExpiresUtc = Now };

        Assert.Equal("danach wird wieder gefragt", EditRuleDialog.AfterExpiryText(rule));
        Assert.Equal("danach: Alles blockieren", EditRuleDialog.AfterExpiryText(rule with { PreviousInboundVerdict = Verdict.Block, PreviousOutboundVerdict = Verdict.Block }));
        Assert.Equal("danach: Nur ausgehend", EditRuleDialog.AfterExpiryText(rule with { PreviousInboundVerdict = Verdict.Block, PreviousOutboundVerdict = Verdict.Allow }));
    }
}
