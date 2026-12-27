using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using GimboWall.UI.Views;

namespace GimboWall.UI.Services;

public sealed record NetworkSpeedSnapshot(
    double DownloadBps,
    double UploadBps,
    long TotalBytesReceived,
    long TotalBytesSent,
    string AdapterName,
    bool IsConnected
);

public sealed record TrafficHistoryPoint(
    DateTime Timestamp,
    double DownloadBps,
    double UploadBps
);

public sealed record NetworkAdapterOption(
    string Id,
    string DisplayName,
    bool IsUp,
    bool IsVirtualOrVpn
);

public sealed class NetworkSpeedService
{
    private static readonly Lazy<NetworkSpeedService> _instance = new(() => new NetworkSpeedService());
    public static NetworkSpeedService Instance => _instance.Value;

    private readonly System.Threading.Timer _timer;
    private volatile bool _running;
    private int _samplingLock;
    /// <summary>Raised with every adapter switch: a sample that started before it publishes nothing and samples again.</summary>
    private int _adapterConfigVersion;
    /// <summary>The version the sampler state (_last*, adapter cache) belongs to; only Sample touches that state, under _samplingLock.</summary>
    private int _sampledVersion;
    private readonly object _adapterConfigLock = new();
    private string? _preferredAdapterId;
    private string? _preferredAdapterName;
    private string? _lastAdapterId;
    private long _lastBytesReceived = -1;
    private long _lastBytesSent = -1;
    private long _sessionTotalBytesReceived = 0;
    private long _sessionTotalBytesSent = 0;
    private readonly Stopwatch _stopwatch = new();
    private TimeSpan _lastTime;

    private string? _cachedAdapterId;
    private string? _cachedAdapterName;
    private ulong _cachedAdapterLuid;
    private string _cachedForPreferredId = string.Empty;
    private bool _cachedPinnedOffline;
    private NetworkSpeedSnapshot? _cachedOfflineSnapshot;
    private long _lastFullEnumTimestamp;
    private volatile bool _adaptersDirty = true;

    private static readonly long AutoRedetectIntervalTicks = Stopwatch.Frequency * 15;
    private static readonly long PinnedOfflineRetryTicks = Stopwatch.Frequency * 5;

    private readonly List<TrafficHistoryPoint> _history = new();
    private readonly object _historyLock = new();

    public IReadOnlyList<TrafficHistoryPoint> GetHistory(int maxPoints = 60)
    {
        lock (_historyLock)
        {
            if (_history.Count == 0) return Array.Empty<TrafficHistoryPoint>();
            var skip = Math.Max(0, _history.Count - maxPoints);
            return _history.Skip(skip).ToList();
        }
    }

    public NetworkSpeedSnapshot CurrentSnapshot { get; private set; } = new(0, 0, 0, 0, "", false);

    public string PreferredAdapterId
    {
        get
        {
            lock (_adapterConfigLock)
                return _preferredAdapterId ?? string.Empty;
        }
    }

    public event Action<NetworkSpeedSnapshot>? SpeedUpdated;
    public event Action<string>? PreferredAdapterChanged;

    private NetworkSpeedService()
    {
        _timer = new System.Threading.Timer(_ => Sample(), null, Timeout.Infinite, Timeout.Infinite);
        try
        {
            NetworkChange.NetworkAddressChanged += (_, _) => _adaptersDirty = true;
            NetworkChange.NetworkAvailabilityChanged += (_, _) => _adaptersDirty = true;
        }
        catch
        {
            // Ignore in restricted environments without network-change notifications.
        }
    }

