using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.Service.Engine;

namespace GimboWall.UI.Services;

/// <summary>Extra lines for the prompt card: what the user already trusts that resembles this request.</summary>
internal static class PromptHints
{
    /// <summary>"Firefox, Thunderbird and 3 more": other allowed programs with the same signer, null when there are none.</summary>
    internal static string? SamePublisherAllowed(IEnumerable<AppRule> rules, string appPath, string publisher)
    {
        // Same comparison as the signer-change check; AppIdentity already maps "Microsoft Windows Publisher" to "Microsoft Windows".
        var names = rules
            .Where(r => r.Verdict == Verdict.Allow
                && string.Equals(r.LastKnownSigner, publisher, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(r.AppPath, appPath, StringComparison.OrdinalIgnoreCase))
            .Select(r => r.DisplayName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        if (names.Count == 0) return null;
        var shown = string.Join(", ", names.Take(2));
        return names.Count > 2 ? Strings.T("PromptAndMore", shown, names.Count - 2) : shown;
    }

    /// <summary>Number of other programs the log shows allowed to this address.</summary>
    internal static int OtherAppsReached(IEnumerable<ConnectionLogEntry> log, string remoteAddress, string appPath) => log
        .Where(e => e.Verdict == Verdict.Allow
            && string.Equals(e.RemoteAddress, remoteAddress, StringComparison.OrdinalIgnoreCase)
            && e.AppPath.Length > 0
            && !string.Equals(e.AppPath, appPath, StringComparison.OrdinalIgnoreCase))
        .Select(e => e.AppPath)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Count();
}
