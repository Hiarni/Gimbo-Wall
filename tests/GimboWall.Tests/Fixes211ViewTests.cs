using GimboWall.Common.Geo;
using GimboWall.UI.Dialogs;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class Fixes211ViewTests
{
    [Fact]
    public void WidgetClampUsesTheRenderedSizeBecauseSizeToContentLeavesHeightNaN()
    {
        Assert.Equal(180, FloatingTrafficWidget.Extent(180, double.NaN));
        Assert.Equal(330, FloatingTrafficWidget.Extent(0, 330));
        Assert.Equal(0, FloatingTrafficWidget.Extent(0, double.NaN));
    }

    [Theory]
    [InlineData(true, false, true, false, false)] // fresh tables: nothing
    [InlineData(true, false, false, false, true)] // IPv6 failed once: only IPv6 again
    [InlineData(true, true, true, true, true)]    // stale: both
    [InlineData(false, false, true, true, true)]  // no IPv4: both
    public void GeoDownloadsRetryAMissingIpv6TableWhileIpv4IsFresh(bool v4Ok, bool stale, bool v6Ok, bool v4, bool v6) =>
        Assert.Equal((v4, v6), GeoCountry.Downloads(v4Ok, stale, v6Ok));

    [Fact]
    public void OwnSoundIsCopiedIntoTheDataFolderAndOnlyThatCopyIsTrusted()
    {
        var root = Path.Combine(Path.GetTempPath(), "gw-sound-" + Guid.NewGuid().ToString("N"));
        var data = Path.Combine(root, "data");
        Directory.CreateDirectory(root);
        try
        {
            var wav = Path.Combine(root, "ding.wav");
            File.WriteAllBytes(wav, [1, 2, 3]);
            var copy = PromptSoundService.ImportCustomSound(wav, data);
            Assert.Equal(Path.Combine(data, "custom-sound.wav"), copy);
            Assert.Equal([1, 2, 3], File.ReadAllBytes(copy!));
            Assert.Equal(copy, PromptSoundService.TrustedCustomSound(copy, data));
            Assert.Null(PromptSoundService.TrustedCustomSound(wav, data));
            Assert.Null(PromptSoundService.TrustedCustomSound(@"\\host\share\custom-sound.wav", data));
            Assert.Null(PromptSoundService.TrustedCustomSound(null, data));

            // A new pick replaces the old copy instead of leaving it behind.
            var mp3 = Path.Combine(root, "tone.mp3");
            File.WriteAllBytes(mp3, [4]);
            Assert.Equal(Path.Combine(data, "custom-sound.mp3"), PromptSoundService.ImportCustomSound(mp3, data));
            Assert.False(File.Exists(copy));

            var big = Path.Combine(root, "big.wav");
            File.WriteAllBytes(big, new byte[PromptSoundService.MaxCustomSoundBytes + 1]);
            Assert.Null(PromptSoundService.ImportCustomSound(big, data));
            var other = Path.Combine(root, "clip.wma");
            File.WriteAllBytes(other, [5]);
            Assert.Null(PromptSoundService.ImportCustomSound(other, data));
            Assert.Null(PromptSoundService.ImportCustomSound(Path.Combine(root, "missing.wav"), data));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
