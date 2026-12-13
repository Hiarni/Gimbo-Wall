using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class PromptSoundTests
{
    public static TheoryData<string> Tones => new(PromptSoundService.BuiltInSounds);

    [Theory]
    [MemberData(nameof(Tones))]
    public void EveryToneIsAPlayableWavThatIsNotSilent(string tone)
    {
        var wav = PromptSoundService.GetWav(tone);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        var samples = Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + i * 2)));
        Assert.InRange(samples.Max(), 3000, short.MaxValue);
    }

    [Fact]
    public void TonesSoundDifferentAndAnUnknownNameFallsBackToTheChime()
    {
        Assert.Equal(PromptSoundService.BuiltInSounds.Length,
            PromptSoundService.BuiltInSounds.Select(t => Convert.ToBase64String(PromptSoundService.GetWav(t))).Distinct().Count());
        Assert.Equal(PromptSoundService.GetWav("chime"), PromptSoundService.GetWav("gone-in-a-later-version"));
        Assert.Equal(PromptSoundService.GetWav("chime"), PromptSoundService.GetWav(null));
    }
}
