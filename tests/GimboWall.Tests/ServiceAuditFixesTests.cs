using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using GimboWall.Common;
using GimboWall.Common.Backups;
using GimboWall.Common.IO;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.Service.Engine;
using GimboWall.Service.Rules;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

public sealed class ServiceAuditFixesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public ServiceAuditFixesTests()
    {
        Directory.CreateDirectory(_dir);
        BackupService.TrustedFolderOverride = _dir;
    }

    public void Dispose()
    {
        BackupService.WrittenHashesPathOverride = null;
        BackupService.TrustedFolderOverride = null;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void TheBlockEventPathIsXmlDecoded()
    {
        const string xml = """
            <Event><EventData>
            <Data Name="Application">\device\harddiskvolume3\games\command &amp; conquer\tiberian&apos;s.exe</Data>
            <Data Name="DestAddress">1.2.3.4</Data>
            </EventData></Event>
            """;

        var parsed = WfpBlockWatcher.ParseEventXml(xml)!;

        Assert.Equal(@"\device\harddiskvolume3\games\command & conquer\tiberian's.exe", parsed.AppPath);
    }

    [Theory]
    [InlineData(0u, false)]
    [InlineData(1u, false)] // success only
    [InlineData(2u, true)]  // failure
    [InlineData(3u, true)]  // success and failure
    [InlineData(4u, false)] // none
    public void FailureAuditingIsReadFromTheFlag(uint flags, bool expected) =>
        Assert.Equal(expected, WfpBlockWatcher.HasFailureAuditing(flags));

    [Fact]
    public void AReverseNameOnlyCountsWhenItResolvesBack()
    {
        var ip = IPAddress.Parse("93.184.216.34");

        Assert.True(NetworkEndpoint.ResolvesBackTo(ip, [IPAddress.Parse("10.0.0.1"), IPAddress.Parse("93.184.216.34")]));
        Assert.True(NetworkEndpoint.ResolvesBackTo(ip, [IPAddress.Parse("::ffff:93.184.216.34")]));
        Assert.True(NetworkEndpoint.ResolvesBackTo(IPAddress.Parse("::ffff:93.184.216.34"), [ip]));
        Assert.False(NetworkEndpoint.ResolvesBackTo(ip, [IPAddress.Parse("93.184.216.35")]));
        Assert.False(NetworkEndpoint.ResolvesBackTo(ip, []));
    }

    [Fact]
    public void OnlyOldAtomicTempFilesAreDeleted()
    {
        string Make(string name, bool old)
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllText(path, "x");
            if (old) File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-1));
            return path;
        }
        var leftovers = new[] { $"rules.json.{Guid.NewGuid():N}.tmp", $"settings.json.{Guid.NewGuid():N}.tmp", $"blocked.log.{Guid.NewGuid():N}.tmp" }
            .Select(n => Make(n, old: true)).ToList();
        var inProgress = Make($"rules.json.{Guid.NewGuid():N}.tmp", old: false);
        var foreign = Make("notes.tmp", old: true);
        var state = Make("rules.json", old: true);

        AtomicFile.DeleteLeftovers(_dir);

        Assert.All(leftovers, p => Assert.False(File.Exists(p)));
        Assert.True(File.Exists(inProgress));
        Assert.True(File.Exists(foreign));
        Assert.True(File.Exists(state));
    }

    [Fact]
    public void AnUnsavedRuleIsReported()
    {
        // A file where the folder should be: the rules file cannot be written.
        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "");
        var store = new RuleStore(Path.Combine(blocker, "rules.json"));

        Assert.False(store.Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe" }));
        Assert.True(new RuleStore(Path.Combine(_dir, "rules.json")).Upsert(new AppRule { AppPath = @"C:\Apps\Demo.exe" }));
    }

    [Fact]
    public void ACustomBackupFolderMarksBackupsGimboWallDidNotWrite()
    {
        var settings = new AppSettings { BackupDirectory = _dir };
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-ours.txt");
        var ours = BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Ours.exe" }], settings, BackupReason.Auto, "1.0.0");

        // Written with a valid checksum, but not recorded in our list: a planted file.
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-elsewhere.txt");
        var planted = BackupService.CreateBackup([new AppRule { AppPath = @"C:\Evil\Evil.exe", Verdict = Verdict.Allow }], settings,
            BackupReason.Auto, "1.0.0", nowUtc: DateTime.UtcNow.AddDays(1));

        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-ours.txt");
        var listed = BackupService.ListBackups(settings);

        Assert.Contains(listed, b => b.FilePath == ours.FilePath && b.IsValid && !b.IsForeign);
        // Listed (older versions and other PCs wrote no checksum list), but never as one of ours.
        Assert.Contains(listed, b => b.FilePath == planted.FilePath && b.IsValid && b.IsForeign);
        // Picking the file by hand still works.
        Assert.True(BackupService.LoadAndVerify(planted.FilePath!).Success);
    }

    [Fact]
    public void PlantedBackupsInACustomFolderDoNotPushOutOurs()
    {
        var settings = new AppSettings { BackupDirectory = _dir, BackupRetentionCount = 1 };
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-ours.txt");
        var ours = BackupService.CreateBackup([new AppRule { AppPath = @"C:\Apps\Ours.exe" }], settings, BackupReason.Auto, "1.0.0");

        // Newer, valid checksum, auto-backup name, but not written by us.
        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-elsewhere.txt");
        BackupService.CreateBackup([new AppRule { AppPath = @"C:\Evil\Evil.exe", Verdict = Verdict.Allow }], settings,
            BackupReason.Auto, "1.0.0", nowUtc: DateTime.UtcNow.AddDays(1));
        File.SetLastWriteTimeUtc(ours.FilePath!, DateTime.UtcNow.AddDays(-1));

        BackupService.WrittenHashesPathOverride = Path.Combine(_dir, "hashes-ours.txt");
        BackupService.PruneMatchingBackups(_dir, new System.Text.RegularExpressions.Regex(@"^gimbowall-auto-"), keepCount: 1);

        Assert.True(File.Exists(ours.FilePath));
    }

    [Fact]
    public void TheTcpTableShowsOwnDualModeConnectionsAsPlainIPv4()
    {
        using var listener = new TcpListener(IPAddress.IPv6Any, 0);
        listener.Server.DualMode = true;
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var client = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp) { DualMode = true };
        client.Connect(IPAddress.Loopback, port);
        using var accepted = listener.AcceptTcpClient();
        var pid = Environment.ProcessId;
        var localPort = ((IPEndPoint)client.LocalEndPoint!).Port;

        var all = ProcessIdentity.ReadTcpConnections(v6: true).Concat(ProcessIdentity.ReadTcpConnections(v6: false)).ToList();

        Assert.Contains(all, c => c.Pid == pid && c.State == ProcessIdentity.TcpStateListen && c.LocalPort == port && c.Local.Equals(IPAddress.IPv6Any));
        // Both ends of the IPv4 connection, never as ::ffff:127.0.0.1.
        Assert.Contains(all, c => c.Pid == pid && c.State == ProcessIdentity.TcpStateEstablished
            && c.LocalPort == localPort && c.RemotePort == port && c.Remote.Equals(IPAddress.Loopback));
        Assert.Contains(all, c => c.Pid == pid && c.State == ProcessIdentity.TcpStateEstablished
            && c.LocalPort == port && c.RemotePort == localPort && c.Remote.Equals(IPAddress.Loopback));
    }

    [Fact]
    public void TheParentChainHoldsTheStartingProcess()
    {
        using var child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 5 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true
        })!;
        try
        {
            Assert.Contains(Environment.ProcessId, HostAppResolver.Ancestors(child.Id));
            Assert.DoesNotContain(child.Id, HostAppResolver.Ancestors(Environment.ProcessId));
        }
        finally { child.Kill(); }
    }
}
