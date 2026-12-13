using GimboWall.Common;

namespace GimboWall.Tests;

public class AppIdentityTests
{
    private static readonly string WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    [Fact]
    public void SystemPath_OnlyTheRealProtectedFoldersCount()
    {
        Assert.True(AppIdentity.IsWindowsSystemPath(Path.Combine(Environment.SystemDirectory, "svchost.exe")));
        Assert.True(AppIdentity.IsWindowsSystemPath(Path.Combine(WindowsDir, "SysWOW64", "cmd.exe")));

        // A look-alike folder elsewhere, writable folders below %WINDIR% and escapes via "..".
        Assert.False(AppIdentity.IsWindowsSystemPath(@"C:\Users\x\Windows\System32\evil.exe"));
        Assert.False(AppIdentity.IsWindowsSystemPath(@"D:\Windows\System32\evil.exe"));
        Assert.False(AppIdentity.IsWindowsSystemPath(Path.Combine(WindowsDir, "Temp", "evil.exe")));
        Assert.False(AppIdentity.IsWindowsSystemPath(Path.Combine(WindowsDir, "explorer.exe")));
        Assert.False(AppIdentity.IsWindowsSystemPath(Environment.SystemDirectory + @"\..\Temp\evil.exe"));
        Assert.False(AppIdentity.IsWindowsSystemPath(Environment.SystemDirectory + "Evil\\evil.exe"));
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
            Assert.False(identity.IsMicrosoft);
            Assert.False(identity.IsSystemPath);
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
