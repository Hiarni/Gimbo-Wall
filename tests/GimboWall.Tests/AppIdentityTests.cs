using GimboWall.Common;

namespace GimboWall.Tests;

public class AppIdentityTests
{
    [Fact]
    public void CatalogSignedWindowsFile_IsVerified()
    {
        // ping.exe has no signature of its own; only a signed Windows catalog vouches for it.
        var path = Path.Combine(Environment.SystemDirectory, "ping.exe");
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(AppIdentity.HasTrustedEmbeddedSignature(path, file.SafeFileHandle));
            Assert.NotNull(AppIdentity.FindTrustedCatalog(path, file.SafeFileHandle));
        }
        var identity = AppIdentity.Resolve(path);
        Assert.True(identity.IsSigned);
        Assert.Equal("Microsoft Windows", identity.Publisher);
    }

    [Fact]
    public void UnsignedFile_IsNotTrusted()
    {
        var path = Path.Combine(Path.GetTempPath(), $"GimboWall-unsigned-{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(path, [0x4D, 0x5A, 0x90, 0x00, 1, 2, 3, 4]);
        try
        {
            var identity = AppIdentity.Resolve(path);
            Assert.False(identity.IsSigned);
            Assert.Null(identity.Publisher);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EmbeddedSignedFile_IsVerified()
    {
        // The runtime's own CoreLib carries an embedded Authenticode signature by Microsoft.
        var path = typeof(object).Assembly.Location;
        var identity = AppIdentity.Resolve(path);
        Assert.True(identity.IsSigned);
        Assert.False(string.IsNullOrEmpty(identity.Publisher));
    }
}
