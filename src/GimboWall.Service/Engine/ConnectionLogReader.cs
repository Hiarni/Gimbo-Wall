using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.IO;
using System.Text;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.Models;

namespace GimboWall.Service.Engine;

/// <summary>One parsed entry of the connection log.</summary>
public sealed class ConnectionLogEntry
{
    public DateTime Timestamp { get; set; }
    public string TimestampText { get; set; } = "";
    public Verdict Verdict { get; set; }
    public Direction Direction { get; set; }
    public string AppPath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string RemoteEndpoint { get; set; } = "";
    public string RemoteAddress { get; set; } = "";
    public int RemotePort { get; set; }
    public string ProcessId { get; set; } = "";
    public string Protocol { get; set; } = "";
    public int LocalPort { get; set; }
    public LogDecision Decision { get; set; }

    private string? _rawLine;

    /// <summary>
    /// The line as written. Rebuilt from the fields on every read instead of being kept,
    /// which roughly halves the memory of a 30 day log; read it only when needed (copying).
    /// Old six-field lines come back unchanged.
    /// </summary>
    public string RawLine
    {
        get => _rawLine ?? (Protocol.Length == 0 && LocalPort == 0 && Decision == LogDecision.Unknown
            ? $"{TimestampText} | {Verdict} | {Direction} | {AppPath} | {RemoteEndpoint} | {ProcessId}"
            : $"{TimestampText} | {Verdict} | {Direction} | {AppPath} | {RemoteEndpoint} | {ProcessId} | {Protocol} | L{LocalPort} | {Decision}");
        set => _rawLine = value;
    }

    /// <summary>Country of the destination, resolved by the user interface layer.</summary>
    public GeoResult Geo { get; set; } = GeoResult.Unknown;

    /// <summary>Whether the country was already looked up for this entry.</summary>
    public bool GeoResolved { get; set; }
}

/// <summary>
/// Reads and parses the connection log once for the whole application.
///
/// The log is append only between trims, so every refresh only parses the bytes that
/// were added since the previous one. All the views share the result, which removes
/// the repeated full reads and re-parses of a file that can be a couple of megabytes.
/// </summary>
public static class ConnectionLogReader
{
    private static readonly object Lock = new();
    private static readonly List<ConnectionLogEntry> Entries = new();

    private static ConnectionLogEntry[] _snapshot = Array.Empty<ConnectionLogEntry>();
    private static long _offset;
    private static string _firstLine = "";
    private static bool _loaded;

    /// <summary>Upper bound for the cache, so a log that never gets trimmed cannot grow without limit.</summary>
    private const int MaxCachedEntries = 300000;

