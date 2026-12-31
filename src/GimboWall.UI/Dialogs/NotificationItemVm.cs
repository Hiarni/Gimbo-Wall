using System.ComponentModel;
using System.Runtime.CompilerServices;
using GimboWall.Common.I18n;
using GimboWall.Common.Models;

namespace GimboWall.UI.Dialogs;

public sealed class NotificationItemVm : INotifyPropertyChanged
{
    private string _title = "";
    private string _description = "";
    private string _actionLabel = "";
    private string _blockLabel = "";
    private bool _showAction;
    private bool _showBlockAction;
    private bool _isBusy;
    private bool _isResolved;
    private bool _isBlockedResolved;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; init; }
    public AppNotificationKind Kind { get; init; }
    public string? AppPath { get; init; }
    public string? AppName { get; init; }
    public bool Inbound { get; init; }
    public bool Highlight { get; init; }
    public string TimeLabel { get; init; } = "";
    public bool HasAppIcon => (Kind is AppNotificationKind.AutoBlocked or AppNotificationKind.SilentBlock or AppNotificationKind.AppVersionChanged or AppNotificationKind.AppExecutableChanged or AppNotificationKind.PendingDecision or AppNotificationKind.ForeignRule or AppNotificationKind.ForeignRuleKeptOff or AppNotificationKind.LargeUpload) && !string.IsNullOrWhiteSpace(AppPath);
    public bool IsInternetLost => Kind == AppNotificationKind.InternetLost;
    public bool IsInternetRestored => Kind == AppNotificationKind.InternetRestored;
    public bool IsWarning => Kind is AppNotificationKind.ProtectionOff or AppNotificationKind.RulesNotSaved or AppNotificationKind.StartupTaskRemoved;
    public bool IsFirewallRestored => Kind == AppNotificationKind.FirewallRestored;
    public bool IsUpdate => Kind == AppNotificationKind.UpdateAvailable;

    public string Title
    {
        get => _title;
        set => Set(ref _title, value);
    }

    public string Description
    {
        get => _description;
        set => Set(ref _description, value);
    }

    public string ActionLabel
    {
        get => _actionLabel;
        set => Set(ref _actionLabel, value);
    }

    public string BlockLabel
    {
        get => _blockLabel;
        set => Set(ref _blockLabel, value);
    }

    public bool ShowAction
    {
        get => _showAction;
        set
        {
            if (Set(ref _showAction, value))
                OnPropertyChanged(nameof(CanAct));
        }
    }

    public bool ShowBlockAction
    {
        get => _showBlockAction;
        set
        {
            if (Set(ref _showBlockAction, value))
                OnPropertyChanged(nameof(CanBlock));
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (Set(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanAct));
                OnPropertyChanged(nameof(CanBlock));
                OnPropertyChanged(nameof(CanDismiss));
            }
        }
    }

    public bool IsResolved
    {
        get => _isResolved;
        set
        {
            if (Set(ref _isResolved, value))
                OnPropertyChanged(nameof(CanBlock));
        }
    }

    public bool IsBlockedResolved
    {
        get => _isBlockedResolved;
        set => Set(ref _isBlockedResolved, value);
    }

    public bool CanAct => ShowAction && !IsBusy && !IsResolved;
    public bool CanBlock => ShowBlockAction && !IsBusy && !IsResolved;
    public bool CanDismiss => !IsBusy;
    public string DismissToolTip => Strings.T("DismissNotification");

    public void MarkBusy(string label)
    {
        IsBusy = true;
        ActionLabel = label;
    }

    public void MarkResolved(string title, string description, bool blocked = false)
    {
        IsBusy = false;
        IsResolved = true;
        IsBlockedResolved = blocked;
        ShowAction = false;
        ShowBlockAction = false;
        Title = title;
        Description = description;
        ActionLabel = title;
    }

    public static NotificationItemVm From(AppNotification n, bool highlight, bool isProtectionOn = false, bool isOnline = true)
    {
        var name = string.IsNullOrWhiteSpace(n.AppName)
            ? (string.IsNullOrWhiteSpace(n.AppPath) ? "" : System.IO.Path.GetFileName(n.AppPath))
            : n.AppName;

        bool isUpdateActive = true;
        if (n.Kind == AppNotificationKind.UpdateAvailable)
        {
            var verStr = (n.Detail ?? n.AppName ?? "").Trim().TrimStart('v', 'V');
            if (Version.TryParse(verStr, out var v))
            {
                isUpdateActive = v > Services.UpdateService.GetCurrentVersion();
            }
        }

        bool isProtectionOffActionActive = (n.Kind == AppNotificationKind.ProtectionOff) && !isProtectionOn;

        var (title, desc) = n.Kind switch
        {
            AppNotificationKind.SilentBlock => (
                Strings.T("SilentBlockTitle"),
                Strings.T("SilentBlockDesc", string.IsNullOrEmpty(name) ? "?" : name)),
            AppNotificationKind.PendingDecision => (
                Strings.T("PendingDecisionTitle"),
                string.IsNullOrWhiteSpace(n.Detail)
                    ? Strings.T("PendingDecisionDescNoRemote", string.IsNullOrEmpty(name) ? "?" : name)
                    : Strings.T(n.Inbound ? "PendingDecisionDescInbound" : "PendingDecisionDesc", string.IsNullOrEmpty(name) ? "?" : name, n.Detail)),
            AppNotificationKind.ProtectionOff => (
                Strings.T("NotifProtectionOffTitle"),
                isProtectionOn ? Strings.T("NotifProtectionOnDesc") : Strings.T("NotifProtectionOffDesc")),
            AppNotificationKind.UpdateAvailable => (
                Strings.T("NotifUpdateTitle"),
                isUpdateActive ? Strings.T("NotifUpdateDesc", n.Detail ?? "") : Strings.T("AlreadyUpdated")),
            AppNotificationKind.InternetLost => (
                Strings.T("NotifInternetLostTitle"),
                Strings.T("NotifInternetLostDesc")),
            AppNotificationKind.InternetRestored => (
                Strings.T("NotifInternetRestoredTitle"),
                Strings.T("NotifInternetRestoredDesc")),
            AppNotificationKind.AppVersionChanged => (
                Strings.T("NotifAppVersionChangedTitle"),
                string.IsNullOrWhiteSpace(n.Detail) ? Strings.T("NotifAppVersionChangedTitle") : n.Detail),
            AppNotificationKind.AppExecutableChanged => (
                Strings.T("NotifAppExecutableChangedTitle"),
                string.IsNullOrWhiteSpace(n.Detail) ? Strings.T("NotifAppExecutableChangedDesc", name) : n.Detail),
            AppNotificationKind.LargeUpload => (
                Strings.T("NotifLargeUploadTitle"),
                n.Detail ?? ""),
            AppNotificationKind.FirewallRestored => (
                Strings.T("NotifFirewallRestoredTitle"),
                Strings.T("NotifFirewallRestoredDesc")),
            AppNotificationKind.ForeignRule => (
                Strings.T("NotifForeignRuleTitle"),
                Strings.T("NotifForeignRuleDesc",
                    RuleTarget(System.IO.Path.GetFileName(n.AppPath), n.AppName),
                    RuleLabel(n.AppName))),
            AppNotificationKind.ForeignRuleKeptOff => (
                Strings.T("NotifForeignRuleKeptOffTitle"),
                Strings.T("NotifForeignRuleKeptOffDesc",
                    RuleTarget(System.IO.Path.GetFileName(n.AppPath), n.AppName),
                    RuleLabel(n.AppName))),
            AppNotificationKind.RulesNotSaved => (
                Strings.T("NotifRulesNotSavedTitle"),
                Strings.T("NotifRulesNotSavedDesc")),
            AppNotificationKind.StartupTaskRemoved => (
                Strings.T("UnsafeStartupTaskRemovedTitle"),
                Strings.T("UnsafeStartupLocation")),
            _ => (
                Strings.T("AutoBlockedTitle"),
                Strings.T("AutoBlockedDesc", string.IsNullOrEmpty(name) ? "?" : name))
        };

        var showAllow = (n.Kind is AppNotificationKind.AutoBlocked or AppNotificationKind.SilentBlock or AppNotificationKind.PendingDecision)
                        && !string.IsNullOrWhiteSpace(n.AppPath);
        var showBlock = n.Kind == AppNotificationKind.PendingDecision && !string.IsNullOrWhiteSpace(n.AppPath);
        var showInternetRecheck = n.Kind == AppNotificationKind.InternetLost && !isOnline;

        return new NotificationItemVm
        {
            Id = n.Id,
            Kind = n.Kind,
            AppPath = n.AppPath,
            AppName = name,
            Inbound = n.Inbound,
            Highlight = highlight,
            TimeLabel = FormatRelative(n.Timestamp, DateTime.UtcNow),
            Title = title,
            Description = desc,
            ShowAction = showAllow || n.Kind is AppNotificationKind.ForeignRule or AppNotificationKind.ForeignRuleKeptOff || isProtectionOffActionActive || (n.Kind is AppNotificationKind.UpdateAvailable && isUpdateActive) || showInternetRecheck,
            ShowBlockAction = showBlock,
            ActionLabel = n.Kind switch
            {
                AppNotificationKind.ProtectionOff => Strings.T("TurnProtectionOn"),
                AppNotificationKind.UpdateAvailable => Strings.T("OpenUpdateNotice"),
                AppNotificationKind.InternetLost => Strings.T("NotifInternetRecheck"),
                AppNotificationKind.PendingDecision => Strings.T("Allow"),
                AppNotificationKind.ForeignRule => Strings.T("NotifDisableRule"),
                AppNotificationKind.ForeignRuleKeptOff => Strings.T("NotifAllowRuleAgain"),
                _ => Strings.T("AutoBlockedUndo")
            },
            BlockLabel = Strings.T("Block")
        };
    }

    /// <summary>Store apps name their rules with a resource reference such as "@{Microsoft.WindowsTerminal_1.25…?ms-resource://…}": show the package name.</summary>
    internal static string RuleLabel(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        if (!name.StartsWith("@{", StringComparison.Ordinal)) return name;
        var end = name.IndexOfAny(['_', '?', '}'], 2);
        return end > 2 ? name[2..end] : name;
    }

    /// <summary>What a foreign rule opens. Without a program that is a Store app when the name is a package resource: Windows ties
    /// such a rule to the package, but reports it like one for all programs.</summary>
    internal static string RuleTarget(string? program, string? ruleName) =>
        !string.IsNullOrWhiteSpace(program) ? program
        : Strings.T(ruleName?.StartsWith("@{", StringComparison.Ordinal) == true ? "NotifStoreApp" : "NotifAnyProgram");

    internal static string FormatRelative(DateTime timestamp, DateTime nowUtc)
    {
        var utc = timestamp.Kind switch
        {
            DateTimeKind.Local => timestamp.ToUniversalTime(),
            DateTimeKind.Utc => timestamp,
            _ => DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)
        };
        var local = utc.ToLocalTime();
        var delta = nowUtc - utc; // not in local time, a clock change in between would add or lose an hour
        if (delta.TotalMinutes < 1) return Strings.T("NotifJustNow");
        if (delta.TotalHours < 1) return Strings.T("NotifMinutesAgo", Math.Max(1, (int)delta.TotalMinutes));
        if (delta.TotalDays < 1) return Strings.T("NotifHoursAgo", Math.Max(1, (int)delta.TotalHours));
        if (delta.TotalDays < 7) return Strings.T("NotifDaysAgo", Math.Max(1, (int)delta.TotalDays));
        return local.ToString("g", Views.LogStats.UiCulture);
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