    /// <param name="sampleNow">False while the main window is built, before the service starts: Start takes the first sample off the UI thread.</param>
    public void SetPreferredAdapter(string? adapterId, string? fallbackDisplayName = null, bool sampleNow = true)
    {
        var normalizedId = string.IsNullOrWhiteSpace(adapterId) ? string.Empty : adapterId.Trim();
        var normalizedName = string.IsNullOrWhiteSpace(fallbackDisplayName) ? string.Empty : fallbackDisplayName.Trim();
        bool changed;
        lock (_adapterConfigLock)
        {
            changed = !string.Equals(_preferredAdapterId ?? string.Empty, normalizedId, StringComparison.OrdinalIgnoreCase);
            _preferredAdapterId = string.IsNullOrEmpty(normalizedId) ? null : normalizedId;
            _preferredAdapterName = string.IsNullOrEmpty(normalizedName) ? null : normalizedName;
            if (changed) _adapterConfigVersion++;
        }

        if (!changed) return;

        lock (_historyLock)
        {
            _history.Clear();
            // Listeners reset their graph from this before the new adapter's first sample: not with the old one's rate.
            CurrentSnapshot = CurrentSnapshot with { DownloadBps = 0, UploadBps = 0 };
        }

        if (sampleNow) Sample(isInitial: true);
        PreferredAdapterChanged?.Invoke(normalizedId);
    }

    private void InvalidateAdapterCache()
    {
        _adaptersDirty = true;
        _cachedAdapterId = null;
        _cachedAdapterName = null;
        _cachedAdapterLuid = 0;
        _cachedPinnedOffline = false;
        _cachedOfflineSnapshot = null;
        _lastFullEnumTimestamp = 0;
    }

    public IReadOnlyList<NetworkAdapterOption> GetSelectableAdapters()
    {
        try
        {
            return BuildSelectableAdapters(NetworkInterface.GetAllNetworkInterfaces());
        }
        catch
        {
            return Array.Empty<NetworkAdapterOption>();
        }
    }

    public void Start()
    {
        if (!_running)
        {
            _running = true;
            _stopwatch.Restart();
            _lastTime = _stopwatch.Elapsed;
            // Off the UI thread: started while the main window is built, it held up the first paint.
            ThreadPool.QueueUserWorkItem(_ => Sample(isInitial: true));
            _timer.Change(1000, 1000);
        }
    }

