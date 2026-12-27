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
    internal static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(5),
        // The answers are 22 characters at most; over plain HTTP a foreign access point could send without end.
        MaxResponseContentBufferSize = 4096
    };

    private NotificationStore? _store;
    private readonly object _checkLock = new();
    private Task<bool>? _check;
    private bool _again;
    private readonly object _stateLock = new();
    private bool _isOnline = true;
    private bool _hasCheckedAtLeastOnce;

    public bool IsOnline => _isOnline;

    public event Action<bool>? ConnectivityChanged;

    private ConnectivityService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        // Off the UI thread: the adapter check enumerates every adapter (Hyper-V, WSL, VPN), and a slow driver would stall the window.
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
        _ = CheckConnectivityAsync();
    }

    /// <summary>Off the UI thread. A call during a running check waits for its answer instead of getting the old state.</summary>
    public Task<bool> CheckConnectivityAsync()
    {
        lock (_checkLock)
        {
            // A network change during a check (the address coming after the link) may be too late for its probes: one more after it.
            if (_check != null) _again = true;
            return _check ??= Task.Run(RunCheckAsync);
        }
    }

    private async Task<bool> RunCheckAsync()
    {
        try
        {
            bool online = await ConfirmedAsync(ProbeConnectivityAsync, _isOnline, TimeSpan.FromSeconds(5));
            UpdateState(online);
            return online;
        }
        finally
        {
            bool again;
            lock (_checkLock)
            {
                _check = null;
                again = _again;
                _again = false;
            }
            if (again) _ = CheckConnectivityAsync();
        }
    }

    /// <summary>A loss counts only when a second probe a moment later fails too: one slow answer (DNS, a busy router) would report the internet gone and back within seconds.</summary>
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
            if (!NetworkInterface.GetIsNetworkAvailable())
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

    /// <summary>Only the endpoint's real answer counts: a captive portal (hotel Wi-Fi login) replies 200 with its own page, or redirects to it.</summary>
    internal static bool IsGenuineProbeAnswer(HttpStatusCode status, string body, string? expectedBody) =>
        expectedBody == null
            ? status == HttpStatusCode.NoContent
            : status == HttpStatusCode.OK && body.Trim() == expectedBody;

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
                            Popup.ToastBadgeType.Danger,
                            internet: true);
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
                            Popup.ToastBadgeType.Success,
                            internet: true);
                    }
                }
            }

            // The country table could not load at an offline start; does nothing once it is there.
            if (online) Common.Geo.GeoCountry.Warm();
            ConnectivityChanged?.Invoke(online);
        }
    }
}
