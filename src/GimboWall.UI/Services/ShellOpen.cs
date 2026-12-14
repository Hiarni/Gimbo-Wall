using System.Diagnostics;
using System.IO;

namespace GimboWall.UI.Services;

/// <summary>
/// Opens web links, files and folders through Explorer. Gimbo Wall runs elevated, and whatever
/// ShellExecute starts from here (a per-user handler a program without admin rights may have set)
/// would inherit administrator rights; the running desktop Explorer takes the request over and
/// starts the handler with the user's normal rights.
/// </summary>
public static class ShellOpen
{
    /// <summary>Only http and https links are opened. Never throws; false when nothing was started.</summary>
    public static bool Url(string? url)
    {
        if (!IsWebUrl(url, out var uri)) return false;
        try
        {
            Explorer($"\"{uri.AbsoluteUri}\"");
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ShellOpen: could not open '{url}': {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Starts Explorer by its full path, never through a handler lookup, with raw arguments:
    /// a quoted path opens it, <c>/select,"path"</c> shows it in its folder. Throws like Process.Start.
    /// </summary>
    public static void Explorer(string arguments) =>
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), arguments) { UseShellExecute = false })?.Dispose();

    // AbsoluteUri escapes quotes and spaces, so the link stays one argument.
    internal static bool IsWebUrl(string? url, out Uri uri) =>
        Uri.TryCreate(url, UriKind.Absolute, out uri!) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
