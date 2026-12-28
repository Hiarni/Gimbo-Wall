using System.Text;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>
/// The connection log keeps 30 days at most 20 MB, and every line says what decided it.
/// The engine is never enabled here, so no firewall rule is touched.
/// </summary>
[Collection("ConnectionLog")]
public class BlockedLogTests : IDisposable
{
    private const string App = @"C:\Apps\Demo.exe";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    private readonly string _path;
    private readonly FirewallService _svc;

    public BlockedLogTests()
    {
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "blocked.log");
        BlockedLog.PathOverride = _path;
        ConnectionLogReader.Reset();
        _svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
    }

    public void Dispose()
    {
        BlockedLog.PathOverride = null;
        ConnectionLogReader.Reset();
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    private static ConnectionEvent Event(string remote = "93.184.216.34", Direction direction = Direction.Outbound) => new()
    {
        AppPath = App,
        RemoteAddress = remote,
        RemotePort = 443,
        LocalPort = 50123,
        Protocol = "TCP",
        Direction = direction,
        ProcessId = 1234,
    };

    private ConnectionLogEntry LastEntry() => ConnectionLogReader.Refresh()[^1];

    [Fact]
    public void TheLineEndsWithProtocolLocalPortAndDecision()
    {
        var line = BlockedLog.FormatLine(new DateTime(2026, 12, 1, 9, 5, 0), Event(), Verdict.Block, LogDecision.Rule);

        Assert.Equal(@"2026-12-01 09:05:00 | Block | Outbound | C:\Apps\Demo.exe | 93.184.216.34:443 | PID 1234 | TCP | L50123 | Rule", line);
    }

    [Fact]
    public void IPv6IsWrittenInBracketsAndReadBack()
    {
        BlockedLog.Append(Event("2001:db8::1"), Verdict.Allow, LogDecision.Prompt);

        var entry = LastEntry();
        Assert.Equal("[2001:db8::1]:443", entry.RemoteEndpoint);
        Assert.Equal("2001:db8::1", entry.RemoteAddress);
        Assert.Equal(443, entry.RemotePort);
        Assert.Equal("TCP", entry.Protocol);
        Assert.Equal(50123, entry.LocalPort);
        Assert.Equal(LogDecision.Prompt, entry.Decision);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(30, 30, false)]  // running or asleep for a month
    [InlineData(1, 0, false)]    // another time zone
    [InlineData(365, 1, true)]
    [InlineData(-400, 1, false)] // set back: nothing looks old
    public void AClockFarAheadIsToldFromTimePassing(int daysOnTheClock, int daysOfUptime, bool ahead)
    {
        var start = new DateTime(2026, 12, 1, 9, 0, 0);
        var since = -1L;
        Assert.Equal(ahead, GimboWall.Common.ClockGuard.IsFarAhead(start.AddDays(daysOnTheClock), start, (long)TimeSpan.FromDays(daysOfUptime).TotalMilliseconds, ref since));
    }

    [Fact]
    public void AClockBehindAtTheStartIsBelievedADayAfterItWasSetRight()
    {
        var (start, since) = (new DateTime(2000, 1, 1), -1L);
        bool Ahead(double days, int years = 26) =>
            GimboWall.Common.ClockGuard.IsFarAhead(start.AddYears(years).AddDays(days), start, (long)TimeSpan.FromDays(days).TotalMilliseconds, ref since);
        Assert.False(Ahead(0, years: 0));
        Assert.True(Ahead(0.1));
        Assert.True(Ahead(1));
        Assert.False(Ahead(1.2));
        Assert.False(Ahead(2, years: 0)); // back and ahead again: a new day of doubt
        Assert.True(Ahead(3));
    }

    [Fact]
    public void WithoutACutoffOnlyTheSizeTrims()
    {
        var data = Lines(new DateTime(2020, 1, 1), new DateTime(2020, 1, 2), new DateTime(2020, 1, 3));
        Assert.Equal(0, BlockedLog.TrimStart(data, DateTime.MinValue, long.MaxValue));
        Assert.Equal(data.Length / 3, BlockedLog.TrimStart(data, DateTime.MinValue, data.Length * 2 / 3));
    }

    private static byte[] Lines(params DateTime[] stamps) => Encoding.UTF8.GetBytes(string.Concat(stamps.Select(s =>
        $"{s:yyyy-MM-dd HH:mm:ss} | Block | Outbound | {App} | 1.1.1.1:80 | PID 1 | TCP | L1 | Rule\r\n")));

    [Fact]
    public void TheTrimKeepsThirtyDays()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0);
        var data = Lines(now.AddDays(-40), now.AddDays(-31), now.AddDays(-29), now);
        var lineLength = data.Length / 4;

        var start = BlockedLog.TrimStart(data, now - BlockedLog.KeepFor, long.MaxValue);

        Assert.Equal(2 * lineLength, start);
    }

    [Fact]
    public void TheTrimRespectsTheSizeCap()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0);
        var data = Lines(now.AddMinutes(-3), now.AddMinutes(-2), now.AddMinutes(-1), now);
        var lineLength = data.Length / 4;

        // Room for two and a half lines: the two newest fit, never a cut line.
        var start = BlockedLog.TrimStart(data, now - BlockedLog.KeepFor, lineLength * 5 / 2);

        Assert.Equal(2 * lineLength, start);
    }

    [Fact]
    public void JunkAndAByteOrderMarkAtTheStartAreDropped()
    {
        var now = DateTime.Now;
        var data = (byte[])[0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("garbage\r\n"), .. Lines(now)];

        Assert.Equal(3 + "garbage\r\n".Length, BlockedLog.TrimStart(data, now.AddDays(-30), long.MaxValue));
    }

    /// <summary>After a crash the file ended mid-line or in zeros: the next line stuck to it and showed a made-up program or the time "now".</summary>
    [Theory]
    [InlineData("2026-12-22 10:00:00|Block|Outbound|C:\\Program Files\\Fire")]
    [InlineData("2026-12-22 10:00:00|Block|Outbound|C:\\Fire\0\0\0\0")]
    [InlineData("\0\0\0\0\0\0")]
    public void ALineTornByACrashDoesNotSpoilTheNextOne(string torn)
    {
        File.WriteAllText(_path, torn);
        BlockedLog.Append(Event(), Verdict.Block, LogDecision.Rule);

        var entries = ConnectionLogReader.Refresh();
        Assert.All(entries, e => Assert.DoesNotContain("Fire", e.AppPath));
        Assert.Equal(App, entries[^1].AppPath);
        Assert.Equal("93.184.216.34", entries[^1].RemoteAddress);
    }

    /// <summary>The service held the file for an append at that moment: the clear failed without a word and the log came back.</summary>
    /// <summary>A scanner held the file on the first append after a crash: the check counted as done and the next line stuck to the torn one.</summary>
    [Fact]
    public void TheTornLineCheckRunsAgainWhenTheFileWasHeld()
    {
        File.WriteAllText(_path, "2026-12-22 10:00:00|Block|Outbound|C:\\Fire");
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
            BlockedLog.Append(Event(), Verdict.Block, LogDecision.Rule);
        BlockedLog.Append(Event(), Verdict.Block, LogDecision.Rule);

        var entries = ConnectionLogReader.Refresh();
        Assert.Equal(App, Assert.Single(entries).AppPath);
    }

    /// <summary>The app cleared the log while the service wrote its trimmed copy: the replace brought the cleared lines back.</summary>
    [Fact]
    public void AReplaceNoLongerWantedLeavesTheFileAndNoCopy()
    {
        File.WriteAllText(_path, "");
        AtomicFile.WriteAllBytes(_path, Encoding.UTF8.GetBytes("old lines"), stillWanted: () => false);

        Assert.Equal(0, new FileInfo(_path).Length);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public async Task ClearingWaitsForAnAppendThatHoldsTheFile()
    {
        BlockedLog.Append(Event(), Verdict.Block, LogDecision.Rule);
        var held = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read);
        var release = Task.Run(async () => { await Task.Delay(300); held.Dispose(); });

        Assert.True(BlockedLog.Clear());
        await release;
        Assert.Equal(0, new FileInfo(_path).Length);
    }

    [Fact]
    public void AppendingTrimsLinesOlderThanThirtyDays()
    {
        File.WriteAllBytes(_path, Lines(DateTime.Now.AddDays(-45), DateTime.Now.AddDays(-35)));

        // The trim runs every 64 appends.
        for (int i = 0; i < 64; i++) BlockedLog.Append(Event(), Verdict.Block, LogDecision.Rule);

        var entries = ConnectionLogReader.Refresh();
        Assert.All(entries, e => Assert.True(DateTime.Now - e.Timestamp < BlockedLog.KeepFor));
        Assert.InRange(entries.Count, 1, 64);
    }

    [Fact]
    public void ATimedOutPromptIsLoggedAsTimeout()
    {
        _svc.BlockRequest(Event(), timedOut: true);

        Assert.Equal(LogDecision.Timeout, LastEntry().Decision);
        Assert.Equal(Verdict.Block, LastEntry().Verdict);
    }

    [Fact]
    public void AnsweredPromptsAreLoggedAsPrompt()
    {
        _svc.BlockRequest(Event());
        Assert.Equal(LogDecision.Prompt, LastEntry().Decision);

        _svc.AllowRequest(Event(), alsoInbound: false, permanent: true);
        Assert.Equal(LogDecision.Prompt, LastEntry().Decision);
        Assert.Equal(Verdict.Allow, LastEntry().Verdict);
    }

    [Fact]
    public void ABlockBySavedRuleIsLoggedAsRule()
    {
        _svc.UpdateRule(App, Verdict.Block, Verdict.Block);

        _svc.RecordBlockedActivity(Event());

        Assert.Equal(LogDecision.Rule, LastEntry().Decision);
    }

    [Fact]
    public void ABlockWithoutRuleIsLoggedAsMode()
    {
        _svc.RecordBlockedActivity(Event());

        Assert.Equal(LogDecision.Mode, LastEntry().Decision);
    }

    [Fact]
    public void AnAllowByTimeLimitedRuleIsLoggedAsTemporary()
    {
        _svc.AllowUntil(App, Direction.Outbound, DateTime.UtcNow.AddMinutes(30));

        _svc.RecordAllowedActivity(Event());

        Assert.Equal(LogDecision.Temporary, LastEntry().Decision);
    }

    [Fact]
    public void TheBlockEventGivesProtocolAndLocalPort()
    {
        const string xml = """
            <Event><EventData>
            <Data Name="ProcessId">1234</Data>
            <Data Name="Application">\device\harddiskvolume3\apps\demo.exe</Data>
            <Data Name="Direction">%%14593</Data>
            <Data Name="SourceAddress">192.168.1.2</Data>
            <Data Name="SourcePort">50123</Data>
            <Data Name="DestAddress">1.2.3.4</Data>
            <Data Name="DestPort">443</Data>
            <Data Name="Protocol">17</Data>
            </EventData></Event>
            """;

        var parsed = WfpBlockWatcher.ParseEventXml(xml)!;

        Assert.Equal("UDP", parsed.Protocol);
        Assert.Equal(50123, parsed.LocalPort);
        Assert.Equal(443, parsed.RemotePort);
        Assert.Equal("1.2.3.4", parsed.RemoteAddress);
    }
}
