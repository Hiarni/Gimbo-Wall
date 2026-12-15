using System.IO;
using System.Text.Json.Serialization;

namespace GimboWall.Common.Models;

public sealed record AppRule
{
    public required string AppPath { get; init; }
    public string DisplayName => AppIdentity.ResolveName(AppPath);
    public Verdict Verdict { get; init; } = Verdict.Block;
    public Direction Direction { get; init; } = Direction.Both;
    public Verdict? InboundVerdict { get; init; }
    public Verdict? OutboundVerdict { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public string? PackageFamilyName { get; init; }
    public string? LastKnownVersion { get; init; }
    public long? LastKnownFileSize { get; init; }
    public DateTime? LastKnownWriteTimeUtc { get; init; }
    public string? LastKnownIconHash { get; init; }
    public string? LastKnownSigner { get; init; }
    /// <summary>SHA-256 of an allowed program that is unsigned in a folder other programs can write; its content is all that tells a swap.</summary>
    public string? LastKnownHash { get; init; }
    /// <summary>End of a time-limited allow; null keeps the rule for good.</summary>
    public DateTime? ExpiresUtc { get; init; }
    /// <summary>Verdicts a time-limited allow goes back to when it runs out; null when there was no rule before.</summary>
    public Verdict? PreviousInboundVerdict { get; init; }
    public Verdict? PreviousOutboundVerdict { get; init; }

    public bool IsExpired(DateTime nowUtc) => ExpiresUtc <= nowUtc;

    [JsonIgnore]
    public Verdict EffectiveInboundVerdict => InboundVerdict ?? (Direction switch
    {
        Direction.Inbound => Verdict,
        Direction.Both => Verdict,
        _ => Verdict.Block
    });

    [JsonIgnore]
    public Verdict EffectiveOutboundVerdict => OutboundVerdict ?? (Direction switch
    {
        Direction.Outbound => Verdict,
        Direction.Both => Verdict,
        _ => Verdict.Block
    });

    /// <summary>
    /// True when the app is allowed one way but nobody ever decided the other way: an attempt in
    /// that direction asks instead of being blocked silently. Explicit and legacy rules never ask.
    /// </summary>
    public bool AsksFor(Direction dir) => dir == Direction.Inbound
        ? InboundVerdict == null && EffectiveInboundVerdict == Verdict.Block && EffectiveOutboundVerdict == Verdict.Allow
        : OutboundVerdict == null && EffectiveOutboundVerdict == Verdict.Block && EffectiveInboundVerdict == Verdict.Allow;

    public Verdict GetVerdictFor(Direction dir) => dir switch
    {
        Direction.Inbound => EffectiveInboundVerdict,
        Direction.Outbound => EffectiveOutboundVerdict,
        _ => (EffectiveInboundVerdict == Verdict.Allow || EffectiveOutboundVerdict == Verdict.Allow) ? Verdict.Allow : Verdict.Block
    };

    public static string Normalize(string path) => Path.GetFullPath(path).ToLowerInvariant();
}
