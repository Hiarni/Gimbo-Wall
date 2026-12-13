using GimboWall.Common.IO;

namespace GimboWall.Tests;

public class AtomicFileTests : IDisposable
{
    private readonly string _dir;

    public AtomicFileTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheContentIsWrittenAndReadBack()
    {
        var path = Path.Combine(_dir, "state.json");
        AtomicFile.WriteAllText(path, "{ \"value\": 1 }");

        Assert.Equal("{ \"value\": 1 }", File.ReadAllText(path));
    }

    [Fact]
    public void TheDirectoryIsCreatedWhenItDoesNotExist()
    {
        var path = Path.Combine(_dir, "nested", "deeper", "state.json");
        AtomicFile.WriteAllText(path, "content");

        Assert.True(File.Exists(path));
    }

    [Fact]
    public void NoTemporaryFileIsLeftBehind()
    {
        var path = Path.Combine(_dir, "state.json");
        AtomicFile.WriteAllText(path, "content");

        Assert.False(File.Exists(path + ".tmp"));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void AnExistingFileIsReplacedCompletely()
    {
        var path = Path.Combine(_dir, "state.json");
        AtomicFile.WriteAllText(path, "a long previous content");
        AtomicFile.WriteAllText(path, "short");

        Assert.Equal("short", File.ReadAllText(path));
    }

    [Fact]
    public void ConcurrentWritersAllSucceedAndLeaveOneCompleteFile()
    {
        var path = Path.Combine(_dir, "state.json");
        var contents = Enumerable.Range(0, 16).Select(i => new string((char)('a' + i), 10_000 + i)).ToArray();

        Parallel.For(0, contents.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i => AtomicFile.WriteAllText(path, contents[i]));

        Assert.Contains(File.ReadAllText(path), contents);
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void AForeignTemporaryFileDoesNotBlockOrLeakIntoTheWrite()
    {
        var path = Path.Combine(_dir, "state.json");
        Directory.CreateDirectory(_dir);
        var planted = path + ".tmp";
        File.WriteAllText(planted, "planted");
        using (new FileStream(planted, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            AtomicFile.WriteAllText(path, "real");
        }

        Assert.Equal("real", File.ReadAllText(path));
        Assert.Equal("planted", File.ReadAllText(planted));
    }

    [Fact]
    public void AnUnreadableFileIsCopiedAsideOnce()
    {
        var path = Path.Combine(_dir, "state.json");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(path, "{ broken");

        AtomicFile.PreserveUnreadable(path);
        AtomicFile.PreserveUnreadable(path);

        var copy = Assert.Single(Directory.GetFiles(_dir, "state.json.corrupt-*"));
        Assert.Equal("{ broken", File.ReadAllText(copy));
    }

    [Fact]
    public void BinaryContentIsWrittenAndReadBack()
    {
        var path = Path.Combine(_dir, "data.bin");
        var payload = new byte[] { 1, 2, 3, 250 };
        AtomicFile.WriteAllBytes(path, payload);

        Assert.Equal(payload, File.ReadAllBytes(path));
    }
}