    private void Sample(bool isInitial = false)
    {
        if (!_running && !isInitial) return;
        if (Interlocked.Exchange(ref _samplingLock, 1) == 1) return;

        int? version = null;
        try
        {
            string? preferredId;
            string? preferredName;
            lock (_adapterConfigLock)
            {
                preferredId = _preferredAdapterId;
                preferredName = _preferredAdapterName;
                version = _adapterConfigVersion;
            }

            if (version != _sampledVersion)
            {
                // A new adapter: its counters start over, and the cached one is no longer it.
                _sampledVersion = version.Value;
                _lastAdapterId = null;
                _lastBytesReceived = -1;
                _lastBytesSent = -1;
                InvalidateAdapterCache();
                _lastTime = _stopwatch.Elapsed;
                isInitial = true;
            }

            if (TrySampleFastPath(
                    preferredId,
                    isInitial,
                    out var fastOfflineSnapshot,
                    out var adapterId,
                    out var adapterName,
                    out var currentBytesIn,
                    out var currentBytesOut))
            {
                if (fastOfflineSnapshot != null)
                {
                    _lastAdapterId = null;
                    _lastBytesReceived = -1;
                    _lastBytesSent = -1;
                    Publish(fastOfflineSnapshot with
                    {
                        TotalBytesReceived = _sessionTotalBytesReceived,
                        TotalBytesSent = _sessionTotalBytesSent
                    }, version);
                    return;
                }
            }
            else
            {
                var nics = NetworkInterface.GetAllNetworkInterfaces();
                var primaryNic = SelectTargetAdapter(nics, preferredId);
                _adaptersDirty = false;
                _lastFullEnumTimestamp = Stopwatch.GetTimestamp();
                _cachedForPreferredId = preferredId ?? string.Empty;

                if (primaryNic == null)
                {
                    _cachedAdapterId = null;
                    _cachedAdapterName = null;
                    _cachedAdapterLuid = 0;
                    _lastAdapterId = null;
                    _lastBytesReceived = -1;
                    _lastBytesSent = -1;

                    var offlineAdapterName = Common.I18n.Strings.T("AdapterOffline");
                    if (!string.IsNullOrWhiteSpace(preferredId))
                    {
                        var pinnedNic = nics.FirstOrDefault(n => string.Equals(n.Id, preferredId, StringComparison.OrdinalIgnoreCase));
                        var knownName = pinnedNic != null
                            ? GetAdapterDisplayName(pinnedNic)
                            : preferredName;
                        if (!string.IsNullOrWhiteSpace(knownName))
                        {
                            offlineAdapterName = Common.I18n.Strings.T("NetworkAdapterDisconnected", knownName);
                        }
                    }

                    var offlineSnap = new NetworkSpeedSnapshot(
                        0,
                        0,
                        _sessionTotalBytesReceived,
                        _sessionTotalBytesSent,
                        offlineAdapterName,
                        false
                    );
                    // In auto mode too: offline for hours, each second ran a full enumeration and a failing probe to 8.8.8.8.
                    // An adapter coming up marks the cache dirty; otherwise it is tried again every 5 s.
                    _cachedPinnedOffline = true;
                    _cachedOfflineSnapshot = offlineSnap;
                    Publish(offlineSnap, version);
                    return;
                }

                _cachedPinnedOffline = false;
                _cachedOfflineSnapshot = null;

                adapterId = primaryNic.Id;
                adapterName = GetAdapterDisplayName(primaryNic);
                if (TryResolveInterfaceLuid(adapterId, out var luid) &&
                    TryReadInterfaceOctets(luid, out var isUp, out var fastIn, out var fastOut) &&
                    isUp)
                {
                    _cachedAdapterId = adapterId;
                    _cachedAdapterName = adapterName;
                    _cachedAdapterLuid = luid;
                    currentBytesIn = fastIn;
                    currentBytesOut = fastOut;
                }
                else
                {
                    _cachedAdapterId = null;
                    _cachedAdapterName = null;
                    _cachedAdapterLuid = 0;
                    var stats = primaryNic.GetIPStatistics();
                    currentBytesIn = stats.BytesReceived;
                    currentBytesOut = stats.BytesSent;
                }
            }

            if (!string.IsNullOrWhiteSpace(preferredId))
            {
                lock (_adapterConfigLock)
                {
                    if (version == _adapterConfigVersion) _preferredAdapterName = adapterName;
                }
            }

            var now = _stopwatch.Elapsed;
            var elapsedSec = (now - _lastTime).TotalSeconds;
            _lastTime = now;

            double downBps = 0;
            double upBps = 0;

            bool isNewAdapter = _lastAdapterId != adapterId;

            if (isNewAdapter)
            {
                _lastAdapterId = adapterId;
                _lastBytesReceived = currentBytesIn;
                _lastBytesSent = currentBytesOut;
            }
            else if (!isInitial && _lastBytesReceived >= 0 && elapsedSec > 0.1)
            {
                var diffIn = Math.Max(0, currentBytesIn - _lastBytesReceived);
                var diffOut = Math.Max(0, currentBytesOut - _lastBytesSent);
                downBps = diffIn / elapsedSec;
                upBps = diffOut / elapsedSec;

                _sessionTotalBytesReceived += diffIn;
                _sessionTotalBytesSent += diffOut;

                _lastBytesReceived = currentBytesIn;
                _lastBytesSent = currentBytesOut;
            }
            else
            {
                _lastBytesReceived = currentBytesIn;
                _lastBytesSent = currentBytesOut;
            }

            Publish(new NetworkSpeedSnapshot(
                downBps,
                upBps,
                _sessionTotalBytesReceived,
                _sessionTotalBytesSent,
                adapterName,
                true
            ), version);
        }
        catch
        {
            // Ignore transient network stack queries
        }
        finally
        {
            Interlocked.Exchange(ref _samplingLock, 0);
            // The adapter was switched while this ran (offline and failed rounds included): its own first sample was
            // dropped for this one, so it is taken now.
            if (version is { } v && v != Volatile.Read(ref _adapterConfigVersion)) Sample(isInitial: true);
        }
    }

    /// <summary>Not for a sample of an adapter that was switched away meanwhile: it would put the old one back on screen and in the graph.
    /// Checked under the history lock, which the switch takes to clear the graph after raising the version.</summary>
    private void Publish(NetworkSpeedSnapshot snapshot, int? version)
    {
        lock (_historyLock)
        {
            if (version != Volatile.Read(ref _adapterConfigVersion)) return;
            CurrentSnapshot = snapshot;
            AddHistoryPoint(snapshot.DownloadBps, snapshot.UploadBps);
        }
        SpeedUpdated?.Invoke(snapshot);
    }

