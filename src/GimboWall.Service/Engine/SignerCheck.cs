using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Service.Engine;

/// <summary>
/// Withdraws the allow of a program whose signer changed. The app and the service both run it,
/// so a swapped program loses its allow whichever of the two holds the engine.
/// </summary>
public static class SignerCheck
{
    public enum Change { None, Remember, Revoke }

    /// <summary>
    /// Signer of an allowed program then and now (null = unsigned or never seen). A lost or
    /// changed signature revokes the allow; a first or new signature is only remembered.
    /// </summary>
    public static Change Evaluate(string? lastKnown, string? current)
    {
        if (string.Equals(lastKnown, current, StringComparison.OrdinalIgnoreCase)) return Change.None;
        return lastKnown == null ? Change.Remember : Change.Revoke;
    }

    /// <summary>
    /// Checks the signer of an allowed rule and remembers a first one in <paramref name="rule"/>.
    /// Returns the notice text when the allow was withdrawn, otherwise null.
    /// </summary>
    public static string? Run(ref AppRule rule, FirewallService svc, NotificationStore notifications)
    {
        // Only allows are at stake; a rewritten rule keeps the signer known before (FirewallService).
        if (rule.EffectiveOutboundVerdict != Verdict.Allow && rule.EffectiveInboundVerdict != Verdict.Allow) return null;

        // The signature cache is keyed on the file's USN, so this hashes the file only after it changed.
        var sig = AppIdentity.TryGetSignature(rule.AppPath);
        // Not checkable right now, or signed without a readable signer: no verdict either way.
        if (sig is not { } s || (s.Signed && string.IsNullOrEmpty(s.Publisher))) return null;
        var current = s.Signed ? s.Publisher : null;

        switch (Evaluate(rule.LastKnownSigner, current))
        {
            case Change.Remember:
                rule = rule with { LastKnownSigner = current };
                svc.Store.UpdateMetadata(rule);
                return null;
            case Change.Revoke:
                var msg = Strings.T("NotifAppSignerChangedDesc", rule.DisplayName, rule.LastKnownSigner!, current ?? Strings.T("Unsigned"));
                svc.RemoveRule(rule.AppPath);
                notifications.Add(AppNotificationKind.AppExecutableChanged, rule.AppPath, rule.DisplayName, msg);
                return msg;
            default:
                return null;
        }
    }
}
