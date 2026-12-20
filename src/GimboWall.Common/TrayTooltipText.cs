namespace GimboWall.Common;

/// <summary>Tray hover text: app name plus one segment, capped at 63 characters (what Windows shows), ellipsis included.</summary>
public static class TrayTooltipText
{
    public const int MaxLength = 63;

    public static string Format(string? segment)
    {
        string clean = segment?.Trim() ?? string.Empty;
        string text = clean.Length == 0 ? "Gimbo Wall" : $"Gimbo Wall · {clean}";
        return text.Length > MaxLength ? text[..(MaxLength - 1)] + "…" : text;
    }
}
