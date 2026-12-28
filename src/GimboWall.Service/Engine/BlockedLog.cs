using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using GimboWall.Common;
using GimboWall.Common.IO;
using GimboWall.Common.Models;

namespace GimboWall.Service.Engine;

public static class BlockedLog
{
    private static readonly string DefaultPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "blocked.log");
    private static readonly object Lock = new();
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Only for the tests.</summary>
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
    // A crash can leave the file ending mid-line or in zeros: checked on the first append, so the new line does not stick to it.
    private static string? _tailCheckedFor;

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
                if (_tailCheckedFor != Path)
                {
                    // Marked only once it ran: a scanner holding the file now must not skip it for good.
                    if (!EndsWithNewLine()) line = Environment.NewLine + line;
                    _tailCheckedFor = Path;
                }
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

    private static bool EndsWithNewLine()
    {
        using var fs = new FileStream(Path, FileMode.OpenOrCreate, FileAccess.Read, FileShare.ReadWrite);
        if (fs.Length == 0) return true;
        fs.Seek(-1, SeekOrigin.End);
        return fs.ReadByte() == '\n';
    }

    /// <summary>The last three fields came later and stay at the end so older lines line up; IPv6 is bracketed for an unambiguous port split.</summary>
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
            var ahead = ClockGuard.IsFarAhead(now); // then only the size counts
            if (fi.Length <= MaxSizeBytes && (ahead || FirstStamp() is { } first && now - first <= TrimAfter)) return;

            var bytes = File.ReadAllBytes(Path);
            var start = TrimStart(bytes, ahead ? DateTime.MinValue : now - KeepFor, SizeAfterTrim);
            if (start == 0) return;
            var kept = bytes[start..];
            // Only a clear shrinks the file meanwhile (from the app: another process, so not under this lock). Checked right
            // before the replace, not before writing the copy: the trimmed copy would bring the cleared lines back.
            bool NotCleared() => new FileInfo(Path).Length >= bytes.Length;

            // The UI may hold the file open: then an in-place rewrite still brings the log back to its limit.
            try
            {
                AtomicFile.WriteAllBytes(Path, kept, NotCleared);
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"BlockedLog: atomic trim failed: {ex.Message}");
            }

            if (bytes.Length > MaxSizeBytes && NotCleared())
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

    private static DateTime? FirstStamp()
    {
        using var fs = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var head = new byte[StampFormat.Length];
        var read = fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        return TryParseStamp(head.AsSpan(0, read), out var stamp) ? stamp : null;
    }

    /// <summary>
    /// Offset of the first line newer than <paramref name="cutoff"/> that lets the rest fit into <paramref name="maxBytes"/>; unreadable stamps count as old.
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

    /// <summary>False when the log could not be emptied: the caller says so instead of the old lines coming back unnoticed.</summary>
    public static bool Clear()
    {
        // During a burst the service holds the file for its appends many times a second: a moment later it is free again.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                lock (Lock)
                {
                    // Opened with FileShare.Read so it cannot race with a concurrent append.
                    File.WriteAllText(Path, string.Empty, Utf8NoBom);
                }
                break;
            }
            catch (IOException) when (attempt < 20) { Thread.Sleep(100); }
            catch (Exception ex)
            {
                Debug.WriteLine($"BlockedLog: could not clear the log: {ex.Message}");
                return false;
            }
        }
        TryDeleteTempFiles();
        return true;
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
