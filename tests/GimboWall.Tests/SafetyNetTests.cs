using System.Diagnostics;
using System.Text.RegularExpressions;
using GimboWall.Common;
using GimboWall.Service.Wfp;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>Breaks here stay unnoticed until the day they are needed: offline after a crash, or no update ever again.</summary>
public class SafetyNetTests
{
    /// <summary>One missing bracket, and the recovery task does nothing: the PC stays offline after a crash. Only parsed, never run.</summary>
    [Fact]
    public void TheRecoveryScriptParses()
    {
        Assert.Equal("0", ParseErrors(PolicyRecovery.BuildRecoveryScript()));
        Assert.NotEqual("0", ParseErrors(PolicyRecovery.BuildRecoveryScript() + "\nif ($true) {"));
    }

    private static string ParseErrors(string script)
    {
        using var process = Process.Start(new ProcessStartInfo(SystemTools.PowerShell,
            "-NoProfile -NonInteractive -Command \"$e = $null; [void][System.Management.Automation.Language.Parser]::ParseInput([Console]::In.ReadToEnd(), [ref]$null, [ref]$e); $e.Count\"")
            { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        process.StandardInput.Write(script);
        process.StandardInput.Close();
        var count = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return count;
    }

    /// <summary>The signature of the published 3.3.2: with another key or format built in, every installed copy would refuse every update.</summary>
    [Fact]
    public void TheBuiltInKeyAcceptsAPublishedRelease()
    {
        const string name = "Gimbo-Wall-Setup-v3.3.2.exe";
        const string sha256 = "2ca65fe9f3f0faea8fa0b6c94a21d44cccefd1da0250beec2eb1d0c1a455b701";
        const string notes = "<!-- gimbo-signature\n" + name
            + " 0OllC7lSJO4yIRZR6aAXFYjXTQCFJEGQZ1f7hy80ubRB3kv0z+PexpP0iPWTN+NhE+CyY1nj5UG0sZHnYy3noA==\n-->";
        Assert.True(UpdateService.IsSigned(notes, name, sha256, UpdateService.ReleasePublicKey));
        Assert.False(UpdateService.IsSigned(notes, name, sha256.Replace('2', '3'), UpdateService.ReleasePublicKey));
    }

    // shortcut: compares the source, as these steps need the real firewall; run them for real once the engine can be replaced in a test.
    [Theory]
    // Not restored: the recovery task stays armed, or the PC stays offline.
    [InlineData("if (restored) { StopHeartbeat(); } else { StopHeartbeatTimer(); try { PolicyRecovery.ClearHeartbeat(); PolicyRecovery.EnsureArmed(); } catch { }")]
    // A rules file held by a scanner at start: clearing leftovers would delete valid allows.
    [InlineData("if (!killswitch && listIsCurrent) RealFirewall.RemoveOrphanedRules(")]
    // "Allow for an hour" ends while the app runs, not only at the next start.
    [InlineData("try { SelfCheckTick(); } catch { } try { RemoveExpiredRules(); } catch { } }, null, 30_000, 30_000);")]
    public void TheEngineKeepsItsSafetySteps(string code)
    {
        var source = File.ReadAllText(Path.Combine(StringsTests.RepositoryRoot(), "src", "GimboWall.Service", "Engine", "FirewallService.cs"));
        var plain = Regex.Replace(Regex.Replace(source, @"^\s*//.*$", "", RegexOptions.Multiline), @"\s+", " ");
        Assert.Contains(code, plain);
    }
}
