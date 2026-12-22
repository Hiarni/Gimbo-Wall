using GimboWall.Common.IO;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>Rule names, the saved profile state and the data folder. No firewall rule is touched.</summary>
public class Fixes211RulesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public Fixes211RulesTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheKernelGetsTheSameTagWhateverTheCurrentDirectory()
    {
        Assert.Equal(RealFirewall.RuleTag("System"), RealFirewall.RuleTag("SYSTEM"));
        Assert.NotEqual(RealFirewall.RuleTag(Path.GetFullPath("System")), RealFirewall.RuleTag("System"));
    }

    [Theory]
    [InlineData("GimboWall-Allow-chrome~a1b2c3d4", true)]
    [InlineData("GimboWall-Block-chrome~A1B2C3D4-in", true)]
    [InlineData("GimboWall-Allow-chrome~a1b2c3d4e5f60718", false)]
    [InlineData("GimboWall-Allow-chrome~a1b2c3d4e5f60718-in", false)]
    [InlineData("GimboWall-Allow-Core-DNS-UDP", false)]
    [InlineData("GimboWall-Allow-chrome~xyz12345", false)]
    public void RulesWithTheOldShortTagAreFound(string name, bool expected)
        => Assert.Equal(expected, RealFirewall.IsShortTagRule(name));

    [Theory]
    [InlineData("GimboWall-Block-dotnet-core-uninstall~0123456789abcdef", true)]
    [InlineData("GimboWall-Allow-Core-Updater~0123456789abcdef-in", true)]
    [InlineData("GimboWall-Allow-chrome~a1b2c3d4", true)]
    [InlineData("GimboWall-Allow-Core-Loopback4-In", false)]
    [InlineData("GimboWall-Allow-Core-DHCPv6-Out", false)]
    public void OnlyTheCoreServiceRulesStay(string name, bool removable)
        => Assert.Equal(removable, RealFirewall.IsRemovableOwnedRule(name));

    [Fact]
    public void TheCapturedProfilesSurviveTheProcess()
    {
        var path = Path.Combine(_dir, "original-profiles.json");
        RealFirewall.SaveProfiles(path, new() { [1] = (0, true, true), [2] = (1, false, false), [4] = (0, true, false) });

        var loaded = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        Assert.True(RealFirewall.TryLoadProfiles(path, loaded));
        Assert.Equal((1, false, false), loaded[2]);
        Assert.Equal((0, true, false), loaded[4]);
        Assert.True(loaded[1].Quiet);

        // A file from 2.1.1 has no third value: the dialog counts as on, the Windows default.
        File.WriteAllText(path, """{"1":{"Item1":0,"Item2":true},"2":{"Item1":0,"Item2":true},"4":{"Item1":1,"Item2":true}}""");
        var older = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        Assert.True(RealFirewall.TryLoadProfiles(path, older));
        Assert.False(older[4].Quiet);

        // A file that lacks a profile or holds a value the firewall does not know is ignored as a whole.
        File.WriteAllText(path, """{"1":{"Item1":0,"Item2":true},"2":{"Item1":7,"Item2":true},"4":{"Item1":0,"Item2":true}}""");
        var none = new Dictionary<int, (int Inbound, bool Enabled, bool Quiet)>();
        Assert.False(RealFirewall.TryLoadProfiles(path, none));
        Assert.Empty(none);
        Assert.False(RealFirewall.TryLoadProfiles(Path.Combine(_dir, "missing.json"), none));
    }

    [Fact]
    public void AFolderHeldOpenIsNotMovedAside()
    {
        var root = Path.Combine(_dir, "data");
        Directory.CreateDirectory(root);

        // An open handle without delete sharing, as a non-admin program planting the folder would keep.
        using (new FileStream(Path.Combine(root, "held.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
        {
            Assert.False(DataFolderSecurity.TryMoveAside(root));
            Assert.True(Directory.Exists(root));
        }

        Assert.True(DataFolderSecurity.TryMoveAside(root));
        Assert.False(Directory.Exists(root));
    }

    /// <summary>A folder moved aside left no trace: rules and settings seemed lost.</summary>
    [Fact]
    public void AFolderMovedAsideIsNamedInTheErrorLog()
    {
        var root = Path.Combine(_dir, "data");
        Directory.CreateDirectory(root);
        Assert.True(DataFolderSecurity.TryMoveAside(root, out var aside));
        Directory.CreateDirectory(root);

        DataFolderSecurity.NoteMovedAside(root, aside!);
        Assert.Contains(aside!, File.ReadAllText(Path.Combine(root, "error.log")));
        Assert.True(Directory.Exists(aside));
    }
}
