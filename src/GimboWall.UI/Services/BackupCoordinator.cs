using GimboWall.Common.Backups;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;

namespace GimboWall.UI.Services;

/// <summary>Scheduled and on-change backups, manual snapshots and safety backups.</summary>
public sealed class BackupCoordinator : IDisposable
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan ChangeDebounce = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PeriodicCheckInterval = TimeSpan.FromHours(1);

    private readonly FirewallService _fw;
    private readonly AppSettings _settings;
    private readonly Func<string?> _versionProvider;
    private readonly object _gate = new();
    // Rule changes schedule the debounce on the UI thread; _gate is held through slow folder I/O and must not block them.
    private readonly object _timerGate = new();
    private readonly System.Threading.Timer _periodicTimer;
    private System.Threading.Timer? _debounceTimer;
    private volatile bool _disposed;
    private bool _suppressSettingsEvent;
    private bool _autoBackupFailing;

    public event Action<BackupCreateResult>? BackupCompleted;

    public BackupCoordinator(FirewallService fw, AppSettings settings, Func<string?>? versionProvider = null)
    {
        _fw = fw ?? throw new ArgumentNullException(nameof(fw));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _versionProvider = versionProvider ?? (() => UpdateService.GetCurrentVersionLabel());

        _fw.Store.Changed += OnRuleStoreChanged;
        AppSettings.Saved += OnSettingsSaved;

        _periodicTimer = new System.Threading.Timer(
            _ => TryRunAutoBackup(),
            null,
            StartupDelay,
            PeriodicCheckInterval);
    }

    public BackupCreateResult CreateManualBackup()
    {
        BackupCreateResult result;
        lock (_gate)
        {
            if (_disposed)
            {
                return new BackupCreateResult { Success = false, ErrorMessage = "Coordinator disposed." };
            }
            if (Unread() is { } unread) return unread;

            result = BackupService.CreateBackup(
                _fw.Store.All,
                _settings,
                BackupReason.Manual,
                _versionProvider());
        }

        if (result.Success && !result.SkippedUnchanged)
        {
            BackupCompleted?.Invoke(result);
        }

        return result;
    }

    /// <summary>rules.json unread since the start (held by a scanner): the list is empty, not the user's. Saved as a backup it
    /// would push out a real one, and a restore after it would leave nothing to go back to.</summary>
    private BackupCreateResult? Unread()
    {
        if (_fw.Store.LoadFailed) _fw.Store.TakeInOthers();
        return _fw.Store.LoadFailed ? new BackupCreateResult { Success = false, ErrorMessage = Strings.T("RulesFileHeld") } : null;
    }

    public BackupCreateResult CreateSafetyBackup(BackupReason reason)
    {
        BackupCreateResult result;
        lock (_gate)
        {
            if (_disposed)
            {
                return new BackupCreateResult { Success = false, ErrorMessage = "Coordinator disposed." };
            }
            if (Unread() is { } unread) return unread;

            result = BackupService.CreateBackup(
                _fw.Store.All,
                _settings,
                reason,
                _versionProvider());
        }

        if (result.Success && !result.SkippedUnchanged)
        {
            BackupCompleted?.Invoke(result);
        }

        return result;
    }

    public void TriggerAutoCheckSoon()
    {
        lock (_timerGate)
        {
            if (_disposed || !_settings.AutoBackupEnabled) return;
            _debounceTimer?.Dispose();
            _debounceTimer = new System.Threading.Timer(
                _ => TryRunAutoBackup(),
                null,
                TimeSpan.FromSeconds(1),
                Timeout.InfiniteTimeSpan);
        }
    }

    private void OnRuleStoreChanged()
    {
        ScheduleDebounceIfOnChange();
    }

    private void OnSettingsSaved()
    {
        if (_suppressSettingsEvent) return;
        ScheduleDebounceIfOnChange();
    }

    private void ScheduleDebounceIfOnChange()
    {
        lock (_timerGate)
        {
            if (_disposed || !_settings.AutoBackupEnabled) return;
            if (_settings.AutoBackupFrequency != BackupFrequency.OnChange) return;

            _debounceTimer?.Dispose();
            _debounceTimer = new System.Threading.Timer(
                _ => TryRunAutoBackup(),
                null,
                ChangeDebounce,
                Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>A full disk or a locked folder fails every hour: logged once per run of failures.</summary>
    private void ReportAutoBackupFailure(Exception error)
    {
        if (_autoBackupFailing) return;
        _autoBackupFailing = true;
        App.LogError("AutoBackup", error);
    }

    private void TryRunAutoBackup()
    {
        // Runs on a timer thread, where an unhandled exception ends the whole process.
        try
        {
            RunAutoBackup();
        }
        catch (Exception ex)
        {
            ReportAutoBackupFailure(ex);
        }
    }

    private void RunAutoBackup()
    {
        BackupCreateResult? result = null;

        lock (_gate)
        {
            // An unread rules.json leaves an empty list: backed up, it would push a real backup out.
            if (_disposed || !_settings.AutoBackupEnabled || _fw.Store.LoadFailed) return;

            result = BackupService.RunAutoBackupIfDue(
                _fw.Store.All,
                _settings,
                _versionProvider());

            // Dispose no longer waits for the backup: once it ran, the exit saves the settings itself, and this older copy
            // written afterwards would undo it. _timerGate makes the check and the (local, quick) save one step.
            if (result.Success && !result.SkippedUnchanged)
            {
                lock (_timerGate)
                {
                    if (_disposed) return;
                    _suppressSettingsEvent = true;
                    try
                    {
                        _settings.Save();
                    }
                    finally
                    {
                        _suppressSettingsEvent = false;
                    }
                }
            }
        }

        if (result is { Success: false })
            ReportAutoBackupFailure(new System.IO.IOException(result.ErrorMessage ?? "Automatic backup failed."));
        else if (result != null)
            _autoBackupFailing = false;

        if (result is { Success: true, SkippedUnchanged: false })
        {
            BackupCompleted?.Invoke(result);
        }
    }

    /// <summary>Does not wait for a running backup: on a sleeping NAS that would hold the exit for the network timeout.
    /// Backups are written atomically, so one cut off by the exit leaves no broken file.</summary>
    public void Dispose()
    {
        lock (_timerGate)
        {
            if (_disposed) return;
            _disposed = true;
            _fw.Store.Changed -= OnRuleStoreChanged;
            AppSettings.Saved -= OnSettingsSaved;
            _periodicTimer.Dispose();
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
    }
}

