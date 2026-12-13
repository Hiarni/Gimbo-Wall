using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;

namespace GimboWall.UI.Services;

public static class PromptSoundService
{
    /// <summary>Built-in tones (setting value, name key) in the order the settings list shows them; the first is the default.</summary>
    public static readonly (string Key, string NameKey)[] Tones =
    [
        ("chime", "Sound_chime"), ("duo", "Sound_duo"), ("drop", "Sound_drop"),
        ("glass", "Sound_glass"), ("pulse", "Sound_pulse"), ("soft", "Sound_soft"),
    ];

    public static readonly string[] BuiltInSounds = Tones.Select(t => t.Key).ToArray();

    private static readonly Dictionary<string, byte[]> Cache = new();
    private static DateTime _lastPlayTime = DateTime.MinValue;
    private static readonly object Lock = new();
    private static MediaPlayer? _mediaPlayer;

    public static void PlayPromptSound()
    {
        if (!App.Settings.PlaySoundOnPrompt)
            return;

        lock (Lock)
        {
            var now = DateTime.UtcNow;
            if ((now - _lastPlayTime).TotalMilliseconds < 350)
                return;
            _lastPlayTime = now;
        }

        PlayInternal(App.Settings.CustomSoundPath, App.Settings.PromptSound);
    }

    public static void PreviewSound(string? customPath, string? sound) => PlayInternal(customPath, sound);

    private static void PlayInternal(string? customPath, string? sound)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath))
            {
                var ext = Path.GetExtension(customPath).ToLowerInvariant();
                if (ext == ".wav")
                {
                    using var player = new SoundPlayer(customPath);
                    player.Play();
                    return;
                }

                // MP3 or other media supported by WPF MediaPlayer
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        _mediaPlayer ??= new MediaPlayer();
                        _mediaPlayer.Open(new Uri(customPath, UriKind.Absolute));
                        _mediaPlayer.Play();
                    }
                    catch { }
                });
                return;
            }

            using var ms = new MemoryStream(GetWav(sound));
            using var defaultPlayer = new SoundPlayer(ms);
            defaultPlayer.Play();
        }
        catch { }
    }

    internal static byte[] GetWav(string? sound)
    {
        var key = Array.IndexOf(BuiltInSounds, sound) >= 0 ? sound! : BuiltInSounds[0];
        lock (Cache)
        {
            if (!Cache.TryGetValue(key, out var wav))
                Cache[key] = wav = Render(NotesFor(key));
            return wav;
        }
    }

    // A tone is a few sine notes; From/To differ for a pitch glide. Decay is the exponential fade per second.
    private readonly record struct Note(double Start, double Length, double From, double To, double Amp, double Decay);

    private static Note[] NotesFor(string key) => key switch
    {
        "duo" => [new(0, 0.30, 1318.5, 1318.5, 0.55, 9), new(0.13, 0.45, 1046.5, 1046.5, 0.55, 7)],
        "drop" => [new(0, 0.22, 1700, 650, 0.8, 13)],
        "glass" => [new(0, 0.75, 2093, 2093, 0.45, 5), new(0, 0.75, 3136, 3136, 0.22, 6.5), new(0, 0.5, 4186, 4186, 0.1, 9)],
        "pulse" => [new(0, 0.09, 880, 880, 0.6, 18), new(0.15, 0.09, 880, 880, 0.6, 18)],
        "soft" => [new(0, 0.6, 523.25, 523.25, 0.5, 5), new(0.02, 0.6, 783.99, 783.99, 0.3, 6)],
        _ => [new(0, 0.35, 1046.5, 1046.5, 0.55, 7.5), new(0, 0.35, 1567.98, 1567.98, 0.30, 7.5), new(0, 0.35, 523.25, 523.25, 0.15, 7.5)],
    };

    private static byte[] Render(Note[] notes)
    {
        const int sampleRate = 44100;
        var total = notes.Max(n => n.Start + n.Length);
        int numSamples = (int)(sampleRate * total);
        var mix = new double[numSamples];

        foreach (var n in notes)
        {
            int first = (int)(n.Start * sampleRate);
            int count = Math.Min((int)(n.Length * sampleRate), numSamples - first);
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / sampleRate;
                double attack = Math.Min(1.0, t / 0.012);
                double release = Math.Min(1.0, (n.Length - t) / 0.02); // fade the tail so it ends without a click
                double freq = n.From * Math.Pow(n.To / n.From, t / n.Length);
                phase += 2 * Math.PI * freq / sampleRate;
                mix[first + i] += n.Amp * Math.Sin(phase) * attack * release * Math.Exp(-n.Decay * t);
            }
        }

        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);
        writer.Write("RIFF"u8);
        writer.Write(36 + numSamples * 2);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);            // PCM header size
        writer.Write((short)1);      // PCM
        writer.Write((short)1);      // mono
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2); // byte rate
        writer.Write((short)2);      // block align
        writer.Write((short)16);     // bits per sample
        writer.Write("data"u8);
        writer.Write(numSamples * 2);
        foreach (var s in mix)
            writer.Write((short)Math.Clamp(s * 22000, short.MinValue, short.MaxValue));
        return ms.ToArray();
    }
}
