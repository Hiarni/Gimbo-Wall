using GimboWall.Common.Models;
using GimboWall.Service.Engine;
using GimboWall.UI.Converters;
using GimboWall.UI.Views;

namespace GimboWall.Tests;

public class UiAuditFixesTests
{
    private static readonly string WindowsApps =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");

    private static readonly string OldStoreApp = Path.Combine(WindowsApps, @"WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\app\WhatsApp.exe");
    private static readonly string NewStoreApp = Path.Combine(WindowsApps, @"WhatsApp_2.2431.7.0_x64__8wekyb3d8bbwe\app\WhatsApp.exe");

    [Fact]
    public void AStoreAppStaysTheSameAppAcrossAnUpdate()
    {
        Assert.True(LogStats.SameApp(OldStoreApp, NewStoreApp));
        Assert.Equal(LogStats.ProgramKey(OldStoreApp), LogStats.ProgramKey(NewStoreApp));
        Assert.False(LogStats.SameApp(OldStoreApp, Path.Combine(WindowsApps, @"Spotify_1.2.0.0_x64__zpdnekdrzrea0\Spotify.exe")));
    }

    [Fact]
    public void OrdinaryProgramsMatchByPathOnly()
    {
        Assert.True(LogStats.SameApp(@"C:\Apps\Tool.exe", @"c:\apps\TOOL.exe"));
        Assert.False(LogStats.SameApp(@"C:\Apps\Tool.exe", @"C:\Other\Tool.exe"));
        Assert.Equal(@"C:\Apps\Tool.exe", LogStats.ProgramKey(@"C:\Apps\Tool.exe"));
    }

    [Fact]
    public void AppWeekKeepsTheActivityOfAnUpdatedStoreApp()
    {
        var now = new DateTime(2026, 12, 13, 15, 30, 0);
        var entries = new List<ConnectionLogEntry>
        {
            new() { Timestamp = now.AddHours(-1), AppPath = NewStoreApp, RemoteAddress = "1.1.1.1", Verdict = Verdict.Allow },
            new() { Timestamp = now.AddHours(-2), AppPath = @"C:\Apps\Other.exe", RemoteAddress = "1.1.1.1", Verdict = Verdict.Allow },
        };
        var (_, total, _, last) = LogStats.AppWeek(entries, OldStoreApp, now);
        Assert.Equal(1, total);
        Assert.Equal(NewStoreApp, last?.AppPath);
    }

    [Theory]
    [InlineData(Verdict.Allow, Verdict.Allow, "Both", DirectionClassifier.PathBoth)]
    [InlineData(Verdict.Block, Verdict.Allow, "DirectionOutboundOnly", DirectionClassifier.PathOutbound)]
    [InlineData(Verdict.Allow, Verdict.Block, "DirectionInboundOnly", DirectionClassifier.PathInbound)]
    [InlineData(Verdict.Block, Verdict.Block, "DirectionNone", DirectionClassifier.PathNone)]
    [InlineData(Verdict.Ask, Verdict.Allow, "DirectionNone", DirectionClassifier.PathNone)]
    public void ARuleIsClassifiedByWhatItAllows(Verdict inbound, Verdict outbound, string key, string path)
    {
        var c = DirectionClassifier.Classify(new AppRule { AppPath = @"C:\Apps\Tool.exe", InboundVerdict = inbound, OutboundVerdict = outbound });
        Assert.Equal(key, c?.Key);
        Assert.Equal(path, c?.Path);
    }

    [Fact]
    public void DirectionsAreClassifiedAsThemselvesAndAnythingElseIsNot()
    {
        Assert.Equal("Inbound", DirectionClassifier.Classify(Direction.Inbound)?.Key);
        Assert.Equal("Outbound", DirectionClassifier.Classify(Direction.Outbound)?.Key);
        Assert.Equal("Both", DirectionClassifier.Classify(Direction.Both)?.Key);
        Assert.Null(DirectionClassifier.Classify("text"));
        Assert.Equal(DirectionClassifier.PathBoth, new DirectionPathConverter().Convert(null!, typeof(string), null!, null!));
    }
}
