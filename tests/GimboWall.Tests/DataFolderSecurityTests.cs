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
    public void AFilePlantedUnderTheFolderNameIsNeverUsedAsTheFolder()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_dir)!);
        File.WriteAllText(_dir, "planted");
        try
        {
            var ok = DataFolderSecurity.Harden(_dir);
            using var identity = WindowsIdentity.GetCurrent();
            if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                Assert.True(ok && Directory.Exists(_dir)); // moved aside, a real folder took its place
            else
                Assert.False(ok);
        }
        finally { try { File.Delete(_dir); } catch { } }
    }

    /// <summary>Put there by another account right before it is created: Create succeeds on an existing folder, and the
    /// recovery script would have run as SYSTEM from it. Needs admin rights, as on the build server.</summary>
    [Fact]
    public void AFolderPlantedJustBeforeCreatingIsNotUsed()
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) return;

        Assert.False(DataFolderSecurity.Harden(_dir, beforeCreate: () =>
        {
            var folder = Directory.CreateDirectory(_dir);
            var security = new DirectorySecurity();
            security.SetOwner(identity.User!);
            folder.SetAccessControl(security);
        }));
    }

    [Fact]
    public void TheFolderBelongsToAdministratorsAndUsersCannotOpenIt()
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
        // Read access would be enough to open a file exclusively and lock Gimbo Wall out of it.
        foreach (FileSystemAccessRule rule in rootSec.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            Assert.NotEqual(users, rule.IdentityReference);

        var fileSec = new FileInfo(file).GetAccessControl();
        Assert.Equal(admins, fileSec.GetOwner(typeof(SecurityIdentifier)));
        Assert.Empty(fileSec.GetAccessRules(includeExplicit: true, includeInherited: false, typeof(SecurityIdentifier)));
    }
}
