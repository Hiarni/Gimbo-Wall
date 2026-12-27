using System.Windows;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.UI.Popup;
using Application = System.Windows.Application;

namespace GimboWall.UI.Services;

public class PromptManager
{
    private static PromptManager? _instance;
    public static PromptManager Instance => _instance ??= new PromptManager();

    private FirewallService? _svc;
    /// <summary>The engine, for views that only read rule state (traffic list).</summary>
    internal FirewallService? Firewall => _svc;
    private MainWindow? _mainWindow;
    private PromptStackWindow? _activeStack;
    private readonly HashSet<string> _pendingKeys = new(StringComparer.OrdinalIgnoreCase);
    // Uptime, not the clock: set back, it would keep a "not now" for as long as it was set back.
    private readonly Dictionary<string, long> _snoozeUntil = new(StringComparer.OrdinalIgnoreCase);
    // Answered, but the verdict is not stored yet: a blocked retry in between must not ask again.
    private readonly HashSet<string> _deciding = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _verdictGate = new(1, 1);

    /// <summary>
    /// Minimum time between two prompts for the same app after the user closed one
    /// without deciding. Blocked retries fire every few seconds, so without this the
    /// prompt would reopen immediately and trap the user in a loop.
    /// </summary>
    private static readonly TimeSpan RepromptCooldown = TimeSpan.FromSeconds(60);
    private const int MaxCards = 20;

    public void Initialize(FirewallService svc, MainWindow mainWindow)
    {
        _svc = svc;
        _mainWindow = mainWindow;
    }

    public bool HasOpenPrompts()
    {
        return _activeStack != null && _activeStack.IsVisible && _activeStack.ActiveCount > 0;
    }

    /// <summary>
    /// Quiet mode: no card now, the program stays blocked and waits in Notifications for a decision.
    /// A card that is already open stays and keeps its retries.
    /// </summary>
    internal static bool HeldByQuietMode(AppSettings? settings, bool cardOpen, DateTime nowUtc)
        => !cardOpen && settings?.ArePromptsPaused(nowUtc) == true;

    public void Enqueue(ConnectionEvent ev)
    {
        var app = Application.Current;
        if (app == null) return;

        app.Dispatcher.BeginInvoke(() =>
        {
            try
            {
                var key = AppRule.Normalize(ev.AppPath);
                if (_snoozeUntil.TryGetValue(key, out var until))
                {
                    if (Environment.TickCount64 < until) return;
                    _snoozeUntil.Remove(key);
                }
                if (_deciding.Contains(key)) return;
                if (HeldByQuietMode(App.Settings, _pendingKeys.Contains(key), DateTime.UtcNow))
                {
                    _mainWindow?.RecordPendingDecision(ev);
                    return;
                }
                if (!_pendingKeys.Add(key)) return;
                // A program copying itself under new names must not bury the stack: past the cap it waits in the notifications.
                if (_activeStack is { ActiveCount: >= MaxCards })
                {
                    _pendingKeys.Remove(key);
                    _mainWindow?.RecordPendingDecision(ev);
                    return;
                }

                AutoBlockToast.CloseAll();
                AppInfoToast.CloseAll(keepUrgent: true);
                _mainWindow?.HoldUpdateNoticeForPrompts();

                // IsLoaded turns true only after Show has been processed, so a second event in
                // between would open a second window: the reference alone decides.
                if (_activeStack == null)
                {
                    _activeStack = new PromptStackWindow();
                    _activeStack.CardResolved += OnCardResolved;
                    _activeStack.Closed += (sender, _) =>
                    {
                        if (!ReferenceEquals(_activeStack, sender)) return;
                        _activeStack = null;
                        _pendingKeys.Clear();
                        _mainWindow?.ShowHeldUpdateNotice();
                    };
                    _activeStack.AddCard(ev);
                    _activeStack.Show();
                }
                else
                {
                    _activeStack.AddCard(ev);
                }

                PromptSoundService.PlayPromptSound();
            }
            catch
            {
            }
        });
    }

