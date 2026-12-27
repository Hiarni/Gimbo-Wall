using GimboWall.Service;
using GimboWall.Service.Wfp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GimboWall.Tests;

/// <summary>Service and engine. No firewall rule, policy or service is touched.</summary>
public class Fixes211bEngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public Fixes211bEngineTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheServiceIsToldAboutAWindowsShutdown()
    {
        // Without SERVICE_ACCEPT_SHUTDOWN OnShutdown never runs, and every stop would open the machine at shutdown.
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IHostLifetime, ShutdownLifetime>();
        using var host = builder.Build();
        var lifetime = Assert.IsType<ShutdownLifetime>(host.Services.GetRequiredService<IHostLifetime>());
        Assert.True(lifetime.CanShutdown);
        Assert.False(ShutdownLifetime.SystemShuttingDown);
    }

    [Fact]
    public void AFileLeftBehindIsIgnoredWhileTheUsersOwnPolicyIsLive()
    {
        var path = Path.Combine(_dir, "original-profiles.json");
        RealFirewall.SaveProfiles(path, new() { [1] = (0, false, false), [2] = (0, false, false), [4] = (0, false, false) });

        // Outbound open: the user's own policy is live, the file (all profiles off) is stale.
        var open = new FirewallStateTests.FakePolicy();
        foreach (var p in new[] { 1, 2, 4 }) { open.DefaultOutboundAction[p] = 1; open.DefaultInboundAction[p] = 1; }
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        RealFirewall.CaptureOriginalActions(open, path, captured);
        Assert.Equal((1, true, false), captured[2]);

        // The file now holds the live state, so the next owner after a handover restores that one.
        var reloaded = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        Assert.True(RealFirewall.TryLoadProfiles(path, reloaded));
        Assert.Equal((1, true, false), reloaded[4]);

        // Outbound blocked (the previous owner's default-deny): the file is the user's state.
        var fromFile = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        RealFirewall.CaptureOriginalActions(new FirewallStateTests.FakePolicy(), path, fromFile);
        Assert.Equal((1, true, false), fromFile[1]);
    }

    [Fact]
    public void AfterAHandoverTheProfilesTheUserChangedSinceAreKept()
    {
        // Captured U1 and handed over; the next owner restored U1 and deleted the file, the user changed to U2.
        var path = Path.Combine(_dir, "original-profiles.json");
        var captured = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> { [1] = (0, false, false), [2] = (0, false, false), [4] = (0, false, false) };
        RealFirewall.SaveProfiles(path, captured);
        RealFirewall.ForgetCaptureOnHandover(path, captured);
        Assert.Empty(captured);
        File.Delete(path);

        var open = new FirewallStateTests.FakePolicy();
        foreach (var p in new[] { 1, 2, 4 }) { open.DefaultOutboundAction[p] = 1; open.DefaultInboundAction[p] = 1; }
        RealFirewall.CaptureOriginalActions(open, path, captured);
        Assert.Equal((1, true, false), captured[2]);

        // Without the file the memory is the only copy and stays.
        var only = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)> { [1] = (0, false, false) };
        RealFirewall.ForgetCaptureOnHandover(Path.Combine(_dir, "missing.json"), only);
        Assert.Single(only);
    }

    [Theory]
    [InlineData("msedgewebview2.exe --type=utility --webview-exe-name=ms-teams.exe --foo", "Teams.exe", false)]
    [InlineData("msedgewebview2.exe --webview-exe-name=VSCode.exe", "Code.exe", false)]
    [InlineData("msedgewebview2.exe --webview-exe-name=Teams.exe --foo", "Teams.exe", true)]
    [InlineData("msedgewebview2.exe \"--webview-exe-name=CODE.EXE\"", "Code.exe", true)]
    [InlineData("msedgewebview2.exe --user-data-dir=C:\\Teams.exe", "Teams.exe", false)]
    [InlineData("msedgewebview2.exe --webview-exe-name=\"My App.exe\" --foo", "My App.exe", true)]
    [InlineData("msedgewebview2.exe \"--webview-exe-name=My App.exe\" --foo", "My App.exe", true)]
    [InlineData("msedgewebview2.exe --webview-exe-name=\"My App.exe\" --foo", "My.exe", false)]
    public void OnlyTheHostTheHelperNamesExactlyMatches(string commandLine, string hostName, bool expected)
        => Assert.Equal(expected, HostAppResolver.NamesHost(commandLine, hostName));
}
