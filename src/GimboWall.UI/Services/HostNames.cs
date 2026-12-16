using System.Collections.Concurrent;
using GimboWall.Common;

namespace GimboWall.UI.Services;

/// <summary>Reverse-DNS names of remote addresses, looked up once per address and shared by the views.</summary>
public static class HostNames
{
    // shortcut: names are never evicted; bounded by the distinct addresses in the log, add a limit if that ever grows large.
    private static readonly ConcurrentDictionary<string, Task<string?>> Cache = new(StringComparer.OrdinalIgnoreCase);

    // A view asks for up to 150 names at once; queued lookups must not eat their own timeout.
    private static readonly SemaphoreSlim Gate = new(4);

    /// <summary>How long a miss or a timeout is kept before the address is looked up again.</summary>
    private static readonly TimeSpan RetryMissAfter = TimeSpan.FromMinutes(1);

    /// <summary>The name if it was already looked up, without starting a lookup.</summary>
    public static string? Known(string? address) =>
        address != null && Cache.TryGetValue(address, out var t) && t.IsCompletedSuccessfully ? t.Result : null;

    /// <summary>"name (address)" when the name is known, else the address: a name alone (one.one.one.one) hides which IP it was.</summary>
    public static string Display(string address) => Label(Known(address), address);

    /// <summary>"name (address)", or the address when there is no name or the name is the address itself.</summary>
    public static string Label(string? name, string address) =>
        string.IsNullOrEmpty(name) || name.Equals(address, StringComparison.OrdinalIgnoreCase) ? address : $"{name} ({address})";

    /// <summary>Looks the address up once; null when it has no name. Never throws.</summary>
    public static Task<string?> ResolveAsync(string address) =>
        // Offline every lookup only waits for its timeout and they pile up; not cached, so it is retried once online.
        ConnectivityService.Instance.IsOnline ? Cache.GetOrAdd(address, a => LookupAsync(a)) : Task.FromResult<string?>(null);

    private static async Task<string?> LookupAsync(string address)
    {
        string? name;
        await Gate.WaitAsync().ConfigureAwait(false);
        try { name = await NetworkEndpoint.TryResolveHostAsync(address, CancellationToken.None).ConfigureAwait(false); }
        finally { Gate.Release(); }

        // A miss is often a timeout: forget it after a while instead of for the whole session.
        if (name == null)
            _ = Task.Delay(RetryMissAfter).ContinueWith(t => Cache.TryRemove(address, out _), TaskScheduler.Default);
        return name;
    }
}
