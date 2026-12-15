using System.Net;

namespace GimboWall.Common;

public static class NetworkEndpoint
{
    private static readonly Dictionary<int, string> WellKnown = new()
    {
        [20] = "FTP",
        [21] = "FTP",
        [22] = "SSH",
        [25] = "SMTP",
        [53] = "DNS",
        [80] = "HTTP",
        [110] = "POP3",
        [123] = "NTP",
        [135] = "RPC",
        [139] = "NetBIOS",
        [143] = "IMAP",
        [443] = "HTTPS",
        [445] = "SMB",
        [465] = "SMTPS",
        [587] = "SMTP",
        [853] = "DoT",
        [993] = "IMAPS",
        [995] = "POP3S",
        [3389] = "RDP",
        [3478] = "STUN",
        [5228] = "HTTPS",
        [5353] = "mDNS",
        [8080] = "HTTP",
        [8443] = "HTTPS",
    };

    public static string ServiceLabel(string protocol, int port)
    {
        if (WellKnown.TryGetValue(port, out var name)) return name;
        return string.IsNullOrWhiteSpace(protocol) ? "TCP" : protocol.ToUpperInvariant();
    }

    public static string FormatPrimary(string protocol, string address, int port, string? host = null)
    {
        var service = ServiceLabel(protocol, port);
        var dest = string.IsNullOrWhiteSpace(host) ? address : host;
        return $"{service} · {dest}:{port}";
    }

    public static string FormatSecondary(string address, int processId, bool hasHost)
    {
        var pid = $"PID {processId}";
        return hasHost ? $"{address} · {pid}" : pid;
    }

    /// <summary>"address:port", an IPv6 address in brackets so <see cref="ExtractAddress"/> reads it back.</summary>
    public static string Join(string address, int port) => address.Contains(':') ? $"[{address}]:{port}" : $"{address}:{port}";

    public static string? ExtractAddress(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return null;
        var value = endpoint.Trim();

        // 1. Bracketed IPv6: [2001:db8::1] or [2001:db8::1]:8080
        if (value.StartsWith('['))
        {
            var close = value.IndexOf(']');
            if (close > 1)
            {
                var inner = value[1..close];
                if (IPAddress.TryParse(inner, out _)) return inner;
            }
        }

        // 2. If already a valid IP address (IPv4 or unbracketed IPv6), return it directly without chopping
        if (IPAddress.TryParse(value, out _)) return value;

        // 3. IPv4 with port: 1.2.3.4:80
        var colon = value.LastIndexOf(':');
        if (colon > 0)
        {
            var head = value[..colon];
            if (IPAddress.TryParse(head, out var parsed) && parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                return head;
        }

        return null;
    }

    public static async Task<string?> TryResolveHostAsync(string address, CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(address, out var ip)) return null;
        if (IPAddress.IsLoopback(ip)) return "localhost";
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromMilliseconds(1500));
            var entry = await Dns.GetHostEntryAsync(address).WaitAsync(cts.Token).ConfigureAwait(false);
            var host = entry.HostName;
            if (string.IsNullOrWhiteSpace(host) || host.Equals(address, StringComparison.OrdinalIgnoreCase))
                return null;
            // The owner of the address writes its PTR record and can claim any name; it only counts if it resolves back.
            var forward = await Dns.GetHostAddressesAsync(host, cts.Token).ConfigureAwait(false);
            return ResolvesBackTo(ip, forward) ? host : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>True when <paramref name="forward"/> holds <paramref name="address"/>, IPv4-mapped IPv6 and scope ids aside.</summary>
    internal static bool ResolvesBackTo(IPAddress address, IEnumerable<IPAddress> forward)
    {
        static IPAddress Plain(IPAddress a) => new((a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).GetAddressBytes());
        var wanted = Plain(address);
        return forward.Any(a => Plain(a).Equals(wanted));
    }
}
