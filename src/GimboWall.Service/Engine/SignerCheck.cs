using System.Collections.Concurrent;
using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Service.Engine;

/// <summary>Run by both app and service, so a swapped program loses its allow whichever holds the engine.</summary>
public static class SignerCheck
{
    public enum Change { None, Remember, Revoke }

    /// <summary>Signer then and now (null = unsigned or never seen): a lost or changed signature revokes, a first or new one is only remembered.</summary>
    public static Change Evaluate(string? lastKnown, string? current)
    {
        if (string.Equals(lastKnown, current, StringComparison.OrdinalIgnoreCase)) return Change.None;
        return lastKnown == null ? Change.Remember : Change.Revoke;
    }

    /// <summary>Unsigned program in a writable folder: the first hash is remembered, any other revokes; signed later counts as other too, anyone can buy a certificate.</summary>
    public static Change EvaluateContent(string? lastKnownHash, string currentHash) =>
        lastKnownHash == null ? Change.Remember
        : string.Equals(lastKnownHash, currentHash, StringComparison.OrdinalIgnoreCase) ? Change.None : Change.Revoke;

    /// <summary>How long a checked file in a writable folder may stay unreadable: a short lock is a scan or an update,
    /// a long one a swapped program locking its own file against every check.</summary>
    public static readonly TimeSpan UnreadableLimit = TimeSpan.FromMinutes(10);
    // Checks run every 30 to 60 seconds: a longer gap (sleep, the other host checking) starts the wait over.
    private static readonly TimeSpan UnreadableGap = TimeSpan.FromMinutes(3);
    private static readonly ConcurrentDictionary<string, (DateTime First, DateTime Last)> UnreadableSince = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Remembers a first signer in <paramref name="rule"/>; returns the notice text when the allow was withdrawn.</summary>
    public static string? Run(ref AppRule rule, FirewallService svc, NotificationStore notifications, DateTime? nowUtc = null)
    {
        // Only allows are at stake; a rewritten rule keeps the signer known before (FirewallService).
        if (rule.EffectiveOutboundVerdict != Verdict.Allow && rule.EffectiveInboundVerdict != Verdict.Allow)
        {
            UnreadableSince.TryRemove(rule.AppPath, out _);
            return null;
        }

        // The signature cache is keyed on the file's USN, so this hashes the file only after it changed.
        var keyBefore = AppIdentity.TryGetChangeKey(rule.AppPath);
        var sig = AppIdentity.TryGetSignature(rule.AppPath);
        if (sig is not { } s) return WhileUnreadable(rule, svc, notifications, nowUtc ?? DateTime.UtcNow);
        // Signed without a readable signer: no verdict either way.
        if (s.Signed && string.IsNullOrEmpty(s.Publisher))
        {
            UnreadableSince.TryRemove(rule.AppPath, out _);
            return null;
        }
        var current = s.Signed ? s.Publisher : null;

        // shortcut: the first hash is taken at the first check after the allow (up to a minute later), not at the click; pinning it there needs every allow path to hash.
        // The folder's permissions are read only here: a signed program needs no content pin.
        if (rule.LastKnownSigner == null && !SecureLocation.IsSecure(rule.AppPath))
        {
            if (AppIdentity.TryGetFileHash(rule.AppPath) is not { } hash) return WhileUnreadable(rule, svc, notifications, nowUtc ?? DateTime.UtcNow);
            UnreadableSince.TryRemove(rule.AppPath, out _);
            switch (EvaluateContent(rule.LastKnownHash, hash))
            {
                case Change.Remember:
                    rule = rule with { LastKnownHash = hash, LastKnownSigner = current };
                    svc.Store.UpdateMetadata(rule);
                    return null;
                case Change.Revoke:
                    if (!svc.RevokeAllow(rule.AppPath)) return null;
                    var swapped = Strings.T("NotifAppFileSwappedDesc", rule.DisplayName);
                    notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, swapped);
                    return swapped;
            }
        }

