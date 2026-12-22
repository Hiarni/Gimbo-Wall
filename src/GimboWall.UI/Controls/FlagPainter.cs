using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Rect = System.Windows.Rect;

namespace GimboWall.UI.Controls;

/// <summary>Flags from flag-icons (MIT, Assets/Flags/LICENSE.txt), rendered to 60x40 PNGs and embedded as Flags.&lt;code&gt;.png.</summary>
internal static class FlagPainter
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private const double W = 60;
    private const double H = 40;

    public static ImageSource? Create(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso) || iso.Trim().Length != 2) return null;
        iso = iso.Trim().ToLowerInvariant();
        if (iso[0] is < 'a' or > 'z' || iso[1] is < 'a' or > 'z') return null;
        if (iso == "uk") iso = "gb";
        lock (Cache)
        {
            if (Cache.TryGetValue(iso, out var hit)) return hit;
            DrawingImage? img = null;
            if (Load(iso) is { } bitmap)
            {
                img = new DrawingImage(Draw(bitmap));
                img.Freeze();
            }
            Cache[iso] = img;
            return img;
        }
    }

    private static BitmapImage? Load(string iso)
    {
        using var stream = typeof(FlagPainter).Assembly.GetManifestResourceStream($"Flags.{iso}.png");
        if (stream == null) return null;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static Drawing Draw(ImageSource bitmap)
    {
        var dg = new DrawingGroup();
        using (var ctx = dg.Open())
        {
            var clip = new RectangleGeometry(new Rect(0, 0, W, H), 3, 3);
            ctx.PushClip(clip);
            ctx.DrawImage(bitmap, new Rect(0, 0, W, H));
            ctx.Pop();
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 1), clip);
        }
        dg.Freeze();
        return dg;
    }
}
