using System.Diagnostics;
using System.IO;

namespace GimboWall.UI.Services;

internal static class ShellFolderHelper
{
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