        UnreadableSince.TryRemove(rule.AppPath, out _);
        if (Evaluate(rule.LastKnownSigner, current) != Change.Revoke)
        {
            // The content goes with the signer, for the day its certificate runs out. Only when the file stayed the same around
            // both reads: a swap in between would have its own hash remembered as the signed one.
            var content = current != null && keyBefore is { Usn: not 0 } && AppIdentity.TryGetFileHash(rule.AppPath) is { } h
                && AppIdentity.TryGetChangeKey(rule.AppPath) == keyBefore ? h : rule.LastKnownHash;
            if (rule.LastKnownSigner != current || rule.LastKnownHash != content)
            {
                rule = rule with { LastKnownSigner = current, LastKnownHash = content };
                svc.Store.UpdateMetadata(rule);
            }
            return null;
        }
        // Signed without a timestamp, the unchanged file reads as unsigned once the certificate ran out: no swap.
        // The same file around both reads: else a swapped one judged unsigned could be put back for the hash alone.
        if (rule.LastKnownHash != null && keyBefore is { Usn: not 0 }
            && string.Equals(rule.LastKnownHash, AppIdentity.TryGetFileHash(rule.AppPath), StringComparison.OrdinalIgnoreCase)
            && AppIdentity.TryGetChangeKey(rule.AppPath) == keyBefore) return null;
        if (!svc.RevokeAllow(rule.AppPath)) return null;
        var msg = Strings.T("NotifAppSignerChangedDesc", rule.DisplayName, rule.LastKnownSigner!, current ?? Strings.T("Unsigned"));
        notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, msg);
        return msg;
    }

    /// <summary>No verdict while the file cannot be read, unless a checked file in a writable folder stays locked past
    /// <see cref="UnreadableLimit"/>: then the allow goes as for a swapped file.</summary>
    private static string? WhileUnreadable(AppRule rule, FirewallService svc, NotificationStore notifications, DateTime nowUtc)
    {
        // A missing file is an uninstalled program, not a swap; a never-checked one has nothing to compare against. Only a lock
        // or a denied read counts: an encrypted file, a cloud placeholder offline or a broken catalog service is no swap.
        if ((rule.LastKnownSigner == null && rule.LastKnownHash == null) || SecureLocation.IsSecure(rule.AppPath) || !IsLockedAgainstReading(rule.AppPath))
        {
            UnreadableSince.TryRemove(rule.AppPath, out _);
            return null;
        }
        var span = UnreadableSince.AddOrUpdate(rule.AppPath, (nowUtc, nowUtc),
            (_, s) => nowUtc - s.Last > UnreadableGap ? (nowUtc, nowUtc) : (s.First, nowUtc));
        if (nowUtc - span.First < UnreadableLimit) return null;
        UnreadableSince.TryRemove(rule.AppPath, out _);
        if (!svc.RevokeAllow(rule.AppPath)) return null;
        var swapped = Strings.T("NotifAppFileSwappedDesc", rule.DisplayName);
        notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, swapped);
        return swapped;
    }

    /// <summary>True when the file cannot be read to its end: a sharing lock, a byte-range lock (only a read reports it) or a
    /// denied read. Not for an encrypted file (EFS, unreadable without the user's key) or any other failure.</summary>
    private static bool IsLockedAgainstReading(string path)
    {
        try
        {
            // The share mode of the real checks (AppIdentity): a handle that writes or deletes shuts them out, so it counts too.
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            probe.CopyTo(Stream.Null);
            return false;
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 32 or 33) { return true; }
        // The app runs elevated: Administrators and SYSTEM read every profile, so a denial was set on purpose.
        catch (UnauthorizedAccessException)
        {
            try { return (File.GetAttributes(path) & FileAttributes.Encrypted) == 0; }
            catch { return false; }
        }
        catch { return false; }
    }
}