    /// <summary>One point per sample, offline ones too: the graph lays the history out as one slot per second.</summary>
    private static readonly TimeSpan HistoryGap = TimeSpan.FromSeconds(30); // above a slow sample (adapter enumeration), below any sleep

    private void AddHistoryPoint(double downBps, double upBps)
    {
        lock (_historyLock)
        {
            var now = DateTime.UtcNow;
            // After sleep (or a clock set back) the old points are not the last minutes: their peaks scaled the chart for good.
            if (_history.Count > 0 && (now - _history[^1].Timestamp).Duration() > HistoryGap) _history.Clear();
            _history.Add(new TrafficHistoryPoint(now, downBps, upBps));
            if (_history.Count > 720)
            {
                _history.RemoveRange(0, _history.Count - 720);
            }
        }
    }

    public static string FormatSpeed(double bytesPerSec)
    {
        if (bytesPerSec < 1024)
            return $"{bytesPerSec:0} B/s";
        if (bytesPerSec < 1024 * 1024)
            return string.Create(LogStats.UiCulture, $"{bytesPerSec / 1024.0:0.0} KB/s");
        if (bytesPerSec < 1024 * 1024 * 1024)
            return string.Create(LogStats.UiCulture, $"{bytesPerSec / (1024.0 * 1024.0):0.00} MB/s");
        return string.Create(LogStats.UiCulture, $"{bytesPerSec / (1024.0 * 1024.0 * 1024.0):0.00} GB/s");
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";
        if (bytes < 1024 * 1024)
            return string.Create(LogStats.UiCulture, $"{bytes / 1024.0:0.0} KB");
        if (bytes < 1024 * 1024 * 1024)
            return string.Create(LogStats.UiCulture, $"{bytes / (1024.0 * 1024.0):0.0} MB");
        return string.Create(LogStats.UiCulture, $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB");
    }

    private static string GetAdapterDisplayName(NetworkInterface nic) =>
        !string.IsNullOrWhiteSpace(nic.Description) ? nic.Description : nic.Name;

    internal static NetworkInterface? SelectTargetAdapter(NetworkInterface[] nics, string? preferredAdapterId)
    {
        if (!string.IsNullOrWhiteSpace(preferredAdapterId))
        {
            return nics.FirstOrDefault(n =>
                string.Equals(n.Id, preferredAdapterId, StringComparison.OrdinalIgnoreCase) &&
                n.OperationalStatus == OperationalStatus.Up &&
                !IsFilterInterface(n, requireUnicastIp: false));
        }

        return DetectPrimaryAdapter(nics);
    }

    internal static IReadOnlyList<NetworkAdapterOption> BuildSelectableAdapters(IEnumerable<NetworkInterface> nics)
    {
        var list = new List<NetworkAdapterOption>();
        foreach (var nic in nics)
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;

            bool isUp = nic.OperationalStatus == OperationalStatus.Up;
            if (IsFilterInterface(nic, requireUnicastIp: isUp))
                continue;

            var desc = nic.Description ?? string.Empty;
            if (desc.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase) ||
                desc.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase) ||
                desc.Contains("Teredo", StringComparison.OrdinalIgnoreCase) ||
                desc.Contains("6to4", StringComparison.OrdinalIgnoreCase) ||
                desc.Contains("IP-HTTPS", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            list.Add(new NetworkAdapterOption(
                nic.Id,
                GetAdapterDisplayName(nic),
                isUp,
                IsVirtualOrVpnAdapter(nic)));
        }

        return list
            .OrderByDescending(a => a.IsUp)
            .ThenBy(a => a.IsVirtualOrVpn)
            .ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsFilterInterface(NetworkInterface nic, bool requireUnicastIp = true)
    {
        var desc = nic.Description ?? string.Empty;
        var name = nic.Name ?? string.Empty;

        // Common NDIS Lightweight Filter (LWF) driver patterns
        if (desc.Contains("LightWeight Filter", StringComparison.OrdinalIgnoreCase) ||
            desc.Contains("Packet Scheduler", StringComparison.OrdinalIgnoreCase) ||
            desc.Contains("NDIS Light-Weight", StringComparison.OrdinalIgnoreCase) ||
            desc.Contains("WFP Native MAC Layer", StringComparison.OrdinalIgnoreCase) ||
            desc.Contains("WFP 802.3 MAC Layer", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("LightWeight Filter", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Packet Scheduler", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("-WFP", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("QoS Packet Scheduler", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!requireUnicastIp)
            return false;

        try
        {
            // All functional IP network adapters must have at least one unicast IP address.
            // NDIS filter drivers and raw bindings lack unicast IP configuration.
            var ipProps = nic.GetIPProperties();
            if (ipProps == null || ipProps.UnicastAddresses.Count == 0)
            {
                return true;
            }
        }
        catch
        {
            return true;
        }

        return false;
    }

    private static bool IsVirtualOrVpnAdapter(NetworkInterface nic)
    {
        if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            return true;

        var desc = nic.Description?.ToLowerInvariant() ?? string.Empty;
        var name = nic.Name?.ToLowerInvariant() ?? string.Empty;

        return desc.Contains("virtual") || desc.Contains("vpn") || desc.Contains("radmin")
            || desc.Contains("tap-") || desc.Contains("tap ") || desc.Contains("vmware") || desc.Contains("virtualbox")
            || desc.Contains("npcap") || desc.Contains("hyper-v") || desc.Contains("host-only") || desc.Contains("bluetooth")
            || desc.Contains("pcap") || desc.Contains("wsl") || desc.Contains("vethernet") || desc.Contains("wireguard")
            || desc.Contains("zerotier") || desc.Contains("tailscale") || name.Contains("radmin") || name.Contains("vpn")
            || name.Contains("tap") || name.Contains("vmware") || name.Contains("vbox") || name.Contains("wsl");
    }

    private static NetworkInterface? DetectPrimaryAdapter(NetworkInterface[] nics)
    {
        try
        {
            // 1. The OS routing table, via a UDP connect (instant, non-blocking).
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
            socket.Connect("8.8.8.8", 65530);
            if (socket.LocalEndPoint is IPEndPoint ep && !ep.Address.Equals(IPAddress.Any))
            {
                var matchedNic = nics.FirstOrDefault(n =>
                    n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    n.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                    !IsFilterInterface(n) &&
                    n.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(ep.Address)));

                if (matchedNic != null)
                {
                    return matchedNic;
                }
            }
        }
        catch
        {
            // Fallback to heuristic scoring below
        }

        // 2. Fallback: score gateway, physical type, non-virtual and traffic volume.
        NetworkInterface? bestNic = null;
        int bestScore = int.MinValue;

        foreach (var nic in nics)
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
                continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;
            if (IsFilterInterface(nic))
                continue;

            int score = 0;

            // Heavily penalize virtual/VPN adapters
            bool isVirtualOrVpn = IsVirtualOrVpnAdapter(nic);

            if (isVirtualOrVpn)
            {
                score -= 1000;
            }

            try
            {
                var ipProps = nic.GetIPProperties();
                var hasIpv4Gateway = ipProps?.GatewayAddresses?.Any(g =>
                    g.Address != null &&
                    g.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !g.Address.Equals(IPAddress.Any) &&
                    !g.Address.ToString().StartsWith("0.")) == true;

                if (hasIpv4Gateway)
                {
                    score += 2000;
                }

                if (ipProps?.UnicastAddresses?.Any(u =>
                    u.Address != null &&
                    u.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !u.Address.Equals(IPAddress.Any) &&
                    !u.Address.ToString().StartsWith("169.254.") &&
                    !u.Address.ToString().StartsWith("127.")) == true)
                {
                    score += 500;
                }
            }
            catch { }

            if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                score += 300;
            }
            else if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet && !isVirtualOrVpn)
            {
                score += 300;
            }

            try
            {
                var stats = nic.GetIPStatistics();
                var mbTransferred = (stats.BytesReceived + stats.BytesSent) / (1024.0 * 1024.0);
                score += Math.Min(400, (int)(mbTransferred * 2));
            }
            catch { }

            if (score > bestScore)
            {
                bestScore = score;
                bestNic = nic;
            }
        }

        return bestNic;
    }

