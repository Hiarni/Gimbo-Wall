using System.IO;

namespace GimboWall.Common.IO;

public static class NetworkPath
{
    /// <summary>A share, also behind a drive letter: reading it keeps a NAS awake, and an offline one stalls the caller.</summary>
    public static bool IsRemote(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
        try { return Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType == DriveType.Network; }
        catch { return false; }
    }
}
