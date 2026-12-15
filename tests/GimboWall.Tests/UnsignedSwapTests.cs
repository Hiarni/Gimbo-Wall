using GimboWall.Common;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>An allowed unsigned program in a folder any program can write (here: temp) loses its allow when its file is swapped.</summary>
public class UnsignedSwapTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("GimboWall-unsigned-").FullName;
    private readonly string _exe;

    public UnsignedSwapTests()
    {
        _exe = Path.Combine(_dir, "tool.exe");
        File.WriteAllBytes(_exe, [0x4D, 0x5A, 1, 2, 3, 4]);
    }

    public void Dispose()
    {
        AppIdentity.Invalidate(_exe);
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheFirstHashIsRememberedAndAnotherOneRevokes()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });

        Assert.True(svc.Store.TryGet(_exe, out var rule));
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications));
        Assert.True(svc.Store.TryGet(_exe, out rule));
        Assert.NotNull(rule.LastKnownHash);
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications)); // unchanged: the allow stays

        File.WriteAllBytes(_exe, [0x4D, 0x5A, 9, 9, 9, 9]);

        Assert.NotNull(SignerCheck.Run(ref rule, svc, notifications));
        Assert.False(svc.Store.TryGet(_exe, out _));
    }

    [Theory]
    [InlineData(null, "AA", SignerCheck.Change.Remember)]
    [InlineData("aa", "AA", SignerCheck.Change.None)]
    [InlineData("AA", "BB", SignerCheck.Change.Revoke)]
    public void ContentDecides(string? last, string current, SignerCheck.Change expected) =>
        Assert.Equal(expected, SignerCheck.EvaluateContent(last, current));
}