    private void OnCardResolved(PromptCardControl card, PopupDecision decision, bool timedOut)
    {
        var key = AppRule.Normalize(card.Event.AppPath);
        _pendingKeys.Remove(key);

        if (_svc != null && Overruled(timedOut, decision) && IsDecided(_svc, card.Event)) return;

        if (decision == PopupDecision.Dismiss)
        {
            // "Not now": keep the app pending (the engine already holds its traffic)
            // but save no verdict, so the next connection attempt asks again later.
            var minutes = App.Settings.PromptReminderMinutes;
            var due = Environment.TickCount64 + (long)(minutes > 0 ? TimeSpan.FromMinutes(minutes) : RepromptCooldown).TotalMilliseconds;
            _snoozeUntil[key] = due;
            if (minutes > 0) ScheduleReminder(card.Event, key, due);
        }
        else
        {
            _snoozeUntil.Remove(key);
        }

        if (_svc == null) return;

        var ev = card.Event;
        var alsoInbound = card.AlsoInbound;
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        _deciding.Add(key);
        Task.Run(async () =>
        {
            // One verdict at a time: "allow all" must not race N rule writes against each other.
            await _verdictGate.WaitAsync().ConfigureAwait(false);
            try
            {
                // Decided from the list or the tray while this one waited its turn: that one is newer.
                if (Overruled(timedOut, decision) && IsDecided(_svc, ev)) return;
                switch (decision)
                {
                    case PopupDecision.AllowAlways:
                        _svc.AllowRequest(ev, alsoInbound, permanent: true);
                        _mainWindow?.Dispatcher.BeginInvoke(() => _mainWindow.RefreshRules());
                        break;
                    case PopupDecision.AllowOnce:
                        _svc.AllowRequest(ev, alsoInbound, permanent: false);
                        break;
                    case PopupDecision.BlockAlways:
                        _svc.BlockRequest(ev, timedOut);
                        _mainWindow?.Dispatcher.BeginInvoke(() => _mainWindow.RefreshRules());
                        if (timedOut)
                        {
                            _mainWindow?.Dispatcher.BeginInvoke(() => _mainWindow.RecordAutoBlock(ev, alsoInbound));
                        }
                        break;
                    default:
                        // No verdict: the app stays pending and will prompt again.
                        _mainWindow?.Dispatcher.BeginInvoke(() => _mainWindow.RecordPendingDecision(ev));
                        break;
                }

                if (decision != PopupDecision.Dismiss)
                {
                    _mainWindow?.Dispatcher.BeginInvoke(() => _mainWindow.CleanPendingDecisionNotifications());
                }
            }
            catch { }
            finally
            {
                _verdictGate.Release();
                _ = dispatcher.BeginInvoke(() => _deciding.Remove(key));
            }
        });
    }

    /// <summary>
    /// Shows the prompt again once the reminder time is up, even if the app made no new attempt.
    /// A decision in between, a later "not now" (new due time) or the app having quit cancels it.
    /// </summary>
    private void ScheduleReminder(ConnectionEvent ev, string key, long due)
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(0, due - Environment.TickCount64)) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!_snoozeUntil.TryGetValue(key, out var current) || current != due) return;
            if (_svc == null || !IsStillUndecided(_svc, ev)) return;
            _snoozeUntil.Remove(key);
            Enqueue(ev);
        };
        timer.Start();
    }

    /// <summary>Answers a decision made elsewhere meanwhile beats: the auto-block of a timed-out card must not overrule an allow,
    /// nor a stale "Allow once" a block (it would open a program the list shows as blocked), a mode or a protection change;
    /// "Later" would only note an open decision that is made.</summary>
    internal static bool Overruled(bool timedOut, PopupDecision decision) =>
        timedOut || decision is PopupDecision.AllowOnce or PopupDecision.Dismiss;

    private static bool IsDecided(FirewallService svc, ConnectionEvent ev) =>
        IsDecided(svc.IsMasterOn, svc.Mode, svc.Store.TryGet(ev.AppPath, out var rule) ? rule : null, ev.Direction,
            svc.TryGetSession(ev.AppPath, ev.ProcessId, out _));

    /// <summary>
    /// True when the app needs no prompt any more: off, Killswitch or BlockAll (an allow there would
    /// write a permanent rule), a rule that settles the direction, or a one-time allow.
    /// </summary>
    internal static bool IsDecided(bool protectionOn, FirewallMode mode, AppRule? rule, Direction direction, bool hasSession) =>
        !protectionOn || mode != FirewallMode.Ask || rule?.AsksFor(direction) == false || hasSession;

    private static bool IsStillUndecided(FirewallService svc, ConnectionEvent ev)
    {
        if (IsDecided(svc, ev)) return false;
        try
        {
            // shortcut: a reused PID of another program would still count as running; harmless, the prompt names the app.
            using var p = System.Diagnostics.Process.GetProcessById(ev.ProcessId);
            return !p.HasExited;
        }
        catch
        {
            return false;
        }
    }

    public void ShowPreview(PopupPosition position, int monitorIndex)
    {
        PromptStackWindow.ShowPreview(position, monitorIndex);
    }

    public void DismissPreview()
    {
        PromptStackWindow.DismissPreview();
    }
}
