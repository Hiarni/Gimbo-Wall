using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Media;
using GimboWall.Common.IO;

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
    private static long _lastPlayTime = long.MinValue / 2;
    private static readonly object Lock = new();
    private static MediaPlayer? _mediaPlayer;
    private static SoundPlayer? _soundPlayer;

    public static void PlayPromptSound()
    {
        if (!App.Settings.PlaySoundOnPrompt)
            return;

        lock (Lock)
        {
            var now = Environment.TickCount64;
            if (now - _lastPlayTime < 350)
                return;
            _lastPlayTime = now;
        }

        PlayInternal(App.Settings.CustomSoundPath, App.Settings.PromptSound);
    }

    public static void PreviewSound(string? customPath, string? sound) => PlayInternal(customPath, sound);

    /// <summary>Largest own sound taken over; the elevated UI decodes it on every prompt.</summary>
    internal const int MaxCustomSoundBytes = 2 * 1024 * 1024;
    private const string CustomSoundName = "custom-sound";
    private static readonly string[] CustomSoundExtensions = [".wav", ".mp3"];

    /// <summary>
    /// Copies a picked WAV or MP3 of at most 2 MB into the admin-only data folder and returns the copy,
    /// so the elevated UI never decodes a file other accounts can swap or a share that may hang. Null when refused.
    /// </summary>
    public static string? ImportCustomSound(string source) => ImportCustomSound(source, DataFolderSecurity.DataDirectory);

    internal static string? ImportCustomSound(string source, string folder)
    {
        var ext = Path.GetExtension(source).ToLowerInvariant();
        if (!CustomSoundExtensions.Contains(ext)) return null;
        try
        {
            byte[] bytes;
            using (var input = File.OpenRead(source))
            {
                if (input.Length > MaxCustomSoundBytes) return null;
                bytes = new byte[input.Length];
                input.ReadExactly(bytes);
            }
            // The one played last may still hold the file that is replaced here.
            _mediaPlayer?.Close();
            var target = Path.Combine(folder, CustomSoundName + ext);
            AtomicFile.WriteAllBytes(target, bytes);
            foreach (var other in CustomSoundExtensions.Where(e => e != ext))
                File.Delete(Path.Combine(folder, CustomSoundName + other));
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The stored own sound only if it is the copy in the data folder; older settings and restored backups may point anywhere.</summary>
    public static string? TrustedCustomSound(string? path) => TrustedCustomSound(path, DataFolderSecurity.DataDirectory);

    internal static string? TrustedCustomSound(string? path, string folder) =>
        CustomSoundExtensions.Select(ext => Path.Combine(folder, CustomSoundName + ext))
            .FirstOrDefault(own => string.Equals(own, path, StringComparison.OrdinalIgnoreCase));

    private static void PlayInternal(string? storedPath, string? sound)
    {
        try
        {
            var customPath = TrustedCustomSound(storedPath);
            if (customPath != null && File.Exists(customPath))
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
                        _mediaPlayer?.Close();
                        _mediaPlayer = new MediaPlayer();
                        // Without Windows Media Player (Windows N, or removed as a feature) no MP3 plays: a prompt must not stay silent.
                        _mediaPlayer.MediaFailed += (_, _) => PlayBuiltIn(sound);
                        _mediaPlayer.Open(new Uri(customPath, UriKind.Absolute));
                        _mediaPlayer.Play();
                    }
                    catch { PlayBuiltIn(sound); }
                });
                return;
            }
        }
        catch { }
        PlayBuiltIn(sound);
    }

    private static void PlayBuiltIn(string? sound)
    {
        try { Play(new SoundPlayer(new MemoryStream(GetWav(sound)))); }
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
