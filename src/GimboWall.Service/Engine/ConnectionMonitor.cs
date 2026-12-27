using System.Diagnostics;
using System.Net;
using GimboWall.Common.Models;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

public sealed class ConnectionMonitor : IDisposable
{
    public event Action<ConnectionEvent>? OnNewConnection;
    private Timer? _timer;
    private readonly Dictionary<string, DateTime> _seen = new();
    private readonly object _seenLock = new();
    private readonly HashSet<int> _ownPids;
    private readonly WfpBlockWatcher _blockWatcher = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> _lastAllowedLogged = new(StringComparer.OrdinalIgnoreCase);
    private FirewallService? _svc;
    private int _polling;

    /// <summary>How long a connection stays "already reported" before it can trigger a new prompt.</summary>
    private static readonly TimeSpan SeenTtl = TimeSpan.FromSeconds(30);

    /// <summary>Upper bound for the deduplication table before expired entries are dropped.</summary>
    private const int SeenCapacity = 5000;

    public ConnectionMonitor()
    {
        _ownPids = new HashSet<int> { Environment.ProcessId, Process.GetCurrentProcess().Id };
        _blockWatcher.OnBlockedConnection += HandleBlockedConnection;
    }

    public void Start(FirewallService svc)
    {
        _svc = svc;
        lock (_seenLock) _seen.Clear();
        _timer?.Dispose();
        _blockWatcher.Start();
        // Polls the connection table every second.
        _timer = new Timer(_ => Poll(), null, 500, 1000);
    }

    public void KeepAuditing() => _blockWatcher.KeepAuditing();

    public void Stop(bool restoreAudit = true)
    {
        _timer?.Dispose();
        _timer = null;
        _blockWatcher.Stop(restoreAudit);
    }

