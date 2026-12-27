using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using GimboWall.Common.I18n;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;
using Pen = System.Windows.Media.Pen;
using FlowDirection = System.Windows.FlowDirection;

namespace GimboWall.UI.Views;

/// <summary>Stacked bars per hour or day: allowed and blocked connections, or received and sent bytes.</summary>
public sealed class TimelineChart : FrameworkElement
{
    // New buckets under a resting mouse: the next move rebuilds the tooltip instead of keeping the old bar's numbers.
    public static readonly DependencyProperty BucketsProperty = DependencyProperty.Register(nameof(Buckets), typeof(IReadOnlyList<TimelineBucket>), typeof(TimelineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((TimelineChart)d).SetHover(-1)));
    public static readonly DependencyProperty HourlyProperty = Register(nameof(Hourly), typeof(bool), false);
    public static readonly DependencyProperty VolumeProperty = Register(nameof(Volume), typeof(bool), false);
    public static readonly DependencyProperty AllowedBrushProperty = Register(nameof(AllowedBrush), typeof(Brush), null);
    public static readonly DependencyProperty BlockedBrushProperty = Register(nameof(BlockedBrush), typeof(Brush), null);
    public static readonly DependencyProperty AxisBrushProperty = Register(nameof(AxisBrush), typeof(Brush), null);

