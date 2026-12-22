using System.Text;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;

namespace GimboWall.Tests;

/// <summary>Only lines appended since the last read are parsed; also covers a trimmed or cleared log.</summary>
[Collection("ConnectionLog")]
public class ConnectionLogReaderTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public ConnectionLogReaderTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "blocked.log");

        ConnectionLogReader.PathOverride = _path;
        ConnectionLogReader.Reset();
    }

    public void Dispose()
    {
        ConnectionLogReader.PathOverride = null;
        ConnectionLogReader.Reset();
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    private static string Line(string timestamp, string verdict, string direction, string app, string endpoint, int pid)
        => $"{timestamp} | {verdict} | {direction} | {app} | {endpoint} | PID {pid}";

    private void Write(params string[] lines)
    {
        File.WriteAllText(_path, string.Join(Environment.NewLine, lines) + Environment.NewLine, new UTF8Encoding(false));
    }

    private void Append(string line)
    {
        File.AppendAllText(_path, line + Environment.NewLine, new UTF8Encoding(false));
    }

    [Fact]
    public void TheEntriesAreParsed()
    {
        Write(Line("2026-10-20 10:00:00", "Block", "Outbound", @"C:\Apps\Demo.exe", "93.184.216.34:443", 1234));

        var entries = ConnectionLogReader.Refresh();

        Assert.Single(entries);
        var entry = entries[0];
        Assert.Equal(Verdict.Block, entry.Verdict);
        Assert.Equal(Direction.Outbound, entry.Direction);
        Assert.Equal(@"C:\Apps\Demo.exe", entry.AppPath);
        Assert.Equal("Demo.exe", entry.DisplayName);
        Assert.Equal("93.184.216.34:443", entry.RemoteEndpoint);
        Assert.Equal("93.184.216.34", entry.RemoteAddress);
        Assert.Equal(443, entry.RemotePort);
        Assert.Equal(new DateTime(2026, 10, 20, 10, 0, 0), entry.Timestamp);
    }

    [Fact]
    public void TheInboundDirectionIsRecognised()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Inbound", @"C:\Apps\Demo.exe", "10.0.0.5:8080", 7));

        var entry = ConnectionLogReader.Refresh()[0];

        Assert.Equal(Direction.Inbound, entry.Direction);
        Assert.Equal(Verdict.Allow, entry.Verdict);
    }

    [Fact]
    public void MalformedLinesAreIgnored()
    {
        Write(
            "not a valid line",
            "",
            Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\Demo.exe", "1.2.3.4:80", 9));

        var entries = ConnectionLogReader.Refresh();

        Assert.Single(entries);
    }

    /// <summary>A crash cut a line in the middle of an umlaut: the counted offset ran past the end of the file, and every refresh read everything again.</summary>
    [Fact]
    public void ACharacterTornByACrashDoesNotForceAFullReadEveryTime()
    {
        Write(Line("2026-10-20 10:00:00", "Block", "Outbound", @"C:\Apps\Demo.exe", "1.1.1.1:443", 1));
        using (var file = new FileStream(_path, FileMode.Append))
            file.Write([.. Encoding.UTF8.GetBytes(@"2026-10-20 10:00:01 | Block | Outbound | C:\B"), 0xC3, (byte)'\r', (byte)'\n']);
        var before = ConnectionLogReader.Refresh();
        Assert.Same(before, ConnectionLogReader.Refresh());

        Append(Line("2026-10-20 10:00:02", "Allow", "Outbound", @"C:\Apps\Büro.exe", "2.2.2.2:443", 2));
        var after = ConnectionLogReader.Refresh();

        Assert.Equal(2, after.Count);
        Assert.Same(before[0], after[0]);
        Assert.Equal(@"C:\Apps\Büro.exe", after[1].AppPath);
    }

    [Fact]
    public void OnlyTheAppendedLinesAreParsedOnARefresh()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1));
        var first = ConnectionLogReader.Refresh();
        Assert.Single(first);

        Append(Line("2026-10-20 10:01:00", "Block", "Outbound", @"C:\Apps\Two.exe", "2.2.2.2:80", 2));

        var second = ConnectionLogReader.Refresh();
        Assert.Equal(2, second.Count);
        Assert.Equal("Two.exe", second[1].DisplayName);

        // The first entry is the same object, it was not parsed again.
        Assert.Same(first[0], second[0]);
    }

    [Fact]
    public void TheSnapshotIsReusedWhenNothingWasAppended()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1));

        var first = ConnectionLogReader.Refresh();
        var second = ConnectionLogReader.Refresh();

        Assert.Same(first, second);
    }

    [Fact]
    public void ATrimmedLogIsReadAgain()
    {
        for (var i = 0; i < 50; i++)
            Append(Line("2026-10-20 10:00:00", "Allow", "Outbound", $@"C:\Apps\App{i}.exe", "1.1.1.1:80", i));

        var before = ConnectionLogReader.Refresh();
        Assert.Equal(50, before.Count);

        // The log is trimmed: it keeps the last lines and starts over.
        Write(Line("2026-10-20 11:00:00", "Block", "Outbound", @"C:\Apps\New.exe", "3.3.3.3:80", 99));

        var after = ConnectionLogReader.Refresh();
        Assert.Single(after);
        Assert.Equal("New.exe", after[0].DisplayName);
    }

    [Fact]
    public void ALogTrimmedToMoreThanTheOldSizeIsReadAgain()
    {
        // Lines of equal length: the old offset lands exactly on a line boundary of the new file.
        Write(Enumerable.Range(1, 3).Select(i => Line("2026-10-20 10:00:00", "Allow", "Outbound", $@"C:\Apps\Old{i}.exe", "1.1.1.1:80", i)).ToArray());
        Assert.Equal(3, ConnectionLogReader.Refresh().Count);

        Write(Enumerable.Range(1, 5).Select(i => Line("2026-10-20 11:00:00", "Block", "Outbound", $@"C:\Apps\New{i}.exe", "3.3.3.3:80", i)).ToArray());

        var after = ConnectionLogReader.Refresh();
        Assert.Equal(new[] { "New1.exe", "New2.exe", "New3.exe", "New4.exe", "New5.exe" }, after.Select(e => e.DisplayName));
    }

    [Fact]
    public void AclearedLogEmptiesTheEntries()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1));
        Assert.Single(ConnectionLogReader.Refresh());

        File.WriteAllText(_path, string.Empty);

        Assert.Empty(ConnectionLogReader.Refresh());
    }

    [Fact]
    public void AMissingLogEmptiesTheEntries()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1));
        Assert.Single(ConnectionLogReader.Refresh());

        File.Delete(_path);

        Assert.Empty(ConnectionLogReader.Refresh());
    }

    [Fact]
    public void AnIncompleteLastLineIsReadOnTheNextRefresh()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1));

        // A line that is still being written.
        File.AppendAllText(_path, "2026-10-20 10:01:00 | Block | Outbo", new UTF8Encoding(false));

        var partial = ConnectionLogReader.Refresh();
        Assert.Single(partial);

        // The rest of the line arrives.
        File.AppendAllText(_path, "und | C:\\Apps\\Two.exe | 2.2.2.2:80 | PID 2" + Environment.NewLine, new UTF8Encoding(false));

        var complete = ConnectionLogReader.Refresh();
        Assert.Equal(2, complete.Count);
        Assert.Equal("Two.exe", complete[1].DisplayName);
        Assert.Equal(Verdict.Block, complete[1].Verdict);
    }

    [Fact]
    public void TheEntriesKeepTheirOrder()
    {
        Write(
            Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\One.exe", "1.1.1.1:80", 1),
            Line("2026-10-20 10:01:00", "Allow", "Outbound", @"C:\Apps\Two.exe", "2.2.2.2:80", 2),
            Line("2026-10-20 10:02:00", "Allow", "Outbound", @"C:\Apps\Three.exe", "3.3.3.3:80", 3));

        var entries = ConnectionLogReader.Refresh();

        Assert.Equal("One.exe", entries[0].DisplayName);
        Assert.Equal("Two.exe", entries[1].DisplayName);
        Assert.Equal("Three.exe", entries[2].DisplayName);
    }

    [Fact]
    public void TheTimestampIsParsedWithTheFormatTheWriterUses()
    {
        Write(Line("2026-10-20 08:07:21", "Allow", "Outbound", @"C:\Apps\Demo.exe", "1.1.1.1:80", 1));

        var entry = ConnectionLogReader.Refresh()[0];

        Assert.Equal(new DateTime(2026, 10, 20, 8, 7, 21), entry.Timestamp);
        Assert.Equal("2026-10-20 08:07:21", entry.TimestampText);
    }

    [Fact]
    public void AnOldLineHasNoProtocolLocalPortOrDecision()
    {
        var line = Line("2026-10-20 10:00:00", "Block", "Outbound", @"C:\Apps\Demo.exe", "93.184.216.34:443", 1234);
        Write(line);

        var entry = ConnectionLogReader.Refresh()[0];

        Assert.Equal("", entry.Protocol);
        Assert.Equal(0, entry.LocalPort);
        Assert.Equal(LogDecision.Unknown, entry.Decision);
        Assert.Equal(line, entry.RawLine);
    }

    [Fact]
    public void ANewLineCarriesProtocolLocalPortAndDecision()
    {
        var line = Line("2026-10-20 10:00:00", "Block", "Inbound", @"C:\Apps\Demo.exe", "10.0.0.5:51000", 7) + " | UDP | L5353 | Timeout";
        Write(line);

        var entry = ConnectionLogReader.Refresh()[0];

        Assert.Equal("UDP", entry.Protocol);
        Assert.Equal(5353, entry.LocalPort);
        Assert.Equal(LogDecision.Timeout, entry.Decision);
        Assert.Equal("10.0.0.5", entry.RemoteAddress);
        Assert.Equal(51000, entry.RemotePort);
        Assert.Equal(line, entry.RawLine);
    }

    [Theory]
    [InlineData("[2001:db8::1]:443")] // written since the log has the protocol field
    [InlineData("2001:db8::1:443")]   // older lines: the port follows the last colon
    public void IPv6IsReadWithAndWithoutBrackets(string endpoint)
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\Demo.exe", endpoint, 1));

        var entry = ConnectionLogReader.Refresh()[0];

        Assert.Equal("2001:db8::1", entry.RemoteAddress);
        Assert.Equal(443, entry.RemotePort);
    }

    [Fact]
    public void AnUnknownDecisionIsReadAsUnknown()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\Demo.exe", "1.1.1.1:80", 1) + " | TCP | L0 | Later");

        Assert.Equal(LogDecision.Unknown, ConnectionLogReader.Refresh()[0].Decision);
    }

    [Fact]
    public void RepeatedTextIsSharedBetweenEntries()
    {
        Write(Line("2026-10-20 10:00:00", "Allow", "Outbound", @"C:\Apps\Demo.exe", "1.1.1.1:80", 1),
              Line("2026-10-20 10:00:01", "Allow", "Outbound", @"C:\Apps\Demo.exe", "1.1.1.1:80", 1));

        var entries = ConnectionLogReader.Refresh();

        Assert.Same(entries[0].AppPath, entries[1].AppPath);
        Assert.Same(entries[0].DisplayName, entries[1].DisplayName);
        Assert.Same(entries[0].RemoteEndpoint, entries[1].RemoteEndpoint);
    }
}
