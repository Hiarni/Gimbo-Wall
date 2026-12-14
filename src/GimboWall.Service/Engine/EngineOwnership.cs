using System.Diagnostics;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using GimboWall.Common;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>
/// Single owner guard for the firewall engine.
///
/// GimboWall can run the engine from the desktop application or from the Windows
/// service. Both would otherwise create, remove and rewrite the same Windows Firewall
/// rules, fighting over the machine-wide profile policy. Only the owner of the engine
/// is allowed to touch the firewall.
/// </summary>
public static class EngineOwnership
{
    /// <summary>
    /// A semaphore, not a mutex: ownership is taken and given back on arbitrary pool threads,
    /// and a mutex is tied to its thread (abandoned when that thread ends). The recovery
    /// script checks the same name to tell whether an engine is alive.
    /// </summary>
    internal const string DefaultName = @"Global\GimboWall_Engine_Ownership";

    /// <summary>Overrides the name. Only used by the tests.</summary>
    internal static string Name { get; set; } = DefaultName;

    /// <summary>Mutex the desktop application holds while it is running.</summary>
    private const string UiMutexName = @"Global\GimboWall_SingleInstance_Mutex";

    private static Semaphore? _owner;

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    /// <summary>
    /// The owner an unelevated test run gives its objects. Elevated, the semaphore is given to Administrators explicitly:
    /// under the policy "default owner = object creator" this would be the user, whom the recovery script does not trust.
    /// </summary>
    private static readonly SecurityIdentifier? Self = WindowsIdentity.GetCurrent().Owner;

    /// <summary>
    /// Any user can create a Global\ semaphore; only one owned by Administrators or SYSTEM comes from a real host.
    /// </summary>
    internal static bool IsTrustedOwner(IdentityReference? owner) =>
        owner is SecurityIdentifier sid && (sid == Administrators || sid == LocalSystem || (!Environment.IsPrivilegedProcess && sid == Self));

    /// <summary>
    /// Tries to become the owner of the engine. Returns false when another host
    /// (the Windows service, for instance) already owns it.
    /// </summary>
    public static bool TryAcquire(TimeSpan? timeout = null)
    {
        lock (typeof(EngineOwnership))
        {
            if (_owner != null) return true;

            try
            {
                var security = new SemaphoreSecurity();
                if (Environment.IsPrivilegedProcess) security.SetOwner(Administrators);
                foreach (var sid in new[] { Administrators, LocalSystem, Self })
                {
                    if (sid != null) security.AddAccessRule(new SemaphoreAccessRule(sid, SemaphoreRights.FullControl, AccessControlType.Allow));
                }

                // The object dies with the last handle, so a crashed owner frees it for the next one.
                var owner = SemaphoreAcl.Create(1, 1, Name, out var createdNew, security);
                if (!createdNew && !IsTrustedOwner(owner.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                {
                    owner.Dispose();
                    return TakeOverSquattedName();
                }
                if (!owner.WaitOne(timeout ?? TimeSpan.Zero))
                {
                    owner.Dispose();
                    return false;
                }

                _owner = owner;
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
            {
                // A real host always lets Administrators and SYSTEM in and makes a semaphore: anything else was planted.
                return TakeOverSquattedName();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"EngineOwnership: could not acquire the engine ownership: {ex.Message}");
                return false;
            }
        }
    }

    /// <summary>
    /// Another program holds the name. Going ahead is safe: both real hosts run elevated and the service
    /// still steps aside while the app runs (IsUiRunning), so only the guard against a start-up race is lost.
    /// </summary>
    private static bool TakeOverSquattedName()
    {
        // A test name is no event of the real app and must not end up in its log.
        if (Name == DefaultName)
        {
            try
            {
                File.AppendAllText(Path.Combine(PolicyRecovery.DataDirectory, "error.log"),
                    $"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)} [EngineOwnership] {Name} was created by another program; the engine runs without it.{Environment.NewLine}",
                    Encoding.UTF8);
            }
            catch { }
        }

        // Stands in for the planted object, so Release and IsOwned work as usual.
        _owner = new Semaphore(0, 1);
        return true;
    }

    public static void Release()
    {
        lock (typeof(EngineOwnership))
        {
            if (_owner == null) return;
            try { _owner.Release(); } catch { }
            try { _owner.Dispose(); } catch { }
            _owner = null;
        }
    }

    public static bool IsOwned => _owner != null;

    /// <summary>
    /// Reports whether the desktop application is running. The service uses it to
    /// step aside and let the interactive session own the engine.
    /// </summary>
    public static bool IsUiRunning()
    {
        // Only opened, never created or waited on: owning it for a moment would make a starting UI see itself as a second instance and quit.
        bool named;
        try
        {
            named = Mutex.TryOpenExisting(UiMutexName, out var uiMutex);
            uiMutex?.Dispose();
        }
        catch (UnauthorizedAccessException)
        {
            // It exists, only its DACL keeps this account out.
            named = true;
        }
        catch
        {
            return false;
        }
        // Any program can create the name; without a running app it must not keep the service from protecting.
        return named && IsUiProcessRunning();
    }

    private static bool IsUiProcessRunning()
    {
        var processes = Process.GetProcessesByName("GimboWall");
        try
        {
            // A GimboWall.exe copied anywhere else is not the app: only the one next to this program counts.
            // The real exe started without admin rights (RunAsInvoker) cannot run the engine and must not make the service step aside.
            return processes.Any(p => IsExeIn(AppContext.BaseDirectory, ProcessIdentity.GetImagePath(p.Id), "GimboWall.exe") && ProcessElevation.IsElevated(p.Id));
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }
    }

    /// <summary>
    /// Our own two programs, which ship in one folder. Another path that merely contains
    /// "GimboWall" is an ordinary app and gets asked about like any other.
    /// </summary>
    public static bool IsOwnExe(string? path) =>
        IsExeIn(AppContext.BaseDirectory, path, "GimboWall.exe", "GimboWall.Service.exe");

    internal static bool IsExeIn(string dir, string? path, params string[] names)
    {
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            var full = Path.GetFullPath(path);
            return names.Any(n => full.Equals(Path.GetFullPath(Path.Combine(dir, n)), StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }
}
