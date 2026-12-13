using System.Collections.Concurrent;
using GimboWall.Common;

namespace GimboWall.UI.Services;

/// <summary>Reverse-DNS names of remote addresses, looked up once per address and shared by the views.</summary>
public static class HostNames
{
    // shortcut: never evicted; bounded by the distinct addresses in the log, add a limit if that ever grows large.
    private static readonly ConcurrentDictionary<string, Task<string?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The name if it was already looked up, without starting a lookup.</summary>
    public static string? Known(string? address) =>
        address != null && Cache.TryGetValue(address, out var t) && t.IsCompletedSuccessfully ? t.Result : null;

    /// <summary>Looks the address up once; null when it has no name. Never throws.</summary>
    public static Task<string?> ResolveAsync(string address) =>
        Cache.GetOrAdd(address, a => NetworkEndpoint.TryResolveHostAsync(a, CancellationToken.None));
}
