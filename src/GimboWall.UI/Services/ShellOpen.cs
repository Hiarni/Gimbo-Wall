using System.Diagnostics;
using System.IO;

namespace GimboWall.UI.Services;

/// <summary>
/// Opens web links through Explorer. Gimbo Wall runs elevated, and a browser started by
/// ShellExecute from here would inherit administrator rights; the running desktop Explorer
/// takes the link over and starts the browser with the user's normal rights.
/// </summary>
public static class ShellOpen
{
    /// <summary>Only http and https links are opened. Never throws; false when nothing was started.</summary>
    public static bool Url(string? url)
    {
        if (!IsWebUrl(url, out var uri)) return false;
        try
        {
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using var started = Process.Start(new ProcessStartInfo(explorer, $"\"{uri.AbsoluteUri}\"") { UseShellExecute = false });
            return started != null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"ShellOpen: could not open '{url}': {ex.Message}");
            return false;
        }
    }

    // AbsoluteUri escapes quotes and spaces, so the link stays one argument.
    internal static bool IsWebUrl(string? url, out Uri uri) =>
        Uri.TryCreate(url, UriKind.Absolute, out uri!) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
