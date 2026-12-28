namespace GimboWall.Common;

/// <summary>
/// A clock set far ahead by mistake makes everything recorded look older than 30 days: nothing is deleted by age until it is right again.
/// shortcut: compares with the start of the app, so a clock already wrong then goes unnoticed; Windows usually corrects that by itself.
/// </summary>
public static class ClockGuard
{
    private static readonly DateTime StartedAt = DateTime.Now;
    private static readonly long StartTick = Environment.TickCount64;
    private const long Never = -1;
    private static readonly long TrustAfterMs = (long)TimeSpan.FromDays(1).TotalMilliseconds;
    private static long _aheadSince = Never; // uptime

    /// <summary>Remembers the time; called once at the start.</summary>
    public static void Start() => _ = StartTick;

    public static bool IsFarAhead(DateTime now) => IsFarAhead(now, StartedAt, Environment.TickCount64 - StartTick, ref _aheadSince);

    /// <summary>
    /// Two days of tolerance: a journey across time zones is no mistake. The uptime also counts while the PC sleeps.
    /// After a day the new time is believed: then the clock was behind at the start, and has been set right.
    /// </summary>
    internal static bool IsFarAhead(DateTime now, DateTime startedAt, long uptimeMs, ref long aheadSinceMs)
    {
        if (now - startedAt <= TimeSpan.FromMilliseconds(uptimeMs) + TimeSpan.FromDays(2))
        {
            aheadSinceMs = Never;
            return false;
        }
        if (aheadSinceMs == Never) aheadSinceMs = uptimeMs;
        return uptimeMs - aheadSinceMs < TrustAfterMs;
    }
}
