using GimboWall.Common;

namespace GimboWall.Tests;

/// <summary>A program deeper than 260 characters (node_modules): the direct Windows calls got the bare path and failed, so
/// its signer stayed unknown and it was hashed again at every check.</summary>
public sealed class LongPathTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gw-long-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void AFileBeyond260CharactersHasAChangeKey()
    {
        var dir = _root;
        while (dir.Length < 280) dir = Path.Combine(dir, "node_modules_" + new string('x', 20));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "tool.exe");
        File.WriteAllText(file, "not a program");

        Assert.True(file.Length > 260);
        Assert.NotNull(AppIdentity.TryGetChangeKey(file));
    }

    [Fact]
    public void TheSignerOfASignedFileBeyond260CharactersIsRead()
    {
        var source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        if (!File.Exists(source)) return;
        var dir = _root;
        while (dir.Length < 280) dir = Path.Combine(dir, "node_modules_" + new string('y', 20));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "dotnet.exe");
        File.Copy(source, file);

        var sig = AppIdentity.TryGetSignature(file);
        Assert.NotNull(sig);
        Assert.True(sig.Value.Signed);
        Assert.False(string.IsNullOrEmpty(sig.Value.Publisher));
    }

    [Theory]
    [InlineData(@"C:\short\app.exe", @"C:\short\app.exe")]
    [InlineData(@"\\?\C:\x.exe", @"\\?\C:\x.exe")]
    public void ShortAndPrefixedPathsStayAsTheyAre(string path, string expected) =>
        Assert.Equal(expected, AppIdentity.Win32Path(path));

    [Fact]
    public void LongLocalAndSharePathsGetThePrefix()
    {
        var tail = string.Join('\\', Enumerable.Repeat(new string('d', 50), 6)) + @"\app.exe";
        Assert.Equal(@"\\?\C:\" + tail, AppIdentity.Win32Path(@"C:\" + tail));
        Assert.Equal(@"\\?\UNC\nas\share\" + tail, AppIdentity.Win32Path(@"\\nas\share\" + tail));
    }
}
