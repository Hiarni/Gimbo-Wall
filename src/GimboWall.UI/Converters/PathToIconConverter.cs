using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GimboWall.Common.IO;

namespace GimboWall.UI.Converters;

public sealed class PathToIconConverter : IValueConverter
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Lock = new();

    public static event Action<string>? IconChanged;

    /// <summary>The Windows kernel has no file to take an icon from: a screen in a gray that reads on every theme.</summary>
    private static readonly ImageSource SystemIcon = CreateSystemIcon();

    private static ImageSource CreateSystemIcon()
    {
        var pen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x8A, 0x95, 0xA8)), 1.6)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
        };
        // The two bare points keep the 24 x 24 frame.
        var image = new DrawingImage(new GeometryDrawing(null, pen, Geometry.Parse(
            "M 0,0 M 24,24 M 4,4 H 20 A 1.5,1.5 0 0 1 21.5,5.5 V 15 A 1.5,1.5 0 0 1 20,16.5 H 4 A 1.5,1.5 0 0 1 2.5,15 V 5.5 A 1.5,1.5 0 0 1 4,4 Z M 12,16.5 V 20 M 8,20 H 16")));
        image.Freeze();
        return image;
    }

    public object? Convert(object value, Type _, object __, CultureInfo ___)
    {
        if (value is not string path || string.IsNullOrWhiteSpace(path) || NetworkPath.IsRemote(path)) return null;
        if (path.Equals(Services.ProcessBandwidthService.SystemName, StringComparison.OrdinalIgnoreCase)) return SystemIcon;
        lock (Lock)
        {
            if (Cache.TryGetValue(path, out var c)) return c;
        }

        var (img, _) = ExtractIconWithHash(path);
        Remember(path, img);
        return img;
    }

    public static void Prewarm(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || NetworkPath.IsRemote(path)) continue;
            lock (Lock)
            {
                if (Cache.ContainsKey(path)) continue;
            }

            var (img, _) = ExtractIconWithHash(path);
            Remember(path, img);
        }
    }

    /// <summary>A file that is not there is asked for again: its drive may be unlocked or plugged in later.</summary>
    private static void Remember(string path, ImageSource? img)
    {
        if (img == null && !File.Exists(path)) return;
        lock (Lock) Cache[path] = img;
    }

    public static void UpdateCache(string path, ImageSource? image, bool notify = true)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        lock (Lock)
        {
            Cache[path] = image;
        }

        if (notify)
        {
            IconChanged?.Invoke(path);
        }
    }

    public static (ImageSource? Image, string? Hash) ExtractIconWithHash(string path)
    {
        try
        {
            if (!File.Exists(path)) return (null, null);
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon == null) return (null, null);
            using var bmp = icon.ToBitmap();
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            var bytes = ms.ToArray();

            var hashBytes = SHA256.HashData(bytes);
            var hashStr = System.Convert.ToHexString(hashBytes);

            ms.Position = 0;
            var img = new BitmapImage();
            img.BeginInit();
            img.StreamSource = ms;
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();

            return (img, hashStr);
        }
        catch
        {
            return (null, null);
        }
    }

    public object ConvertBack(object value, Type _, object __, CultureInfo ___) => throw new NotSupportedException();
}
