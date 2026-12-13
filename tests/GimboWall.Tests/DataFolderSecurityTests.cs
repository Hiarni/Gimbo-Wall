using System.Security.AccessControl;
using System.Security.Principal;
using GimboWall.Common.IO;

namespace GimboWall.Tests;

public class DataFolderSecurityTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheFolderBelongsToAdministratorsAndUsersCanOnlyRead()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "backups"));
        var file = Path.Combine(_dir, "rules.json");
        File.WriteAllText(file, "[]");

        DataFolderSecurity.Harden(_dir);

        // Without elevation the call must be a harmless no-op; the checks need admin rights.
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) return;

        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);

        var rootSec = new DirectoryInfo(_dir).GetAccessControl();
        Assert.Equal(admins, rootSec.GetOwner(typeof(SecurityIdentifier)));
        Assert.True(rootSec.AreAccessRulesProtected);
        foreach (FileSystemAccessRule rule in rootSec.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.IdentityReference.Equals(users))
                Assert.Equal(0, (int)(rule.FileSystemRights & (FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete)));
        }

        var fileSec = new FileInfo(file).GetAccessControl();
        Assert.Equal(admins, fileSec.GetOwner(typeof(SecurityIdentifier)));
        Assert.Empty(fileSec.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier)));
    }
}
