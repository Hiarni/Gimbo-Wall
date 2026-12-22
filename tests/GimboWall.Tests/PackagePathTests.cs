using GimboWall.Common;

namespace GimboWall.Tests;

public class PackagePathTests
{
    private static readonly string WindowsApps =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");

    /// <summary>
    /// The package family name is "Name_PublisherId". The architecture and the
    /// resource id of the package full name are not part of it.
    /// </summary>
    [Fact]
    public void ReadsTheFamilyNameFromAWindowsAppsPath()
    {
        var path = Path.Combine(WindowsApps, @"WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\app\WhatsApp.exe");
        Assert.True(PackagePath.TryGetFamilyName(path, out var family));
        Assert.Equal("WhatsApp_8wekyb3d8bbwe", family);
    }

    [Fact]
    public void ReadsThePackageDirectoryFromAWindowsAppsPath()
    {
        var path = Path.Combine(WindowsApps, @"WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\app\WhatsApp.exe");
        Assert.True(PackagePath.TryGetPackageDir(path, out var dir));
        Assert.Equal(Path.Combine(WindowsApps, "WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe"), dir);
    }

    [Fact]
    public void WorksWithForwardSlashes()
    {
        var path = Path.Combine(WindowsApps, "Demo_1.0.0.0_x64__abcdefghijklmnop/Demo.exe").Replace('\\', '/');
        Assert.True(PackagePath.TryGetFamilyName(path, out var family));
        Assert.Equal("Demo_abcdefghijklmnop", family);
    }

    /// <summary>SystemApps folders are named by the family name; without it a one-time allow left the package rule behind.</summary>
    [Fact]
    public void ReadsTheFamilyNameOfASystemAppsFolderForRemoval()
    {
        var systemApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps");
        Assert.True(PackagePath.TryGetSystemAppsFamilyName(Path.Combine(systemApps, @"MicrosoftWindows.Client.CBS_cw5n1h2txyewy\SearchHost.exe"), out var family));
        Assert.Equal("MicrosoftWindows.Client.CBS_cw5n1h2txyewy", family);
        // Its folder holds unrelated system programs: none of them rides along on another's rule.
        Assert.False(PackagePath.TryGetPackageDir(Path.Combine(systemApps, @"MicrosoftWindows.Client.CBS_cw5n1h2txyewy\SearchHost.exe"), out _));
        // Only SystemApps: a two-part folder elsewhere is no package.
        Assert.False(PackagePath.TryGetSystemAppsFamilyName(Path.Combine(WindowsApps, @"Demo_abcdefghijklmnop\Demo.exe"), out _));
        // Rule matching keeps treating SystemApps programs one by one.
        Assert.False(PackagePath.TryGetFamilyName(Path.Combine(systemApps, @"MicrosoftWindows.Client.CBS_cw5n1h2txyewy\SearchHost.exe"), out _));
    }

    [Fact]
    public void ReturnsFalseForRegularProgramFiles()
    {
        Assert.False(PackagePath.TryGetFamilyName(@"C:\Program Files\Notepad\notepad.exe", out var family));
        Assert.Equal("", family);
    }

    [Fact]
    public void ReturnsFalseForDeletedPackageFolders()
    {
        Assert.False(PackagePath.TryGetFamilyName(Path.Combine(WindowsApps, @"Deleted\Demo.exe"), out _));
        Assert.False(PackagePath.TryGetFamilyName(Path.Combine(WindowsApps, @"DeletedAllUserPackages\Demo.exe"), out _));
    }

    [Fact]
    public void ReturnsFalseForEmptyInput()
    {
        Assert.False(PackagePath.TryGetFamilyName(null, out _));
        Assert.False(PackagePath.TryGetFamilyName("   ", out _));
    }

    /// <summary>
    /// A WindowsApps folder any program can create must not lend the identity, and so
    /// the firewall rule, of an allowed Store app.
    /// </summary>
    [Theory]
    [InlineData(@"C:\Users\Demo\AppData\Local\Temp\WindowsApps\WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\x.exe")]
    [InlineData(@"C:\Users\Demo\AppData\Local\Microsoft\WindowsApps\WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\x.exe")]
    [InlineData(@"C:\WindowsApps\WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\x.exe")]
    public void RejectsWindowsAppsFoldersOutsideTheProtectedRoot(string path)
    {
        Assert.False(PackagePath.TryGetFamilyName(path, out _));
        Assert.False(PackagePath.TryGetPackageDir(path, out _));
    }

    [Fact]
    public void ADotDotPathCannotEscapeTheProtectedRoot()
    {
        var path = Path.Combine(WindowsApps, @"..\..\Temp\WindowsApps\WhatsApp_2.2420.5.0_x64__8wekyb3d8bbwe\x.exe");
        Assert.False(PackagePath.TryGetFamilyName(path, out _));
    }

    /// <summary>A Store app moved to another drive: without the live process its package rule could not be removed.</summary>
    [Fact]
    public void FindsTheFamilyOfAStoreAppOnAnotherDriveForRemovalOnly()
    {
        const string moved = @"D:\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe";
        Assert.True(PackagePath.TryGetOtherDriveFamilyName(moved, out var family));
        Assert.Equal("Contoso.App_8wekyb3d8bbwe", family);
        Assert.False(PackagePath.TryGetFamilyName(moved, out _));
        Assert.False(PackagePath.TryGetOtherDriveFamilyName(@"D:\Temp\WindowsApps\Contoso.App_1.0.0.0_x64__8wekyb3d8bbwe\App.exe", out _));
        Assert.False(PackagePath.TryGetOtherDriveFamilyName(@"D:\WindowsApps\App.exe", out _));
        Assert.False(PackagePath.TryGetOtherDriveFamilyName(@"D:\WindowsApps\NoPackage\App.exe", out _));
    }
}
