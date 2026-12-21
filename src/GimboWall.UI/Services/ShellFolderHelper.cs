using System.Diagnostics;
using System.IO;

namespace GimboWall.UI.Services;

internal static class ShellFolderHelper
{
    /// <summary>Shows the program selected in its folder, or the folder when the file is gone. Off the UI thread: an
    /// offline network share stalls File.Exists for the whole SMB timeout. False when neither exists.</summary>
    public static Task<bool> RevealAsync(string? path) => Task.Run(() =>
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            if (File.Exists(path))
            {
                ShellOpen.Explorer($"/select,\"{path}\"");
                return true;
            }
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            ShellOpen.Explorer($"\"{dir}\"");
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ShellFolderHelper error: {ex.Message}");
            return false;
        }
    });

    /// <summary>Opens the containing folder off the UI thread, without /select: that takes seconds and can open duplicate windows.</summary>
    public static void OpenFolderAndSelect(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        Task.Run(() =>
        {
            try
            {
                var dir = File.Exists(path) ? Path.GetDirectoryName(path) : (Directory.Exists(path) ? path : null);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                ShellOpen.Explorer($"\"{dir}\"");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ShellFolderHelper error: {ex.Message}");
            }
        });
    }
}

