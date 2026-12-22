using System.Diagnostics;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GimboWall.Service;

/// <summary>Runs the engine only while the desktop app is closed, so both never rewrite the same rules; mode and state come from the settings file.</summary>
public sealed class Worker : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SignerCheckInterval = TimeSpan.FromSeconds(60);

    private readonly FirewallService _fw = new();
    private long _nextSignerCheck;
    private volatile bool _stopping;
    // Notices whose file was held when they came: saved again each tick, else the reason for a withdrawn allow was lost.
    private readonly List<NotificationStore> _unsaved = [];

    public Worker()
    {
        // Notices written here are read by the app later, so they follow the user's language.
        GimboWall.Common.I18n.Strings.Current = AppSettings.Load().Language;
        // A fresh store per notice: a refreshed unread one is only marked dirty, so it is flushed right away.
        _fw.OnSelfCheckNotice += n =>
        {
            var store = new NotificationStore();
            store.Add(n.Kind, n.AppPath, n.AppName, n.Detail);
            KeepUntilSaved(store);
        };
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Worker: {ex.Message}");
            }

            try
            {
                await Task.Delay(PollInterval, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void KeepUntilSaved(NotificationStore store)
    {
        if (!store.Flush()) lock (_unsaved) _unsaved.Add(store);
    }

    private void Tick()
    {
        lock (_unsaved) _unsaved.RemoveAll(s => s.Flush());
        var uiRunning = EngineOwnership.IsUiRunning();

        if (uiRunning)
        {
            // The app takes over with the machine still closed; a full Disable would open it until the app's enable is done.
            if (_fw.IsEnabled)
            {
                if (AppSettings.Load().FirewallEnabled) _fw.HandOver();
                else _fw.Disable();
            }
            return;
        }

        var settings = AppSettings.Load();
        // Unreadable this tick (held by a scanner or backup): its defaults would switch the mode, keep what runs.
        if (settings.LoadFailed) return;
        // The user may switch the language in the app; notices written here follow it without a restart.
        GimboWall.Common.I18n.Strings.Current = settings.Language;

        if (!settings.FirewallEnabled)
        {
            if (_fw.IsEnabled) _fw.Disable();
            // A crash between the default-deny and saving "on" left a heartbeat nobody renews: the recovery task then
            // waited for this running service for ever, with the machine closed and protection shown as off.
            else GimboWall.Service.Wfp.PolicyRecovery.ClearHeartbeat();
            return;
        }

        if (!_fw.IsEnabled)
        {
            // Enable reloads the rules the app changed while it owned the engine.
            _fw.Enable(settings.FirewallMode);
            return;
        }

        // The desktop application may have changed the rules while it was running.
        if (_fw.Store.ReloadIfChanged())
        {
            _fw.ReapplyAllowRules();
        }

        // A portable copy beside this service saves a restored mode only to the settings. After the rules: lifting the
        // killswitch lays them, and an old list would open what the restored one blocks.
        if (settings.FirewallMode != FirewallMode.Disabled && settings.FirewallMode != _fw.Mode) _fw.SetMode(settings.FirewallMode);

        // Uptime, not the clock: set back, it would pause the check until it catches up.
        if (Environment.TickCount64 < _nextSignerCheck) return;
        _nextSignerCheck = Environment.TickCount64 + (long)SignerCheckInterval.TotalMilliseconds;
        // With the app closed nobody else notices a swapped program; the app shows the notice on its next start.
        var notifications = new NotificationStore();
        foreach (var rule in _fw.Store.All)
        {
            // Network paths are skipped: an offline share would stall the loop.
            if (string.IsNullOrWhiteSpace(rule.AppPath) || NetworkPath.IsRemote(rule.AppPath) || EngineOwnership.IsOwnExe(rule.AppPath)) continue;
            // The first pass after boot hashes every program; the app logging on or a stop must not wait for it.
            if (_stopping || EngineOwnership.IsUiRunning()) break;
            var r = rule;
            SignerCheck.Run(ref r, _fw, notifications);
        }
        // A refreshed unread notice is only marked dirty.
        KeepUntilSaved(notifications);
    }

    public override async Task StopAsync(CancellationToken ct)
    {
        // The loop ends first: a tick still running could enable the engine again after the restore below.
        _stopping = true;
        await base.StopAsync(ct);
        // On a Windows shutdown a Disable would start every boot unprotected: the handover keeps the default-deny, and the
        // armed recovery task opens the machine if no engine takes over within minutes. Any other stop (uninstall, sc stop) restores.
        if (ShutdownLifetime.SystemShuttingDown && _fw.IsEnabled && AppSettings.Load().FirewallEnabled) _fw.HandOver();
        else if (!_fw.Disable())
        {
            Debug.WriteLine("Worker: the firewall policy could not be restored while stopping the service.");
        }
    }
}

/// <summary>Service lifetime that records a Windows shutdown before the host stops the worker.</summary>
internal sealed class ShutdownLifetime : WindowsServiceLifetime
{
    public static volatile bool SystemShuttingDown;

    public ShutdownLifetime(IHostEnvironment environment, IHostApplicationLifetime applicationLifetime, ILoggerFactory loggerFactory,
        IOptions<HostOptions> optionsAccessor, IOptions<WindowsServiceLifetimeOptions> windowsServiceOptionsAccessor)
        : base(environment, applicationLifetime, loggerFactory, optionsAccessor, windowsServiceOptionsAccessor)
    {
        // Without SERVICE_ACCEPT_SHUTDOWN the SCM never calls OnShutdown.
        CanShutdown = true;
    }

    protected override void OnShutdown()
    {
        SystemShuttingDown = true;
        base.OnShutdown();
    }
}
