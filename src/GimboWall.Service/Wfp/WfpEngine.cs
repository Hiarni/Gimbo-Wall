using GimboWall.Common.Models;
using GimboWall.Service.Rules;

namespace GimboWall.Service.Wfp;

public sealed class WfpEngine : IDisposable
{
    private bool _enabled;

    public bool IsEnabled => _enabled;
    /// <summary>False when the default-deny does not really filter (no admin rights, Group Policy).</summary>
    public bool IsRealBlock { get; internal set; }

    /// <summary><paramref name="provisionRules"/> re-creates the saved allow rules after the core rules, before the default-deny starts, so no program loses connectivity at the switch.</summary>
    public bool TryEnable(Action? provisionRules = null)
    {
        if (_enabled)
        {
            provisionRules?.Invoke();
            return true;
        }

        // Enabled even when the real block cannot be applied (non-admin runs), so callers see a consistent state.
        _enabled = true;
        IsRealBlock = RealFirewall.TryEnableBlockAll(provisionRules);
        return true;
    }

    public bool Disable()
    {
        if (!_enabled) return true;
        Stop();
        // Always clean up: restores the policy and removes our rules even if blocking never started.
        return RealFirewall.Disable();
    }

    /// <summary>Lets go of the engine but leaves policy and rules in place for the next owner.</summary>
    public void Release()
    {
        if (!_enabled) return;
        // The capture lives on in original-profiles.json for the next owner: after the handover the profiles read as our own default-deny.
        Stop();
        RealFirewall.ForgetCaptureOnHandover();
    }

    private void Stop()
    {
        _enabled = false;
        IsRealBlock = false;
        RealFirewall.Deactivate();
    }

    public void AllowApp(string path, int pid = 0) { if (_enabled) RealFirewall.AllowApp(path, pid); }
    public void BlockApp(string path, int pid = 0, string? knownPfn = null) { if (_enabled) RealFirewall.BlockApp(path, pid, knownPfn); }
    public void ApplyAppRule(string path, Verdict inVerdict, Verdict outVerdict, int pid = 0, string? knownPfn = null) { if (_enabled) RealFirewall.ApplyAppRule(path, inVerdict, outVerdict, pid, knownPfn); }
    public void HoldApp(string path, int pid = 0) { if (_enabled) RealFirewall.HoldApp(path, pid); }
    public void RemoveApp(string path, int pid = 0, string? knownPfn = null) => RealFirewall.RemoveApp(path, pid, knownPfn);
    public void SetKillswitch(bool enable) { if (_enabled) RealFirewall.SetKillswitch(enable); }

    public void Dispose() => Disable();
}
