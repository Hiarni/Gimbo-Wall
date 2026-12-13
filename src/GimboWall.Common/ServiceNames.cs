namespace GimboWall.Common;

/// <summary>Short names of well-known ports, shown instead of the bare number.</summary>
public static class ServiceNames
{
    private static readonly Dictionary<int, string> Map = new()
    {
        [20] = "FTP", [21] = "FTP", [22] = "SSH", [23] = "Telnet",
        [25] = "SMTP", [465] = "SMTP", [587] = "SMTP",
        [53] = "DNS", [853] = "DNS over TLS",
        [67] = "DHCP", [68] = "DHCP",
        [80] = "HTTP", [8080] = "HTTP",
        [110] = "POP3", [995] = "POP3S",
        [123] = "NTP",
        [137] = "NetBIOS", [138] = "NetBIOS", [139] = "NetBIOS",
        [143] = "IMAP", [993] = "IMAPS",
        [161] = "SNMP",
        [389] = "LDAP", [636] = "LDAPS",
        [443] = "HTTPS", [8443] = "HTTPS",
        [445] = "SMB",
        [500] = "IPsec", [4500] = "IPsec",
        [1194] = "OpenVPN", [51820] = "WireGuard",
        [1900] = "SSDP",
        [3389] = "RDP",
        [3478] = "STUN",
        [5353] = "mDNS",
        [5355] = "LLMNR",
    };

    /// <summary>The service name, or null for a port without one.</summary>
    public static string? Get(int port) => Map.GetValueOrDefault(port);

    /// <summary>The service name, else the port number; empty for an unknown port (0).</summary>
    public static string Label(int port) => Get(port) ?? (port > 0 ? port.ToString() : "");
}
