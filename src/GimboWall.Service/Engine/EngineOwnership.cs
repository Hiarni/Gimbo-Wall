using System.Diagnostics;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using GimboWall.Common;
using GimboWall.Service.Wfp;

namespace GimboWall.Service.Engine;

/// <summary>The desktop app and the service can both run the engine; only the owner may touch the firewall, or they fight over the same rules and policy.</summary>
public static class EngineOwnership
{
    /// <summary>A semaphore, not a mutex: ownership moves across pool threads and a mutex is abandoned with its thread. The recovery script checks this name.</summary>
    internal const string DefaultName = @"Global\GimboWall_Engine_Ownership";

    /// <summary>Only for the tests.</summary>
    internal static string Name { get; set; } = DefaultName;

    /// <summary>Mutex the desktop application holds while it is running.</summary>
    private const string UiMutexName = @"Global\GimboWall_SingleInstance_Mutex";

    private static Semaphore? _owner;

    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    /// <summary>For unelevated test runs; elevated, Administrators own it explicitly, as "default owner = creator" would make it the user, whom the recovery script distrusts.</summary>
    private static readonly SecurityIdentifier? Self = WindowsIdentity.GetCurrent().Owner;

    /// <summary>Any user can create a Global\ semaphore; only one owned by Administrators or SYSTEM comes from a real host.</summary>
    internal static bool IsTrustedOwner(IdentityReference? owner) =>
        owner is SecurityIdentifier sid && (sid == Administrators || sid == LocalSystem || (!Environment.IsPrivilegedProcess && sid == Self));

    /// <summary>False when another host (e.g. the service) already owns the engine.</summary>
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

    /// <summary>Safe to go ahead: both real hosts run elevated and the service still steps aside for the app (IsUiRunning); only the start-up race guard is lost.</summary>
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

    /// <summary>The service steps aside while the desktop app runs.</summary>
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
            // Only an elevated GimboWall.exe next to this program counts: a copy elsewhere is not the app, one without admin rights cannot run the engine.
            return processes.Any(p => IsExeIn(AppContext.BaseDirectory, ProcessIdentity.GetImagePath(p.Id), "GimboWall.exe") && ProcessElevation.IsElevated(p.Id));
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }
    }

    /// <summary>Our two programs, shipped in one folder; another path merely containing "GimboWall" is asked about like any app.</summary>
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
