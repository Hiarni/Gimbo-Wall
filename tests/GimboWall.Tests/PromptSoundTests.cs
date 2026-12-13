using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class PromptSoundTests
{
    public static TheoryData<string> Tones => new(PromptSoundService.BuiltInSounds);

    [Theory]
    [MemberData(nameof(Tones))]
    public void EveryToneIsAnEmbeddedPcmWavThatIsNotSilent(string tone)
    {
        var wav = PromptSoundService.GetWav(tone);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(1, BitConverter.ToInt16(wav, 20)); // PCM, what SoundPlayer plays
        var samples = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 2)));
        Assert.InRange(samples.Max(), 3000, short.MaxValue);
    }

    [Fact]
    public void TonesSoundDifferentAndRetiredOrUnknownNamesFallBackToTheMarimba()
    {
        Assert.Equal("marimba", PromptSoundService.BuiltInSounds[0]);
        Assert.Equal("marimba", new GimboWall.Common.Settings.AppSettings().PromptSound);
        Assert.Equal(PromptSoundService.BuiltInSounds.Length,
            PromptSoundService.BuiltInSounds.Select(t => Convert.ToBase64String(PromptSoundService.GetWav(t))).Distinct().Count());
        foreach (var old in new[] { "chime", "duo", "drop", "glass", "pulse", "soft", "gone-in-a-later-version", null })
        {
            Assert.Equal("marimba", PromptSoundService.Normalize(old));
            Assert.Equal(PromptSoundService.GetWav("marimba"), PromptSoundService.GetWav(old));
        }
    }
}
