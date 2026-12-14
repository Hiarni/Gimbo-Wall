using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using GimboWall.Common.IO;
using GimboWall.Common.Models;

namespace GimboWall.Service.Engine;

public static class BlockedLog
{
    private static readonly string DefaultPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "blocked.log");
    private static readonly object Lock = new();
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Overrides the log location. Only used by the tests.</summary>
    internal static string? PathOverride { get; set; }

    private static string Path => PathOverride ?? DefaultPath;

    internal static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);
    // One extra day before a trim starts, so the file is rewritten about once a day, not on every check.
    private static readonly TimeSpan TrimAfter = KeepFor + TimeSpan.FromDays(1);
    internal const long MaxSizeBytes = 20L * 1024 * 1024;
    internal const long SizeAfterTrim = 16L * 1024 * 1024;
    private const int TrimEveryAppends = 64;
    private const string StampFormat = "yyyy-MM-dd HH:mm:ss";
    private static int _appendCounter = 0;

    public static void Append(ConnectionEvent ev, Verdict verdict, LogDecision decision)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ev.AppPath)) return;
            if (string.IsNullOrWhiteSpace(ev.RemoteAddress) || ev.RemoteAddress.StartsWith("0.0.0.0") || ev.RemoteAddress.StartsWith("::")) return;

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var line = FormatLine(DateTime.Now, ev, verdict, decision) + Environment.NewLine;
            lock (Lock)
            {
                // The handle is closed before the trim, so the file can be replaced.
                using (var fs = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.Read))
                using (var sw = new StreamWriter(fs, Utf8NoBom))
                {
                    sw.Write(line);
                }

                if (++_appendCounter % TrimEveryAppends == 0)
                {
                    EnsureCapacityLocked();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BlockedLog: could not append to the log: {ex.Message}");
        }
    }

    /// <summary>
    /// One log line. The three last fields came later and stay at the end, so older readers and
    /// older lines still line up. IPv6 addresses are bracketed so the port split is unambiguous.
    /// </summary>
    internal static string FormatLine(DateTime now, ConnectionEvent ev, Verdict verdict, LogDecision decision)
    {
        var remote = ev.RemoteAddress.Contains(':') ? $"[{ev.RemoteAddress}]" : ev.RemoteAddress;
        // The log reader parses the stamp with the invariant culture.
        return string.Create(CultureInfo.InvariantCulture,
            $"{now:yyyy-MM-dd HH:mm:ss} | {verdict} | {ev.Direction} | {ev.AppPath} | {remote}:{ev.RemotePort} | PID {ev.ProcessId} | {ev.Protocol} | L{ev.LocalPort} | {decision}");
    }

    private static void EnsureCapacityLocked()
    {
        try
        {
            var fi = new FileInfo(Path);
            if (!fi.Exists || fi.Length == 0) return;
            var now = DateTime.Now;
            if (fi.Length <= MaxSizeBytes && FirstStamp() is { } first && now - first <= TrimAfter) return;

            var bytes = File.ReadAllBytes(Path);
            var start = TrimStart(bytes, now - KeepFor, SizeAfterTrim);
            if (start == 0) return;
            var kept = bytes[start..];

            // The atomic replace is preferred, but the file may be open in the user
            // interface. The in place rewrite is the fallback so the log is always
            // brought back to its size limit.
            try
            {
                AtomicFile.WriteAllBytes(Path, kept);
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"BlockedLog: atomic trim failed: {ex.Message}");
            }

            if (bytes.Length > MaxSizeBytes)
            {
                using var fs = new FileStream(Path, FileMode.Create, FileAccess.Write, FileShare.Read);
                fs.Write(kept);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BlockedLog: could not trim the log: {ex.Message}");
        }
    }

    /// <summary>The stamp of the first line, or null when it cannot be read.</summary>
    private static DateTime? FirstStamp()
    {
        using var fs = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var head = new byte[StampFormat.Length];
        var read = fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        return TryParseStamp(head.AsSpan(0, read), out var stamp) ? stamp : null;
    }

    /// <summary>
    /// The byte offset of the first line to keep: the first line that is newer than
    /// <paramref name="cutoff"/> and lets the rest fit into <paramref name="maxBytes"/>.
    /// Lines without a readable stamp at the start count as old.
    /// shortcut: assumes the lines are in time order (a clock set back keeps older lines a bit longer), fine for a rolling log.
    /// </summary>
    internal static int TrimStart(ReadOnlySpan<byte> data, DateTime cutoff, long maxBytes)
    {
        var minStart = data.Length - maxBytes;
        // A byte order mark is dropped with the first rewrite.
        var pos = data.StartsWith(Utf8Bom) ? 3 : 0;
        while (pos < data.Length)
        {
            var lineEnd = data[pos..].IndexOf((byte)'\n');
            var next = lineEnd < 0 ? data.Length : pos + lineEnd + 1;
            var line = data[pos..next];
            if (pos >= minStart && TryParseStamp(line, out var stamp) && stamp >= cutoff) return pos;
            pos = next;
        }
        return data.Length;
    }

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    private static bool TryParseStamp(ReadOnlySpan<byte> line, out DateTime stamp)
    {
        stamp = default;
        if (line.Length < StampFormat.Length) return false;
        Span<char> chars = stackalloc char[StampFormat.Length];
        for (int i = 0; i < chars.Length; i++) chars[i] = (char)line[i];
        return DateTime.TryParseExact(chars, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out stamp);
    }

    public static void Clear()
    {
        try
        {
            lock (Lock)
            {
                // Opened with FileShare.Read so it cannot race with a concurrent append.
                File.WriteAllText(Path, string.Empty, Utf8NoBom);
            }
            TryDeleteTempFiles();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BlockedLog: could not clear the log: {ex.Message}");
        }
    }

    /// <summary>Removes the temporary files interrupted writes left in the data folder (log trim, rules, settings).</summary>
    public static void TryDeleteTempFiles() => AtomicFile.DeleteLeftovers(System.IO.Path.GetDirectoryName(Path)!);

    public static string LogPath => Path;

    /// <summary>Size of the log and the time of its first (oldest) entry, null when empty or unreadable.</summary>
    public static (long Bytes, DateTime? Oldest) Info()
    {
        try
        {
            var info = new FileInfo(Path);
            if (!info.Exists || info.Length == 0) return (0, null);
            using var reader = new StreamReader(new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Utf8NoBom);
            var first = reader.ReadLine() ?? "";
            return (info.Length, first.Length >= StampFormat.Length &&
                DateTime.TryParseExact(first[..StampFormat.Length], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var stamp) ? stamp : null);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"BlockedLog: could not read the log size: {ex.Message}");
            return (0, null);
        }
    }
}