    private static DependencyProperty Register(string name, Type type, object? fallback) =>
        DependencyProperty.Register(name, type, typeof(TimelineChart), new FrameworkPropertyMetadata(fallback, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<TimelineBucket>? Buckets { get => (IReadOnlyList<TimelineBucket>?)GetValue(BucketsProperty); set => SetValue(BucketsProperty, value); }
    public bool Hourly { get => (bool)GetValue(HourlyProperty); set => SetValue(HourlyProperty, value); }
    /// <summary>The bars are bytes: labelled as such, and a click has no connections to show.</summary>
    public bool Volume { get => (bool)GetValue(VolumeProperty); set => SetValue(VolumeProperty, value); }
    public Brush? AllowedBrush { get => (Brush?)GetValue(AllowedBrushProperty); set => SetValue(AllowedBrushProperty, value); }
    public Brush? BlockedBrush { get => (Brush?)GetValue(BlockedBrushProperty); set => SetValue(BlockedBrushProperty, value); }
    public Brush? AxisBrush { get => (Brush?)GetValue(AxisBrushProperty); set => SetValue(AxisBrushProperty, value); }

    private const double BottomAxis = 18, TopPad = 6;
    private double LeftAxis => Volume ? 56 : 34; // "1023,9 MB"
    private int _hover = -1;
    private readonly System.Windows.Controls.ToolTip _tip = new();

    /// <summary>A bar with events was clicked: start (inclusive) and end (exclusive) of its hour or day.</summary>
    public event Action<DateTime, DateTime>? RangeClicked;

    public TimelineChart()
    {
        ToolTip = _tip;
        System.Windows.Controls.ToolTipService.SetIsEnabled(this, false);
    }

    /// <summary>The tip only over a bar: elsewhere (the axis, another period) it would still show the last bar's numbers.</summary>
    private void SetHover(int index)
    {
        _hover = index;
        System.Windows.Controls.ToolTipService.SetIsEnabled(this, index >= 0);
    }

    /// <summary>The time window of a bar: one hour or one day from its start.</summary>
    public static (DateTime From, DateTime To) RangeOf(TimelineBucket b, bool hourly) => (b.Start, hourly ? b.Start.AddHours(1) : b.Start.AddDays(1));

    private static bool HasEvents(TimelineBucket b) => b.Allowed + b.Blocked > 0;

    /// <summary>Only a chart whose clicks are handled (statistics, not the rule dialog) invites a click.</summary>
    private bool IsClickable(TimelineBucket b) => RangeClicked != null && !Volume && HasEvents(b);

    private Rect Plot => new(LeftAxis, TopPad, Math.Max(0, ActualWidth - LeftAxis), Math.Max(0, ActualHeight - TopPad - BottomAxis));

    /// <summary>Even, so the line at half height stands for a whole number.</summary>
    internal static long ScaleTop(long highest) => Math.Max(2, highest + highest % 2);

    protected override void OnRender(DrawingContext dc)
    {
        // Transparent fill so the whole area takes the mouse for the tooltips.
        dc.DrawRectangle(System.Windows.Media.Brushes.Transparent, null, new Rect(RenderSize));
        var buckets = Buckets;
        if (buckets == null || buckets.Count == 0 || ActualWidth < LeftAxis + 10) return;

        var plot = Plot;
        var max = ScaleTop(buckets.Max(b => b.Allowed + b.Blocked));
        var axis = AxisBrush ?? System.Windows.Media.Brushes.Gray;
        // Not frozen: freezing the pen would freeze the shared theme brush, which ThemeManager recolors in place.
        var gridPen = new Pen(axis, 1) { DashStyle = new DashStyle(new double[] { 2, 3 }, 0) };
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // Grid at 0, half and the top, labelled on the left.
        dc.PushOpacity(0.35);
        foreach (var f in new[] { 0.0, 0.5, 1.0 })
        {
            var y = Math.Round(plot.Bottom - f * plot.Height) + 0.5;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }
        dc.Pop();
        foreach (var f in new[] { 0.5, 1.0 })
        {
            var text = Text(Amount((long)(max * f)), axis, typeface, dpi);
            dc.DrawText(text, new Point(LeftAxis - 6 - text.Width, plot.Bottom - f * plot.Height - text.Height / 2));
        }

        var slot = plot.Width / buckets.Count;
        var barWidth = Math.Max(1, Math.Min(28, slot * 0.68));
        var labelEvery = Math.Max(1, (int)Math.Ceiling(buckets.Count / Math.Max(1, plot.Width / 64)));
        for (int i = 0; i < buckets.Count; i++)
        {
            var b = buckets[i];
            var x = plot.Left + i * slot + (slot - barWidth) / 2;
            if (i == _hover)
            {
                dc.PushOpacity(0.12);
                dc.DrawRoundedRectangle(axis, null, new Rect(plot.Left + i * slot, plot.Top, slot, plot.Height), 4, 4);
                dc.Pop();
            }

            var allowedH = plot.Height * b.Allowed / max;
            var blockedH = plot.Height * b.Blocked / max;
            if (allowedH > 0)
                dc.DrawRoundedRectangle(AllowedBrush, null, new Rect(x, plot.Bottom - allowedH, barWidth, allowedH), 2, 2);
            if (blockedH > 0)
                dc.DrawRoundedRectangle(BlockedBrush, null, new Rect(x, plot.Bottom - allowedH - blockedH, barWidth, blockedH), 2, 2);

            if (i % labelEvery == 0)
            {
                var label = Text(Label(b.Start, buckets.Count), axis, typeface, dpi);
                var lx = Math.Min(plot.Left + i * slot + slot / 2 - label.Width / 2, ActualWidth - label.Width);
                dc.DrawText(label, new Point(Math.Max(plot.Left, lx), plot.Bottom + 4));
            }
        }
    }

    private string Amount(long value) => Volume ? Services.NetworkSpeedService.FormatBytes(value) : value.ToString("N0", LogStats.UiCulture);

    private string Label(DateTime start, int count) => Hourly
        ? start.ToString("HH:mm", LogStats.UiCulture)
        : start.ToString(count <= 7 ? "ddd" : Strings.Current == Lang.De ? "d.M." : "M/d", LogStats.UiCulture);

    private static FormattedText Text(string s, Brush brush, Typeface typeface, double dpi) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 10.5, brush, dpi);

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var buckets = Buckets;
        var plot = Plot;
        var index = -1;
        if (buckets is { Count: > 0 } && plot.Width > 0)
        {
            var x = e.GetPosition(this).X - plot.Left;
            index = x < 0 ? -1 : Math.Min(buckets.Count - 1, (int)(x / (plot.Width / buckets.Count)));
        }
        if (index == _hover) return;
        SetHover(index);
        if (index >= 0) _tip.Content = Tip(buckets![index]);
        Cursor = index >= 0 && IsClickable(buckets![index]) ? System.Windows.Input.Cursors.Hand : null;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(-1);
        Cursor = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (Buckets is not { } buckets || _hover < 0 || _hover >= buckets.Count || Volume || !HasEvents(buckets[_hover])) return;
        var (from, to) = RangeOf(buckets[_hover], Hourly);
        RangeClicked?.Invoke(from, to);
    }

    private string Tip(TimelineBucket b)
    {
        var when = Hourly
            ? $"{b.Start.ToString("HH:mm", LogStats.UiCulture)}–{b.Start.AddHours(1).ToString("HH:mm", LogStats.UiCulture)}"
            : b.Start.ToString("D", LogStats.UiCulture);
        var tip = $"{when}\n{(Volume ? $"↓ {Amount(b.Allowed)} · ↑ {Amount(b.Blocked)}" : Strings.T("StatsTimelineTip", b.Allowed, b.Blocked))}";
        return IsClickable(b) ? $"{tip}\n{Strings.T("StatsTimelineClick")}" : tip;
    }
}
