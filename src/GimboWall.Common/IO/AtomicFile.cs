using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace GimboWall.Common.IO;

/// <summary>
/// Writes state files without leaving them truncated. A crash or a concurrent write
/// during a plain <see cref="File.WriteAllText(string, string)"/> can leave a half
/// written JSON file behind, which silently discards every stored rule or setting.
/// Failures are thrown so the caller knows the content was not stored.
/// </summary>
public static class AtomicFile
{
    public static void WriteAllText(string path, string contents, Encoding? encoding = null)
    {
        var enc = encoding ?? new UTF8Encoding(false);
        WriteAllBytes(path, [.. enc.GetPreamble(), .. enc.GetBytes(contents)]);
    }

    public static void WriteAllBytes(string path, byte[] contents)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        // A unique name cannot be planted in advance by another account and keeps
        // concurrent writers from sharing one temporary file.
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

    /// <summary>
    /// Keeps a copy of a state file that could not be read, before the defaults that
    /// replace it are saved over it.
    /// </summary>
    public static void PreserveUnreadable(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            // Named after the file's own write time, so loading the same broken file
            // again (the service does it every few seconds) keeps a single copy.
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
