using GimboWall.UI.Converters;

namespace GimboWall.Tests;

public class PathToIconConverterTests
{
    /// <summary>A mapped drive letter of an offline share stalled the window like a \\ path, which alone was skipped.</summary>
    [Fact]
    public void SharesAreSkippedAlsoBehindADriveLetter()
    {
        Assert.True(PathToIconConverter.IsRemote(@"\\server\share\app.exe"));
        Assert.False(PathToIconConverter.IsRemote(Environment.ProcessPath!));
        if (DriveInfo.GetDrives().FirstOrDefault(d => d.DriveType == DriveType.Network) is { } mapped)
            Assert.True(PathToIconConverter.IsRemote(Path.Combine(mapped.Name, "app.exe")));
    }
}
