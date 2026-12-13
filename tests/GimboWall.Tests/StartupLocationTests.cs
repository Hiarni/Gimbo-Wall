using System.Security.AccessControl;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class StartupLocationTests
{
    // Like %ProgramFiles%: administrators, SYSTEM and TrustedInstaller change it, users only read and run.
    private const string ProgramFiles =
        "O:BAG:BAD:(A;;FA;;;BA)(A;OICIIO;GA;;;BA)(A;;FA;;;SY)(A;OICIIO;GA;;;SY)(A;OICIIO;GA;;;CO)" +
        "(A;;0x1200a9;;;BU)(A;OICIIO;GXGR;;;BU)(A;;FA;;;S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464)";

    private static bool IsProtected(string sddl)
    {
        var sec = new DirectorySecurity();
        sec.SetSecurityDescriptorSddlForm(sddl);
        return StartupHelper.IsProtectedFromNonAdmins(sec);
    }

    [Fact]
    public void AFolderOnlyAdministratorsCanChangeIsSafe()
    {
        Assert.True(IsProtected(ProgramFiles));
    }

    // The SDDL above is hand-written; only the real folder proves the TrustedInstaller SID (1.1.0 had a wrong one
    // and removed the autostart task of every installed copy).
    [Fact]
    public void TheRealProgramFilesFolderIsSafe()
    {
        var programFiles = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        Assert.True(StartupHelper.IsProtectedFromNonAdmins(programFiles.GetAccessControl()));
    }

    [Fact]
    public void AFolderOfTheUserLikeDownloadsIsUnsafe()
    {
        Assert.False(IsProtected(ProgramFiles + "(A;OICI;FA;;;S-1-5-21-1000000000-2000000000-3000000000-1001)"));
    }

    [Theory]
    [InlineData("0x1301bf")] // modify
    [InlineData("0x2")]      // write data / create files
    [InlineData("0x4")]      // append data / create folders
    [InlineData("SD")]       // delete
    [InlineData("WD")]       // change permissions
    [InlineData("WO")]       // take ownership
    public void AnyRightToReplaceForNormalUsersMakesItUnsafe(string rights)
    {
        foreach (var who in new[] { "BU", "AU", "WD", "IU" })
            Assert.False(IsProtected(ProgramFiles + $"(A;;{rights};;;{who})"));
    }

    [Fact]
    public void AnInheritOnlyWriteForUsersReachesTheFilesAndIsUnsafe()
    {
        Assert.False(IsProtected(ProgramFiles + "(A;OICIIO;GW;;;BU)"));
    }

    [Fact]
    public void ADenyEntryForUsersDoesNotCountAsWriteAccess()
    {
        Assert.True(IsProtected(ProgramFiles + "(D;;FW;;;BU)"));
    }

    [Fact]
    public void AMissingFileIsNeverASafeLocation()
    {
        Assert.False(StartupHelper.IsSecureLocation(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "GimboWall.exe")));
    }
}
