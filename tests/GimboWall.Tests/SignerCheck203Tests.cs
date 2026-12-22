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

    /// <summary>A certificate without a timestamp ran out: the unchanged file reads as unsigned and lost its allow as "publisher changed".</summary>
    [Fact]
    public void AnUnchangedFileKeepsItsAllowWhenItsSignatureStopsCounting()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        SwapKeepingSizeAndTime(); // unsigned from here on, like a signed file after its certificate ran out
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        svc.Store.UpdateMetadata(rule with { LastKnownSigner = "Some Publisher", LastKnownHash = AppIdentity.TryGetFileHash(_exe) });
        Assert.True(svc.Store.TryGet(_exe, out rule));

        Assert.Null(SignerCheck.Run(ref rule, svc, notifications));
        Assert.True(svc.Store.TryGet(_exe, out rule));
        Assert.Equal("Some Publisher", rule.LastKnownSigner);

        // Any other content without that signer is a swap.
        File.WriteAllBytes(_exe, [0x4D, 0x5A, 9, 9, 9, 9]);
        Assert.NotNull(SignerCheck.Run(ref rule, svc, notifications));
        Assert.False(svc.Store.TryGet(_exe, out _));
    }

    /// <summary>The remembered content follows an update by the same signer, or the expiry after it would read as a swap.</summary>
    [Fact]
    public void ASignedProgramsContentIsRemembered()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));

        Assert.Null(SignerCheck.Run(ref rule, svc, notifications));
        var first = rule.LastKnownHash;
        File.Copy(Path.Combine(Environment.SystemDirectory, "whoami.exe"), _exe, overwrite: true);
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications));

        Assert.True(svc.Store.TryGet(_exe, out rule));
        Assert.NotEqual(first, rule.LastKnownHash);
        Assert.Equal(AppIdentity.TryGetFileHash(_exe), rule.LastKnownHash);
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

    /// <summary>The minute of the check that withdrew the allow, checked every minute up to the limit; -1 when it stayed.</summary>
    /// <summary>A certificate entry pointing past the end of the file made the catalog hash fail; the readable file counted as
    /// "uncertain", so a swapped program kept its allow for good. Windows still runs such a file.</summary>
    [Fact]
    public void ASwapWithAMalformedSignatureEntryLosesTheAllow()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));
        Assert.NotNull(rule.LastKnownSigner);

        var bytes = File.ReadAllBytes(_exe);
        var pe = BitConverter.ToInt32(bytes, 0x3C);
        var optional = pe + 24;
        var directories = optional + (BitConverter.ToUInt16(bytes, optional) == 0x20B ? 112 : 96);
        BitConverter.GetBytes(bytes.Length + 0x1000).CopyTo(bytes, directories + 4 * 8);
        BitConverter.GetBytes(0x200).CopyTo(bytes, directories + 4 * 8 + 4);
        File.WriteAllBytes(_exe, bytes);
        AppIdentity.Invalidate(_exe);

        Assert.NotNull(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(1)));
        Assert.False(svc.Store.TryGet(_exe, out _));
    }

    private static int RevokedAtMinute(ref AppRule rule, FirewallService svc, NotificationStore notifications, DateTime from)
    {
        for (var minute = 0; minute <= SignerCheck.UnreadableLimit.TotalMinutes; minute++)
            if (SignerCheck.Run(ref rule, svc, notifications, from + TimeSpan.FromMinutes(minute)) != null) return minute;
        return -1;
    }

    /// <summary>A lock over a byte range only shows at a read: an unsigned program pinned by its hash kept its allow when only
    /// the open was probed.</summary>
    [Fact]
    public void AByteRangeLockCounts()
    {
        var tool = Path.Combine(_dir, "tool.exe");
        File.WriteAllBytes(tool, Enumerable.Range(0, 4096).Select(i => (byte)i).ToArray());
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = tool, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(tool, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));
        Assert.NotNull(rule.LastKnownHash);

        File.WriteAllBytes(tool, Enumerable.Range(0, 4096).Select(i => (byte)(255 - i)).ToArray());
        using var locker = new FileStream(tool, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        locker.Lock(0, locker.Length);
        Assert.Equal((int)SignerCheck.UnreadableLimit.TotalMinutes, RevokedAtMinute(ref rule, svc, notifications, start));
        locker.Unlock(0, locker.Length);
    }

    /// <summary>A handle that may write or delete shuts out the checks (they share reading only), but the probe shared
    /// everything and found the file readable: a swapped program holding such a handle kept its allow.</summary>
    [Fact]
    public void AWriteOrDeleteHandleCounts()
    {
        var tool = Path.Combine(_dir, "tool.exe");
        File.WriteAllBytes(tool, Enumerable.Range(0, 4096).Select(i => (byte)i).ToArray());
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = tool, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(tool, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));

        File.WriteAllBytes(tool, Enumerable.Range(0, 4096).Select(i => (byte)(255 - i)).ToArray());
        using var holder = new FileStream(tool, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        Assert.Equal((int)SignerCheck.UnreadableLimit.TotalMinutes, RevokedAtMinute(ref rule, svc, notifications, start));
    }

    /// <summary>A byte-range lock made the catalog hash fail, and a signed program read as unsigned lost its allow at once
    /// with a "signer changed" notice. It is a lock like any other now.</summary>
    [Fact]
    public void AByteRangeLockOnASignedProgramIsNoSignerChange()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));
        Assert.NotNull(rule.LastKnownSigner);

        AppIdentity.Invalidate(_exe);
        using var locker = new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        locker.Lock(0, locker.Length);
        Assert.Equal((int)SignerCheck.UnreadableLimit.TotalMinutes, RevokedAtMinute(ref rule, svc, notifications, start));
        Assert.DoesNotContain(notifications.All, n => n.Detail?.Contains("Microsoft Windows") == true);
        locker.Unlock(0, locker.Length);
    }

    /// <summary>A swapped file can deny reading in its own permissions; only an encrypted file is excused.</summary>
    [Fact]
    public void ADeniedReadCounts()
    {
        var svc = new FirewallService(new RuleStore(Path.Combine(_dir, "rules.json")));
        var notifications = new NotificationStore(Path.Combine(_dir, "notifications.json"));
        svc.Store.Upsert(new AppRule { AppPath = _exe, Verdict = Verdict.Allow });
        Assert.True(svc.Store.TryGet(_exe, out var rule));
        var start = DateTime.UtcNow;
        Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start));

        var me = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var deny = new System.Security.AccessControl.FileSystemAccessRule(me, System.Security.AccessControl.FileSystemRights.ReadData,
            System.Security.AccessControl.AccessControlType.Deny);
        var file = new FileInfo(_exe);
        var acl = file.GetAccessControl();
        acl.AddAccessRule(deny);
        file.SetAccessControl(acl);
        AppIdentity.Invalidate(_exe);
        try
        {
            Assert.Equal((int)SignerCheck.UnreadableLimit.TotalMinutes, RevokedAtMinute(ref rule, svc, notifications, start));
        }
        finally
        {
            acl.RemoveAccessRule(deny);
            file.SetAccessControl(acl);
        }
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

        // Checked every minute, as the service does: locked for minutes 1-5, readable at 6, locked again for 7-12. Only the
        // readable check at minute 6 keeps the wait from reaching the limit at minute 11. Without the cached signer the
        // locked file is really read, as after an update.
        for (var minute = 1; minute <= 12; minute++)
        {
            if (minute == 6)
            {
                Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(minute)));
                continue;
            }
            AppIdentity.Invalidate(_exe);
            using (new FileStream(_exe, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Null(SignerCheck.Run(ref rule, svc, notifications, start + TimeSpan.FromMinutes(minute)));
        }
        Assert.True(svc.Store.TryGet(_exe, out _));
    }
}
