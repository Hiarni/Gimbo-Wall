using GimboWall.Common;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;

namespace GimboWall.Tests;

/// <summary>
/// A program swapped behind the same size and write time still loses its allow.
/// Works on a temp copy of ping.exe (catalog-signed by Microsoft Windows); no real rule is touched.
/// </summary>
public class SignerCheck203Tests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("GimboWall-signer203-").FullName;
    private readonly string _exe;

    public SignerCheck203Tests()
    {
        _exe = Path.Combine(_dir, "ping.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), _exe);
    }

    public void Dispose()
    {
        AppIdentity.Invalidate(_exe);
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    /// <summary>Overwrites one byte inside the code, keeping the length, and restores the write time.</summary>
    private void SwapKeepingSizeAndTime()
    {
        var writeTime = File.GetLastWriteTimeUtc(_exe);
        using (var file = new FileStream(_exe, FileMode.Open, FileAccess.ReadWrite))
        {
            file.Position = file.Length / 2;
            var b = file.ReadByte();
            file.Position = file.Length / 2;
            file.WriteByte((byte)(b ^ 0xFF));
        }
        File.SetLastWriteTimeUtc(_exe, writeTime);
    }

    [Fact]
    public void TheSignatureIsCheckedAgainWhenSizeAndWriteTimeAreRestored()
    {
        Assert.Equal((true, "Microsoft Windows"), AppIdentity.TryGetSignature(_exe));
        var before = AppIdentity.TryGetChangeKey(_exe);
        Assert.NotEqual(0, before!.Value.Usn); // the temp folder is on NTFS with a change journal

        SwapKeepingSizeAndTime();

        var after = AppIdentity.TryGetChangeKey(_exe)!.Value;
        Assert.Equal(before.Value.Length, after.Length);
        Assert.Equal(before.Value.WriteTime, after.WriteTime);
        Assert.NotEqual(before.Value.Usn, after.Usn);
        Assert.Equal((false, (string?)null), AppIdentity.TryGetSignature(_exe));
    }

    [Fact]
    public void ASwappedAllowedProgramLosesItsAllowAndAFirstSignerIsRemembered()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });

        Assert.True(svc.Store.TryGet(_exe, out var rule));
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications));
        Assert.Equal("Microsoft Windows", rule.LastKnownSigner);
        Assert.True(svc.Store.TryGet(_exe, out rule));
        Assert.Equal("Microsoft Windows", rule.LastKnownSigner);

        SwapKeepingSizeAndTime();

        Assert.NotNull(SignerCheck.Run(ref rule, svc, notifications));
        Assert.False(svc.Store.TryGet(_exe, out _));
        Assert.Contains(notifications.All, n => n.Kind == AppNotificationKind.AppExecutableChanged && n.AppPath == _exe);
    }

    /// <summary>A swapped program can lock its own file: every check then found it "not checkable right now" and kept the allow.</summary>
    [Fact]
    public void AnAllowedProgramWhoseFileStaysLockedLosesItsAllow()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));
        Assert.NotNull(rule.LastKnownSigner);

        SwapKeepingSizeAndTime();
        using (new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // Checked every minute, as the service does.
            for (var minute = 0; minute < SignerCheck.UnreadableLimit.TotalMinutes; minute++)
                Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(minute)));
            Assert.True(svc.Store.TryGet(_exe, out _));
            Assert.NotNull(SignerCheck.Run(ref rule, svc, notifications, start + SignerCheck.UnreadableLimit));
        }
        Assert.False(svc.Store.TryGet(_exe, out _));
    }

    /// <summary>A gap without checks (sleep, the app checking instead of the service) is no proof the file stayed locked:
    /// an old failure must not revoke at the next momentary lock.</summary>
    [Fact]
    public void ALockSeenLongAgoStartsTheWaitOver()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));

        SwapKeepingSizeAndTime();
        using (new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));
            Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromHours(2)));
        }
        Assert.True(svc.Store.TryGet(_exe, out _));
    }

    /// <summary>A short lock (a scan, an update) ends before the limit: the next readable check starts the wait over.</summary>
    [Fact]
    public void AShortLockKeepsTheAllow()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));

        // Without the cached signer the locked file is really read, as after an update.
        AppIdentity.Invalidate(_exe);
        using (new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(1)));
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(2)));
        AppIdentity.Invalidate(_exe);
        using (new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + SignerCheck.UnreadableLimit + TimeSpan.FromMinutes(1)));
        Assert.True(svc.Store.TryGet(_exe, out _));
    }
}
