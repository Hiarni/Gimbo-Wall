using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace GimboWall.Common.IO;

/// <summary>A crash during a plain write can leave half a JSON file, silently losing every rule or setting. Throws so the caller knows nothing was stored.</summary>
public static class AtomicFile
{
    /// <summary>
    /// Waits out short sharing violations: callers treat any failure as a corrupt file and start over.
    /// shortcut: gives up after about 2 s, then the caller's corrupt-file path runs; make it a hard stop if that ever bites.
    /// </summary>
    public static string ReadAllTextRetrying(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return File.ReadAllText(path); }
            catch (IOException) when (attempt < 20 && File.Exists(path)) { Thread.Sleep(100); }
        }
    }

    public static void WriteAllText(string path, string contents, Encoding? encoding = null)
    {
        var enc = encoding ?? new UTF8Encoding(false);
        WriteAllBytes(path, [.. enc.GetPreamble(), .. enc.GetBytes(contents)]);
    }

    /// <param name="stillWanted">Asked right before each replace: false drops the new contents (the file changed meanwhile in a
    /// way the caller must not undo, e.g. cleared by another process).</param>
    public static void WriteAllBytes(string path, byte[] contents, Func<bool>? stillWanted = null)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        // A unique name cannot be planted in advance and keeps concurrent writers apart.
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(contents);
                fs.Flush(flushToDisk: true);
            }

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (stillWanted?.Invoke() == false)
                    {
                        File.Delete(temp);
                        return;
                    }
                    File.Move(temp, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (attempt < 10 && ex is IOException or UnauthorizedAccessException)
                {
                    // A reader or a concurrent writer holds the destination for a moment.
                    Thread.Sleep(20 * attempt);
                }
            }
        }
        catch
        {
            try { File.Delete(temp); } catch { }
            throw;
        }
    }

    /// <summary>Deletes "&lt;file&gt;.&lt;guid&gt;.tmp" leftovers of a crash; fresh ones may belong to a write in progress and stay.</summary>
    /// <param name="pattern">Narrows it to our own files in a folder others write to as well.</param>
    public static void DeleteLeftovers(string directory, string pattern = "*.tmp")
    {
        try
        {
            var cutoff = DateTime.UtcNow - TimeSpan.FromMinutes(1);
            foreach (var temp in Directory.EnumerateFiles(directory, pattern))
            {
                var guid = Path.GetExtension(Path.GetFileNameWithoutExtension(temp)).TrimStart('.');
                if (!Guid.TryParseExact(guid, "N", out _) || File.GetLastWriteTimeUtc(temp) > cutoff) continue;
                try { File.Delete(temp); }
                catch (Exception ex) { Debug.WriteLine($"AtomicFile: could not delete '{temp}': {ex.Message}"); }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AtomicFile: could not look for leftovers in '{directory}': {ex.Message}");
        }
    }

    /// <summary>Keeps a copy of an unreadable state file before defaults are saved over it.</summary>
    public static void PreserveUnreadable(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            // Named by the file's write time, so reloading the same broken file (every few seconds) keeps a single copy.
            var stamp = File.GetLastWriteTimeUtc(path).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var copy = $"{path}.corrupt-{stamp}";
            if (!File.Exists(copy)) File.Copy(path, copy);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AtomicFile: could not keep a copy of '{path}': {ex.Message}");
        }
    }
}
