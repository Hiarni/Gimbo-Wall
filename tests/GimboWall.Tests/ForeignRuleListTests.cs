using GimboWall.Service.Engine;

namespace GimboWall.Tests;

public class ForeignRuleListTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"GimboWallTests-{Guid.NewGuid():N}.txt");

    public void Dispose()
    {
        try { File.Delete(_file); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void AnEntryJoinsAndLeavesTheList()
    {
        Assert.True(ForeignRuleWatch.ChangeKey(_file, "a|c:\\a.exe", add: true));
        Assert.True(ForeignRuleWatch.ChangeKey(_file, "b|c:\\b.exe", add: true));
        Assert.True(ForeignRuleWatch.ChangeKey(_file, "a|c:\\a.exe", add: false));
        Assert.Equal("b|c:\\b.exe", File.ReadAllText(_file));
    }

    /// <summary>A list held by a scanner counted as empty: the next save dropped every rule switched off before.</summary>
    [Fact]
    public void AHeldListIsNeverTakenForEmpty()
    {
        File.WriteAllText(_file, "a|c:\\a.exe\nb|c:\\b.exe");
        using (File.Open(_file, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(ForeignRuleWatch.ChangeKey(_file, "c|c:\\c.exe", add: true));
        Assert.Equal("a|c:\\a.exe\nb|c:\\b.exe", File.ReadAllText(_file));
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("", false)]
    public void OnlyLoopbackStaysOnThePc(string address, bool expected) =>
        Assert.Equal(expected, ConnectionMonitor.IsLoopback(address));
}