    private bool TrySampleFastPath(
        string? preferredId,
        bool isInitial,
        out NetworkSpeedSnapshot? fastOfflineSnapshot,
        out string adapterId,
        out string adapterName,
        out long bytesIn,
        out long bytesOut)
    {
        fastOfflineSnapshot = null;
        adapterId = string.Empty;
        adapterName = string.Empty;
        bytesIn = 0;
        bytesOut = 0;

        if (isInitial || _adaptersDirty)
            return false;

        if (!string.Equals(_cachedForPreferredId, preferredId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            return false;

        long nowTicks = Stopwatch.GetTimestamp();

        if (_cachedPinnedOffline)
        {
            if (_cachedOfflineSnapshot != null &&
                (nowTicks - _lastFullEnumTimestamp) < PinnedOfflineRetryTicks)
            {
                fastOfflineSnapshot = _cachedOfflineSnapshot;
                return true;
            }
            return false;
        }

        if (_cachedAdapterLuid == 0 || string.IsNullOrEmpty(_cachedAdapterId) || string.IsNullOrEmpty(_cachedAdapterName))
            return false;

        if (string.IsNullOrWhiteSpace(preferredId) &&
            (nowTicks - _lastFullEnumTimestamp) >= AutoRedetectIntervalTicks)
        {
            return false;
        }

        if (TryReadInterfaceOctets(_cachedAdapterLuid, out bool isUp, out bytesIn, out bytesOut) && isUp)
        {
            adapterId = _cachedAdapterId;
            adapterName = _cachedAdapterName;
            return true;
        }

        _cachedAdapterLuid = 0;
        _adaptersDirty = true;
        return false;
    }

    internal static bool TryResolveInterfaceLuid(string? adapterId, out ulong luid)
    {
        luid = 0;
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(adapterId))
            return false;

        if (!Guid.TryParse(adapterId, out var guid))
            return false;

        try
        {
            return ConvertInterfaceGuidToLuid(ref guid, out luid) == 0 && luid != 0;
        }
        catch
        {
            luid = 0;
            return false;
        }
    }

    internal static bool TryReadInterfaceOctets(ulong luid, out bool isUp, out long bytesReceived, out long bytesSent)
    {
        isUp = false;
        bytesReceived = 0;
        bytesSent = 0;
        if (!OperatingSystem.IsWindows() || luid == 0)
            return false;

        try
        {
            var row = new MIB_IF_ROW2 { InterfaceLuid = luid };
            if (GetIfEntry2(ref row) != 0)
                return false;

            const int IfOperStatusUp = 1;
            isUp = row.OperStatus == IfOperStatusUp;
            bytesReceived = (long)Math.Min(row.InOctets, (ulong)long.MaxValue);
            bytesSent = (long)Math.Min(row.OutOctets, (ulong)long.MaxValue);
            return true;
        }
        catch
        {
            return false;
        }
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int ConvertInterfaceGuidToLuid(ref Guid interfaceGuid, out ulong interfaceLuid);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int GetIfEntry2(ref MIB_IF_ROW2 row);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MIB_IF_ROW2
    {
        public ulong InterfaceLuid;
        public uint InterfaceIndex;
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string Alias;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string Description;
        public uint PhysicalAddressLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PhysicalAddress;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PermanentPhysicalAddress;
        public uint Mtu;
        public uint Type;
        public uint TunnelType;
        public uint MediaType;
        public uint PhysicalMediumType;
        public uint AccessType;
        public uint DirectionType;
        public byte InterfaceAndOperStatusFlags;
        public int OperStatus;
        public int AdminStatus;
        public int MediaConnectState;
        public Guid NetworkGuid;
        public int ConnectionType;
        public ulong TransmitLinkSpeed;
        public ulong ReceiveLinkSpeed;
        public ulong InOctets;
        public ulong InUcastPkts;
        public ulong InNUcastPkts;
        public ulong InDiscards;
        public ulong InErrors;
        public ulong InUnknownProtos;
        public ulong InUcastOctets;
        public ulong InMulticastOctets;
        public ulong InBroadcastOctets;
        public ulong OutOctets;
        public ulong OutUcastPkts;
        public ulong OutNUcastPkts;
        public ulong OutDiscards;
        public ulong OutErrors;
        public ulong OutUcastOctets;
        public ulong OutMulticastOctets;
        public ulong OutBroadcastOctets;
        public ulong OutQLen;
    }
}
