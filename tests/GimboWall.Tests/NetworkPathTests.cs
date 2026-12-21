using GimboWall.UI.Converters;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>An offline share stalls file checks for the whole SMB timeout; the UI thread must never wait for one.</summary>
public class NetworkPathTests
{
    [Fact]
    public void IconsOfProgramsOnASharedFolderAreNotRead()
    {
        // The host does not exist: a read would take seconds before it fails.
        var icon = new PathToIconConverter().Convert(@"\\gimbo-wall-test-offline\share\app.exe", typeof(object), null!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Null(icon);
    }

    [Fact]
    public async Task RevealReportsAMissingProgramAndFolder()
    {
        Assert.False(await ShellFolderHelper.RevealAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "app.exe")));
        Assert.False(await ShellFolderHelper.RevealAsync(null));
    }
}
