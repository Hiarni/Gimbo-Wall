using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Windows.Threading;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.UI.Services;

public sealed class ConnectivityService
{
    private static readonly Lazy<ConnectivityService> _instance = new(() => new ConnectivityService());
    public static ConnectivityService Instance => _instance.Value;

    private readonly DispatcherTimer _timer;
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    private NotificationStore? _store;
    private int _isChecking;
    private readonly object _stateLock = new();
    private bool _isOnline = true;
    private bool _hasCheckedAtLeastOnce;

    private static readonly object NicCacheLock = new();
    private static ulong[] _cachedActiveLuids = Array.Empty<ulong>();
    private static long _lastNicEnumTicks;
    private static volatile bool _nicsDirty = true;
    private static readonly long NicRefreshIntervalTicks = Stopwatch.Frequency * 120;

    public bool IsOnline => _isOnline;

    public event Action<bool>? ConnectivityChanged;

    private ConnectivityService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timer.Tick += (_, _) => _ = CheckConnectivityAsync();

        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
    }

    public void Start(NotificationStore store)
    {
        _store = store;
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
        _ = CheckConnectivityAsync();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        _nicsDirty = true;
        if (!e.IsAvailable)
        {
            UpdateState(false);
        }
        else
        {
            _ = CheckConnectivityAsync();
        }
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        _nicsDirty = true;
        _ = CheckConnectivityAsync();
    }

    public async Task<bool> CheckConnectivityAsync(bool force = false)
    {
        if (Interlocked.CompareExchange(ref _isChecking, 1, 0) != 0)
        {
            return _isOnline;
        }

        try
        {
            bool online = await ConfirmedAsync(ProbeConnectivityAsync, _isOnline, TimeSpan.FromSeconds(5));
            UpdateState(online);
            return online;
        }
        finally
        {
            Interlocked.Exchange(ref _isChecking, 0);
        }
    }

    /// <summary>
    /// A loss counts only when a second probe a moment later fails too: one slow answer (DNS, a busy router)
    /// would otherwise report the internet gone and back again within seconds.
    /// </summary>
    internal static async Task<bool> ConfirmedAsync(Func<Task<bool>> probe, bool wasOnline, TimeSpan retryAfter)
    {
        var online = await probe();
        if (online || !wasOnline) return online;
        await Task.Delay(retryAfter);
        return await probe();
    }

    private static async Task<bool> ProbeConnectivityAsync()
    {
        try
        {
            if (!HasActiveNetworkInterface())
                return false;

            foreach (var (url, expectedBody) in Probes)
            {
                try
                {
                    using var res = await HttpClient.GetAsync(url).ConfigureAwait(false);
                    var body = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (IsGenuineProbeAnswer(res.StatusCode, body, expectedBody)) return true;
                }
                catch { }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Probe URL and the exact body it returns; null means the endpoint answers 204 No Content.</summary>
    private static readonly (string Url, string? Body)[] Probes =
    [
        ("http://www.msftconnecttest.com/connecttest.txt", "Microsoft Connect Test"), // Windows NCSI
        ("http://www.google.com/generate_204", null),
        ("http://cp.cloudflare.com/generate_204", null),
    ];

    /// <summary>
    /// Only the endpoint's real answer counts: a captive portal (hotel Wi-Fi login) replies 200
    /// with its own page, or redirects to it, while the internet is still out of reach.
    /// </summary>
    internal static bool IsGenuineProbeAnswer(HttpStatusCode status, string body, string? expectedBody) =>
        expectedBody == null
            ? status == HttpStatusCode.NoContent
            : status == HttpStatusCode.OK && body.Trim() == expectedBody;

    internal static bool HasActiveNetworkInterface()
    {
        if (!NetworkInterface.GetIsNetworkAvailable())
            return false;

        long now = Stopwatch.GetTimestamp();
        if (!_nicsDirty)
        {
            ulong[] snapshot;
            long lastEnum;
            lock (NicCacheLock)
            {
                snapshot = _cachedActiveLuids;
                lastEnum = _lastNicEnumTicks;
            }

            if (snapshot.Length > 0 && (now - lastEnum) < NicRefreshIntervalTicks)
            {
                foreach (var luid in snapshot)
                {
                    if (NetworkSpeedService.TryReadInterfaceOctets(luid, out bool isUp, out _, out _) && isUp)
                        return true;
                }
            }
        }

        var nics = NetworkInterface.GetAllNetworkInterfaces();
        var activeLuids = new List<ulong>();
        bool hasActiveNic = false;

        foreach (var nic in nics)
        {
            if (nic.OperationalStatus == OperationalStatus.Up &&
                nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            {
                hasActiveNic = true;
                if (NetworkSpeedService.TryResolveInterfaceLuid(nic.Id, out var luid))
                    activeLuids.Add(luid);
            }
        }

        lock (NicCacheLock)
        {
            _cachedActiveLuids = activeLuids.Count > 0 ? activeLuids.ToArray() : Array.Empty<ulong>();
            _lastNicEnumTicks = Stopwatch.GetTimestamp();
            _nicsDirty = false;
        }

        return hasActiveNic;
    }

    private void UpdateState(bool online)
    {
        bool changed, wasOnline, isFirstCheck;
        // Runs on the NetworkChange thread and in probe continuations; both seeing the same change would log it twice.
        lock (_stateLock)
        {
            changed = !_hasCheckedAtLeastOnce || _isOnline != online;
            wasOnline = _isOnline;
            isFirstCheck = !_hasCheckedAtLeastOnce;

            _hasCheckedAtLeastOnce = true;
            _isOnline = online;
        }

        if (changed)
        {
            if (_store != null)
            {
                if (!online && (wasOnline || isFirstCheck))
                {
                    _store.Add(AppNotificationKind.InternetLost);
                    if (App.Settings.ToastInternetEventsEnabled)
                    {
                        Popup.AppInfoToast.ShowToast(
                            Common.I18n.Strings.T("NotifInternetLostTitle"),
                            Common.I18n.Strings.T("NotifInternetLostDesc"),
                            appPath: null,
                            Popup.ToastBadgeType.Danger);
                    }
                }
                else if (online && !wasOnline && !isFirstCheck)
                {
                    _store.Add(AppNotificationKind.InternetRestored);
                    if (App.Settings.ToastInternetEventsEnabled)
                    {
                        Popup.AppInfoToast.ShowToast(
                            Common.I18n.Strings.T("NotifInternetRestoredTitle"),
                            Common.I18n.Strings.T("NotifInternetRestoredDesc"),
                            appPath: null,
                            Popup.ToastBadgeType.Success);
                    }
                }
            }

            ConnectivityChanged?.Invoke(online);
        }
    }
}
