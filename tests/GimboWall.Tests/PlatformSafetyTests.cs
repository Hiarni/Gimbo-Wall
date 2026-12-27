using System.Security.Principal;
using System.Windows;
using GimboWall.Common;
using GimboWall.Common.I18n;
using GimboWall.Common.Geo;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

/// <summary>Accounts, signatures, screens and times as Windows hands them over.</summary>
public sealed class PlatformSafetyTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public PlatformSafetyTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    /// <summary>A root only the user account trusts can be put there by any program: a swapped file signed with it kept its allow.</summary>
    [Fact]
    public void ASignatureUpToAUsersOwnRootDoesNotCount()
    {
        // The runtime's own library: signed in the file, by a chain every Windows trusts.
        var path = typeof(object).Assembly.Location;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.True(AppIdentity.HasTrustedEmbeddedSignature(path, file.SafeFileHandle));
        string? root = null;
        Assert.False(AppIdentity.HasTrustedEmbeddedSignature(path, file.SafeFileHandle, r => { root = r; return true; }));
        Assert.Matches("^[0-9A-F]{40}$", root);
        Assert.False(AppIdentity.IsUsersOwnRoot(root!, _ => false, _ => true));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]  // also a root of the PC: only administrators put it there
    [InlineData(false, false, false)]
    public void OnlyARootOfTheUserAloneIsRefused(bool user, bool machine, bool expected) =>
        Assert.Equal(expected, AppIdentity.IsUsersOwnRoot("AB", _ => user, _ => machine));

    [Fact]
    public void AProgramWhoseDriveComesLaterStillGetsItsName()
    {
        var exe = Path.Combine(_dir, "Tool.exe");
        var asked = exe.ToLowerInvariant();
        Assert.Equal("tool.exe", AppIdentity.ResolveName(asked));
        Assert.Equal(asked, AppIdentity.OnDiskCase(asked));
        File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), exe);
        Assert.NotEqual("tool.exe", AppIdentity.ResolveName(asked));
        Assert.EndsWith(@"\Tool.exe", AppIdentity.OnDiskCase(asked), StringComparison.Ordinal);
    }

    [Fact]
    public void AutostartIsRefusedOnlyForAnotherAccount()
    {
        var me = new SecurityIdentifier("S-1-5-21-1-2-3-1001");
        var admin = new SecurityIdentifier("S-1-5-21-1-2-3-500");
        Assert.True(StartupHelper.IsOtherAccount(admin, me));
        Assert.False(StartupHelper.IsOtherAccount(me, new SecurityIdentifier("S-1-5-21-1-2-3-1001")));
        Assert.False(StartupHelper.IsOtherAccount(me, null));
    }

    [Fact]
    public void AFilledWindowMovedToAnotherScreenKeepsItsPlaceThere()
    {
        var second = new Rect(1920, 0, 1280, 700);
        Assert.Equal(new Rect(1920, 100, 1200, 600), WindowLayoutPersistence.MoveInto(new Rect(300, 200, 1200, 600), second));
        Assert.Equal(new Rect(2000, 50, 800, 600), WindowLayoutPersistence.MoveInto(new Rect(2000, 50, 800, 600), second));
        Assert.Equal(second, WindowLayoutPersistence.MoveInto(new Rect(-50, -50, 3000, 2000), second));
    }

    [Fact]
    public void APauseNamesTheDayWhenItDoesNotEndToday()
    {
        var prev = Strings.Current;
        Strings.Current = Lang.De;
        try
        {
            var now = new DateTime(2026, 11, 12, 15, 5, 0);
            Assert.Equal("16:05", FloatingAlertsController.UntilText(now.AddHours(1), now));
            Assert.Equal("Fr 15:05", FloatingAlertsController.UntilText(now.AddDays(1), now));
        }
        finally { Strings.Current = prev; }
    }
}
