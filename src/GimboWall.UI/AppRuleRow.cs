using System.ComponentModel;
using System.Runtime.CompilerServices;
using GimboWall.Common;
using GimboWall.Common.Geo;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;
using GimboWall.UI.Services;

namespace GimboWall.UI;

public sealed class AppRuleRow : INotifyPropertyChanged
{
    public required AppRule Rule { get; init; }
    private GeoResult _geo;
    public GeoResult Geo
    {
        get => _geo;
        init => _geo = value;
    }

    private IReadOnlyList<string>? _recentCountries;
    public IReadOnlyList<string>? RecentCountries
    {
        get => _recentCountries;
        set
        {
            if (_recentCountries != value)
            {
                _recentCountries = value;
                OnPropertyChanged(nameof(RecentCountries));
                OnPropertyChanged(nameof(CountryLabel));
                OnPropertyChanged(nameof(CountryCountBadge));
            }
        }
    }

    public void UpdateGeo(GeoResult geo, IReadOnlyList<string>? recentCountries = null)
    {
        if (_geo != geo || _recentCountries != recentCountries)
        {
            _geo = geo;
            if (recentCountries != null) _recentCountries = recentCountries;
            OnPropertyChanged(nameof(Geo));
            OnPropertyChanged(nameof(HasCountry));
            OnPropertyChanged(nameof(CountryCode));
            OnPropertyChanged(nameof(RecentCountries));
            OnPropertyChanged(nameof(CountryLabel));
            OnPropertyChanged(nameof(CountryCountBadge));
        }
    }

    private ProcessActivityLevel _activityLevel = ProcessActivityLevel.Idle;
    private string _activityTooltip = string.Empty;
    private string _bandwidthSpeedText = string.Empty;
    private bool _hasActiveBandwidth;
    private double _downloadBps;
    private double _uploadBps;

    public string AppPath => Rule.AppPath;
    /// <summary>The path as shown: invisible and direction-changing characters made visible, as on the prompt card.</summary>
    public string ShownPath => GimboWall.Common.AppIdentity.ShowPath(Rule.AppPath);
    public string DisplayName => Rule.DisplayName;
    public Verdict Verdict => Rule.Verdict;
    public Direction Direction => Rule.Direction;
    public Verdict InboundVerdict => Rule.EffectiveInboundVerdict;
    public Verdict OutboundVerdict => Rule.EffectiveOutboundVerdict;
    public string ExpiryText => FormatExpiry(Rule.ExpiresUtc, DateTime.UtcNow);

    private string? _publisher;
    /// <summary>Verified signer: the one stored with the rule, or resolved in the background.</summary>
    public string? Publisher
    {
        get => _publisher;
        set
        {
            if (_publisher == value) return;
            _publisher = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The program file is gone from a local disk (checked once per list refresh).</summary>
    public bool IsMissing { get; init; }

    /// <summary>Newest connection-log entry of the program, read when the list is refreshed.</summary>
    public DateTime? LastLoggedUtc { get; init; }

    private string _lastActiveText = "–";
    public string LastActiveText
    {
        get => _lastActiveText;
        private set
        {
            if (_lastActiveText == value) return;
            _lastActiveText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Newest of the live activity this session and the connection log, null when never seen.</summary>
    internal static DateTime? LastActiveUtc(ProcessActivityInfo activity, DateTime? loggedUtc)
    {
        var newest = new[] { activity.LastActivityUtc, activity.LastBlockedUtc, loggedUtc ?? DateTime.MinValue }.Max();
        return newest == DateTime.MinValue ? null : newest;
    }

    internal static string FormatLastActive(DateTime? lastUtc, DateTime nowUtc, bool live)
    {
        if (live) return Strings.T("TimeNow");
        if (lastUtc is not { } last) return "–";
        var ago = nowUtc - last;
        if (ago < TimeSpan.FromMinutes(1)) return Strings.T("NotifJustNow");
        if (ago < TimeSpan.FromHours(1)) return Strings.T("NotifMinutesAgo", (int)ago.TotalMinutes);
        if (ago < TimeSpan.FromDays(1)) return Strings.T("NotifHoursAgo", (int)ago.TotalHours);
        if (ago < TimeSpan.FromDays(7)) return Strings.T("NotifDaysAgo", (int)ago.TotalDays);
        return last.ToLocalTime().ToString("d", Views.LogStats.UiCulture);
    }

    internal static string FormatExpiry(DateTime? expiresUtc, DateTime nowUtc)
    {
        if (expiresUtc is not { } end) return string.Empty;
        var left = end - nowUtc;
        if (left <= TimeSpan.FromHours(1))
            return Strings.T("TempAllowMinutesLeft", Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)));
        var local = end.ToLocalTime();
        // Beyond tomorrow the time alone would read as today (e.g. a restored rule ending in years).
        if (local.Date > nowUtc.ToLocalTime().Date.AddDays(1))
            return Strings.T("TempAllowUntil", local.ToString("g", Views.LogStats.UiCulture));
        return local.TimeOfDay == TimeSpan.Zero
            ? Strings.T("TempAllowUntilMidnight")
            : Strings.T("TempAllowUntil", local.ToString("t", Views.LogStats.UiCulture));
    }

    public bool HasCountry => Geo.HasCountry;
    public string CountryCode => Geo.HasCountry ? Geo.Iso2 ?? "" : "";
    public string CountryCountBadge => RecentCountries != null && RecentCountries.Count > 1
        ? $"+{RecentCountries.Count - 1}"
        : string.Empty;

    private bool _isCountryFilterActive;
    public bool IsCountryFilterActive
    {
        get => _isCountryFilterActive;
        set
        {
            if (_isCountryFilterActive != value)
            {
                _isCountryFilterActive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CountryLabel));
            }
        }
    }
    public string CountryLabel
    {
        get
        {
            var baseLabel = CountryDisplay.Label(Geo);
            if (RecentCountries != null && RecentCountries.Count > 1)
            {
                var others = RecentCountries.Where(c => !string.Equals(c, CountryCode, StringComparison.OrdinalIgnoreCase)).ToList();
                if (others.Count > 0)
                {
                    return $"{baseLabel} ({Strings.T("RecentCountries")}: {string.Join(", ", others)})";
                }
            }
            if (HasCountry)
            {
                var hint = IsCountryFilterActive
                    ? Strings.T("ClearCountryFilterHint")
                    : Strings.T("FilterByCountryHint");
                return $"{baseLabel} • {hint}";
            }
            return baseLabel;
        }
    }