    private void HandleBlockedConnection(ConnectionEvent ev)
    {
        if (_svc == null || !_svc.IsMasterOn) return;

        if (_ownPids.Contains(ev.ProcessId)) return;
        if (EngineOwnership.IsOwnExe(ev.AppPath)) return;

        var rawPath = ev.AppPath;
        var rawPid = ev.ProcessId;

        if (HostAppResolver.TryResolveHost(ev.ProcessId, ev.AppPath, out var hostPath, out var hostPid))
        {
            ev = ev with { AppPath = hostPath, ProcessId = hostPid };
        }

        _svc.RecordBlockedActivity(ev);

        if (ShouldSkipPrompt(ev.AppPath, ev.ProcessId, ev.Direction))
        {
            // Self-healing: a block of an allowed app or its helper (e.g. WebView2) re-applies the allow for both.
            // The only place WebView2 gets allowed: a helper of a host app that is not allowed stays blocked.
            // shortcut: Windows Firewall rules work per EXE and the WebView2 runtime is shared, so once one host app
            // is allowed the runtime gets through for every host app until the next start; upgrade with per-process WFP filters.
            // A helper the user blocked by its own rule (e.g. msedgewebview2.exe) stays blocked whatever host it names.
            var isHelper = !string.IsNullOrEmpty(rawPath) && !rawPath.Equals(ev.AppPath, StringComparison.OrdinalIgnoreCase)
                && !(_svc.Store.TryGet(rawPath, out var helperRule) && helperRule.EffectiveOutboundVerdict == Verdict.Block);
            // Only the blocked direction tells of a lost allow: drops the user blocked (inbound mDNS) must not rewrite the rules.
            if (_svc.Store.TryGet(ev.AppPath, out var r) && r.GetVerdictFor(ev.Direction) == Verdict.Allow)
            {
                // It only ever gets outbound: a blocked inbound (mDNS) tells of no lost allow and would rewrite the rules each time.
                if (isHelper && ev.Direction == Direction.Outbound) _svc.ReenforceHelper(rawPath, rawPid, ev.AppPath, ev.ProcessId);
                _svc.ReenforceAllow(ev.AppPath, ev.ProcessId);
            }
            // Only a one-time allow that opened outbound: one for inbound alone must not let the shared runtime out.
            else if (isHelper && _svc.OnceAllowCovers(ev.AppPath, ev.ProcessId, Direction.Outbound))
            {
                if (ev.Direction == Direction.Outbound) _svc.ReenforceHelper(rawPath, rawPid, ev.AppPath, ev.ProcessId);
            }
            // Blocked in a direction its one-time allow opened: the rule is gone (firewall reset), lay it again.
            else if (!isHelper && _svc.OnceAllowCovers(ev.AppPath, ev.ProcessId, ev.Direction))
            {
                _svc.ReenforceOnceAllow(ev.AppPath, ev.ProcessId);
            }
            return;
        }

        // Shared service hosts are never held or asked about: one rule on svchost.exe hits every service, and default-deny covers the rest.
        if (RealFirewall.IsSharedServiceHost(ev.AppPath)) return;

        // Defender started from a new platform folder (monthly update) is no unknown program: its core allow lags behind, renew it.
        if (RealFirewall.HasCoreAllow(ev.AppPath))
        {
            _svc.ReenforceAllow(ev.AppPath, ev.ProcessId);
            return;
        }

        // As in Poll: it stays on the machine, and Windows blocks a Store app's whatever the answer.
        if (IsLoopback(ev.RemoteAddress)) return;

        if (!(_svc.Store.TryGet(ev.AppPath, out var asking) && asking.AsksFor(ev.Direction)))
            _svc.HoldPending(ev);
        if (_svc.Mode == FirewallMode.BlockAll || _svc.Mode == FirewallMode.Killswitch)
        {
            _svc.NotifyUnknownBlocked(ev);
            return;
        }
        try
        {
            OnNewConnection?.Invoke(ev);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    internal static bool IsLoopback(string? address) => IPAddress.TryParse(address, out var ip) && IPAddress.IsLoopback(ip);

    private void Poll()
    {
        if (_svc == null || !_svc.IsMasterOn) return;
        if (Interlocked.Exchange(ref _polling, 1) == 1) return;
        try
        {
            var conns = GetTcpConnections(out var listening);
            foreach (var c in conns)
            {
                string key = $"{c.Pid}:{c.Remote}:{c.Port}";
                if (!IsNewConnection(key)) continue;
                string? path = GetPath(c.Pid);
                if (path == null) continue;
                if (_ownPids.Contains(c.Pid)) continue;
                if (EngineOwnership.IsOwnExe(path)) continue;

                var pid = c.Pid;
                if (HostAppResolver.TryResolveHost(c.Pid, path, out var hostPath, out var hostPid))
                {
                    path = hostPath;
                    pid = hostPid;
                }

                var ev = new ConnectionEvent
                {
                    AppPath = path,
                    RemoteAddress = c.Remote,
                    RemotePort = c.Port,
                    LocalPort = c.LocalPort,
                    // A connection on one of the process's listening ports was accepted, not opened.
                    Direction = listening.Contains((c.Pid, c.LocalPort)) ? Direction.Inbound : Direction.Outbound,
                    ProcessId = pid,
                    Protocol = "TCP"
                };

                if (ShouldSkipPrompt(path, pid))
                {
                    if (_svc.Store.TryGet(path, out var rule))
                    {
                        if (rule.Verdict == Verdict.Block)
                        {
                            _svc.RecordBlockedActivity(ev);
                        }
                        else if (rule.Verdict == Verdict.Allow)
                        {
                            TryRecordAllowedActivity(ev);
                        }
                    }
                    continue;
                }

                // Established, so some rule let it through; holding a shared service host would cut DNS (see above).
                if (RealFirewall.IsSharedServiceHost(path) || RealFirewall.HasCoreAllow(path)) continue;

                // Another copy got through on an allow-once path rule: ask, but do not hold, or the allowed copy is cut too.
                // shortcut: Windows rules are per path, so the copy keeps getting through until the user answers; upgrade with per-process WFP filters.
                if (_svc.HasAllowOnceFor(path))
                {
                    TryRecordAllowedActivity(ev);
                    if (_svc.Mode == FirewallMode.Ask) OnNewConnection?.Invoke(ev);
                    continue;
                }

                _svc.HoldPending(ev);
                if (_svc.Mode == FirewallMode.BlockAll || _svc.Mode == FirewallMode.Killswitch)
                {
                    _svc.NotifyUnknownBlocked(ev);
                    _svc.RecordBlockedActivity(ev);
                    continue;
                }
                OnNewConnection?.Invoke(ev);
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        finally { Interlocked.Exchange(ref _polling, 0); }
    }

    /// <summary>Entries expire on their own, so the table stays bounded and clearing it never bursts duplicate prompts.</summary>
    private bool IsNewConnection(string key)
    {
        lock (_seenLock)
        {
            var now = DateTime.UtcNow;
            if (_seen.TryGetValue(key, out var seenAt) && now >= seenAt && (now - seenAt) < SeenTtl)
                return false;

            _seen[key] = now;

            if (_seen.Count > SeenCapacity)
            {
                var cutoff = now - SeenTtl;
                foreach (var pair in _seen)
                {
                    if (pair.Value < cutoff) _seen.Remove(pair.Key);
                }
            }
            return true;
        }
    }

    // direction is only passed where Windows reported it (block events); the connection table cannot tell.
    private bool ShouldSkipPrompt(string path, int pid, Direction? direction = null)
    {
        if (_svc == null) return true;
        if (_svc.Mode == FirewallMode.Killswitch)
        {
            _svc.ReenforceBlock(path, pid);
            return true;
        }
        if (_svc.Store.TryGet(path, out var existing))
        {
            // Allowed one way, never asked about this way: ask instead of blocking silently. Unless a one-time allow of this
            // direction runs (its rule was laid over by its package's rule): then the caller lays it again.
            if (direction is { } dir && existing.AsksFor(dir)) return _svc.OnceAllowCovers(path, pid, dir);
            if (existing.Verdict == Verdict.Block)
                _svc.ReenforceBlock(path, pid);
            // Only a block event shows a lost allow; an open connection proves it works and would only rewrite the rules.
            else if (direction is { } d && existing.GetVerdictFor(d) == Verdict.Allow)
                _svc.ReenforceAllow(path, pid);
            return true;
        }
        // Sessions are one-time allows only.
        return _svc.TryGetSession(path, pid, out _);
    }

    private void TryRecordAllowedActivity(ConnectionEvent ev)
    {
        if (_svc == null) return;
        var key = $"{ev.AppPath}|{ev.RemoteAddress}";
        var now = DateTime.UtcNow;

        if (_lastAllowedLogged.TryGetValue(key, out var lastTime))
        {
            if (now >= lastTime && (now - lastTime).TotalSeconds < 60.0)
                return;
        }

        _lastAllowedLogged[key] = now;

        if (_lastAllowedLogged.Count > 1000)
        {
            var cutoff = now.AddMinutes(-5);
            foreach (var pair in _lastAllowedLogged)
            {
                if (pair.Value < cutoff) _lastAllowedLogged.TryRemove(pair.Key, out _);
            }
        }

        _svc.RecordAllowedActivity(ev);
    }

    private static string? GetPath(int pid) => ProcessIdentity.GetImagePath(pid);

    private static List<(int Pid, string Remote, int Port, int LocalPort)> GetTcpConnections(out HashSet<(int Pid, int Port)> listening)
    {
        var list = new List<(int, string, int, int)>();
        listening = [];
        foreach (var v6 in new[] { false, true })
        {
            foreach (var c in ProcessIdentity.ReadTcpConnections(v6))
            {
                if (c.State == ProcessIdentity.TcpStateListen) listening.Add((c.Pid, c.LocalPort));
                // Loopback stays on the machine: asking about it or holding it would cut local services.
                else if ((c.State is ProcessIdentity.TcpStateSynSent or ProcessIdentity.TcpStateEstablished) && c.HasRemote && !IPAddress.IsLoopback(c.Remote))
                    list.Add((c.Pid, c.Remote.ToString(), c.RemotePort, c.LocalPort));
            }
        }
        return list;
    }

    public void Dispose()
    {
        Stop();
        _blockWatcher.Dispose();
    }
}