    // Paths, names, endpoints and PIDs repeat across thousands of lines: every value is kept once.
    private static readonly HashSet<string> SharedText = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.Ordinal);

    /// <summary>Overrides the log location. Only used by the tests.</summary>
    internal static string? PathOverride { get; set; }

    private static string LogPath => PathOverride ?? BlockedLog.LogPath;

    public static int Count
    {
        get { lock (Lock) return Entries.Count; }
    }

    /// <summary>
    /// Returns the parsed entries. Only the lines appended since the last call are
    /// read and parsed. The result is a stable snapshot, safe to iterate.
    /// </summary>
    public static IReadOnlyList<ConnectionLogEntry> Refresh()
    {
        lock (Lock)
        {
            var path = LogPath;
            if (!File.Exists(path))
            {
                ClearCache();
                return _snapshot;
            }

            try
            {
                var length = new FileInfo(path).Length;
                // A trim can leave the file longer than the old offset: a new first line gives it away.
                if (!_loaded || length < _offset || ReadFirstLine(path) != _firstLine)
                {
                    // The file was cleared or trimmed: it has to be read again.
                    Reload(path);
                }
                else if (length > _offset)
                {
                    Append(path, length);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ConnectionLogReader: {ex.Message}");
            }

            return _snapshot;
        }
    }

    /// <summary>Drops the cached entries, for example after the log has been cleared.</summary>
    public static void Reset()
    {
        lock (Lock) ClearCache();
    }

    private static void ClearCache()
    {
        Entries.Clear();
        ClearShared();
        _snapshot = Array.Empty<ConnectionLogEntry>();
        _offset = 0;
        _firstLine = "";
        _loaded = false;
    }

    private static void Reload(string path)
    {
        Entries.Clear();
        ClearShared();
        _offset = 0;
        _firstLine = "";

        var parsed = new List<ConnectionLogEntry>();
        LoadRange(path, 0, parsed, out var newOffset, out var firstLine);

        Entries.AddRange(parsed);
        _offset = newOffset;
        _firstLine = firstLine;
        _loaded = true;
        TrimCache();
        RebuildSnapshot();
    }

    private static void Append(string path, long length)
    {
        var parsed = new List<ConnectionLogEntry>();
        LoadRange(path, _offset, parsed, out var newOffset, out _);

        if (parsed.Count > 0 && !LooksLikeLogLine(parsed[0]))
        {
            // The offset did not land on a line boundary, so the whole file is read
            // again instead of returning corrupted entries.
            Reload(path);
            return;
        }

        Entries.AddRange(parsed);
        _offset = newOffset;
        TrimCache();
        RebuildSnapshot();
    }

    /// <summary>
    /// Reads the lines from a byte offset and parses them. Only complete lines are
    /// consumed, so a partially written line is picked up on the next refresh.
    /// </summary>
    private static void LoadRange(string path, long startOffset, List<ConnectionLogEntry> target, out long newOffset, out string firstLine)
    {
        newOffset = startOffset;
        firstLine = "";

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (startOffset > 0) fs.Seek(startOffset, SeekOrigin.Begin);

        var newlineBytes = DetectNewlineBytes(fs);
        var endsWithNewline = EndsWithNewline(fs);
        using var sr = new StreamReader(fs, Encoding.UTF8);

        long consumed = startOffset;

        // The last line is held back, because it is only complete when the file ends
        // with a line break.
        string? pending = null;
        while (sr.ReadLine() is { } line)
        {
            if (pending != null)
            {
                if (consumed == 0) firstLine = pending;
                consumed += Consume(pending, target, newlineBytes);
            }
            pending = line;
        }

        if (pending != null && endsWithNewline)
        {
            if (consumed == 0) firstLine = pending;
            consumed += Consume(pending, target, newlineBytes);
        }

        newOffset = consumed;
    }

    /// <summary>The first complete line, read like <see cref="LoadRange"/> does; empty when there is none.</summary>
    private static string ReadFirstLine(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var complete = EndsWithNewline(fs);
        using var sr = new StreamReader(fs, Encoding.UTF8);
        var first = sr.ReadLine() ?? "";
        return complete || sr.Peek() >= 0 ? first : "";
    }

    /// <summary>Adds a parsed line to the target and returns the bytes it used.</summary>
    private static int Consume(string line, List<ConnectionLogEntry> target, int newlineBytes)
    {
        if (TryParse(line, out var entry) && entry != null) target.Add(entry);
        return Encoding.UTF8.GetByteCount(line) + newlineBytes;
    }

    /// <summary>Checks whether the file ends with a line break.</summary>
    private static bool EndsWithNewline(FileStream fs)
    {
        try
        {
            if (fs.Length == 0) return true;
            var position = fs.Position;
            fs.Seek(-1, SeekOrigin.End);
            var last = fs.ReadByte();
            fs.Position = position;
            return last == '\n';
        }
        catch { return true; }
    }

    /// <summary>Detects whether the file uses CRLF or LF line endings.</summary>
    private static int DetectNewlineBytes(FileStream fs)
    {
        try
        {
            var position = fs.Position;
            var buffer = new byte[512];
            var read = fs.Read(buffer, 0, buffer.Length);
            fs.Position = position;

            for (int i = 1; i < read; i++)
            {
                if (buffer[i] != (byte)'\n') continue;
                return buffer[i - 1] == (byte)'\r' ? 2 : 1;
            }
        }
        catch { }
        return 2;
    }

    /// <summary>Checks that a line starts with the timestamp, which proves the offset was right.</summary>
    private static bool LooksLikeLogLine(ConnectionLogEntry entry)
    {
        if (entry.TimestampText.Length < 19) return false;
        return DateTime.TryParseExact(entry.TimestampText, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    private static void TrimCache()
    {
        if (Entries.Count <= MaxCachedEntries) return;
        var remove = Entries.Count - MaxCachedEntries;
        Entries.RemoveRange(0, remove);
    }

    private static void RebuildSnapshot()
    {
        _snapshot = Entries.ToArray();
    }

    private static bool TryParse(string? line, out ConnectionLogEntry? entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(line)) return false;

        var parts = line.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length < 5) return false;

        var timestampText = parts[0];
        var endpoint = parts[4];

        // The port follows the last colon. New lines bracket IPv6 ("[::1]:53"), old ones did not ("::1:53").
        var port = 0;
        var colon = endpoint.LastIndexOf(':');
        if (colon >= 0 && int.TryParse(endpoint.AsSpan(colon + 1), out var parsedPort))
            port = parsedPort;
        var host = colon > 0 ? endpoint[..colon] : endpoint;
        if (host.Length > 2 && host[0] == '[' && host[^1] == ']') host = host[1..^1];
        var address = IPAddress.TryParse(host, out _) ? host : "";

        var appPath = Share(parts[3]);
        if (!DisplayNames.TryGetValue(appPath, out var displayName))
            DisplayNames[appPath] = displayName = SafeFileName(appPath);

        entry = new ConnectionLogEntry
        {
            Timestamp = ParseTimestamp(timestampText),
            TimestampText = timestampText,
            Verdict = parts[1].Equals("Block", StringComparison.OrdinalIgnoreCase) ? Verdict.Block : Verdict.Allow,
            Direction = parts[2].Equals("Inbound", StringComparison.OrdinalIgnoreCase) ? Direction.Inbound : Direction.Outbound,
            AppPath = appPath,
            DisplayName = displayName,
            RemoteEndpoint = Share(endpoint),
            RemoteAddress = Share(address),
            RemotePort = port,
            ProcessId = parts.Length > 5 ? Share(parts[5]) : "",
            Protocol = parts.Length > 6 ? Share(parts[6]) : "",
            LocalPort = parts.Length > 7 && parts[7].StartsWith('L') && int.TryParse(parts[7].AsSpan(1), out var localPort) ? localPort : 0,
            Decision = parts.Length > 8 && Enum.TryParse<LogDecision>(parts[8], ignoreCase: true, out var decision) && Enum.IsDefined(decision) ? decision : LogDecision.Unknown,
        };
        return true;
    }

    private static string Share(string text)
    {
        if (SharedText.TryGetValue(text, out var shared)) return shared;
        SharedText.Add(text);
        return text;
    }

    private static void ClearShared()
    {
        SharedText.Clear();
        DisplayNames.Clear();
    }

    private static DateTime ParseTimestamp(string text)
    {
        if (DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return exact;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var invariant))
            return invariant;
        if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var current))
            return current;
        return DateTime.Now;
    }

    private static string SafeFileName(string path)
    {
        try { return Path.GetFileName(path); }
        catch { return path; }
    }
}