    public ProcessActivityLevel ActivityLevel
    {
        get => _activityLevel;
        set
        {
            if (_activityLevel != value)
            {
                _activityLevel = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsActiveTraffic));
                OnPropertyChanged(nameof(IsBlockedAttempts));
            }
        }
    }

    public bool IsActiveTraffic => ActivityLevel == ProcessActivityLevel.ActiveAllowed;
    public bool IsBlockedAttempts => ActivityLevel == ProcessActivityLevel.BlockedAttempts;

    public string ActivityTooltip
    {
        get => _activityTooltip;
        set
        {
            if (_activityTooltip != value)
            {
                _activityTooltip = value;
                OnPropertyChanged();
            }
        }
    }

    public string BandwidthSpeedText
    {
        get => _bandwidthSpeedText;
        set
        {
            if (_bandwidthSpeedText != value)
            {
                _bandwidthSpeedText = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasActiveBandwidth
    {
        get => _hasActiveBandwidth;
        set
        {
            if (_hasActiveBandwidth != value)
            {
                _hasActiveBandwidth = value;
                OnPropertyChanged();
            }
        }
    }

    public double DownloadBps
    {
        get => _downloadBps;
        set
        {
            if (Math.Abs(_downloadBps - value) > 0.01)
            {
                _downloadBps = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalBps));
            }
        }
    }

    public double UploadBps
    {
        get => _uploadBps;
        set
        {
            if (Math.Abs(_uploadBps - value) > 0.01)
            {
                _uploadBps = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalBps));
            }
        }
    }

    public double TotalBps => _downloadBps + _uploadBps;

    private ProcessActivityLevel _lastTooltipLevel = (ProcessActivityLevel)(-1);
    private int _lastActiveSockets = -1;
    private DateTime _lastTooltipActivityUtc = DateTime.MinValue;
    private DateTime _lastTooltipBlockedUtc = DateTime.MinValue;
    private bool _lastHasBandwidth;

    public void UpdateActivity(ProcessTrafficTracker tracker)
    {
        var activity = tracker.GetActivity(AppPath, Verdict);
        ActivityLevel = activity.Level;
        DownloadBps = activity.DownloadBps;
        UploadBps = activity.UploadBps;
        BandwidthSpeedText = activity.FormattedSpeed;
        HasActiveBandwidth = activity.HasBandwidth;
        LastActiveText = FormatLastActive(LastActiveUtc(activity, LastLoggedUtc), DateTime.UtcNow, activity.Level != ProcessActivityLevel.Idle);
        if (Rule.ExpiresUtc != null) OnPropertyChanged(nameof(ExpiryText));

        if (!HasCountry)
        {
            var liveEp = activity.LastEndpoint ?? activity.LastBlockedEndpoint;
            if (!string.IsNullOrEmpty(liveEp))
            {
                var liveIp = NetworkEndpoint.ExtractAddress(liveEp);
                var liveGeo = GeoCountry.Lookup(liveIp);
                if (liveGeo.HasCountry)
                {
                    UpdateGeo(liveGeo);
                }
            }
        }

        bool needsTooltipUpdate = string.IsNullOrEmpty(_activityTooltip)
            || _lastTooltipLevel != activity.Level
            || _lastHasBandwidth != activity.HasBandwidth
            || _lastActiveSockets != activity.ActiveSockets
            || (activity.Level != ProcessActivityLevel.Idle && (_lastTooltipActivityUtc != activity.LastActivityUtc || _lastTooltipBlockedUtc != activity.LastBlockedUtc));

        if (needsTooltipUpdate)
        {
            _lastTooltipLevel = activity.Level;
            _lastHasBandwidth = activity.HasBandwidth;
            _lastActiveSockets = activity.ActiveSockets;
            _lastTooltipActivityUtc = activity.LastActivityUtc;
            _lastTooltipBlockedUtc = activity.LastBlockedUtc;
            ActivityTooltip = tracker.FormatTooltip(AppPath, Verdict);
        }
    }

    public void InvalidateTooltip()
    {
        _activityTooltip = string.Empty;
    }

    public void RefreshIcon()
    {
        OnPropertyChanged(nameof(AppPath));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
