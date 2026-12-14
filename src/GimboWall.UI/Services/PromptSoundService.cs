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
        ("marimba", "Sound_marimba"), ("kalimba", "Sound_kalimba"), ("crystal", "Sound_crystal"),
        ("rhodes", "Sound_rhodes"), ("harp", "Sound_harp"), ("rise", "Sound_rise"),
        ("bubble", "Sound_bubble"), ("sonar", "Sound_sonar"), ("bell", "Sound_bell"), ("knock", "Sound_knock"),
    ];

    public static readonly string[] BuiltInSounds = Tones.Select(t => t.Key).ToArray();

    /// <summary>The built-in tone a stored value plays; unknown or retired names (chime, glass …) give the default.</summary>
    public static string Normalize(string? sound) => Array.IndexOf(BuiltInSounds, sound) >= 0 ? sound! : BuiltInSounds[0];

    private static readonly Dictionary<string, byte[]> Cache = new();
    private static DateTime _lastPlayTime = DateTime.MinValue;
    private static readonly object Lock = new();
    private static MediaPlayer? _mediaPlayer;
    private static SoundPlayer? _soundPlayer;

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
                    Play(new SoundPlayer(customPath));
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

            Play(new SoundPlayer(new MemoryStream(GetWav(sound))));
        }
        catch { }
    }

    /// <summary>SoundPlayer plays asynchronously from its own buffer, so it stays alive until the next sound replaces it.</summary>
    private static void Play(SoundPlayer player)
    {
        lock (Lock)
        {
            var previous = _soundPlayer;
            _soundPlayer = player;
            player.Play();
            previous?.Dispose();
        }
    }

    /// <summary>The WAV bytes of a built-in tone, embedded in the program so single-file builds carry them.</summary>
    internal static byte[] GetWav(string? sound)
    {
        var key = Normalize(sound);
        lock (Cache)
        {
            if (!Cache.TryGetValue(key, out var wav))
            {
                using var stream = typeof(PromptSoundService).Assembly.GetManifestResourceStream($"Sounds.{key}.wav")
                    ?? throw new InvalidOperationException($"Missing sound resource {key}");
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                Cache[key] = wav = ms.ToArray();
            }
            return wav;
        }
    }
}
