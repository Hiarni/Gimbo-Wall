using System.Diagnostics;
using System.Threading;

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
                // The object dies with the last handle, so a crashed owner frees it for the next one.
                var owner = new Semaphore(1, 1, Name);
                if (!owner.WaitOne(timeout ?? TimeSpan.Zero))
                {
                    owner.Dispose();
                    return false;
                }

                _owner = owner;
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"EngineOwnership: could not acquire the engine ownership: {ex.Message}");
                return false;
            }
        }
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
        foreach (var p in processes) p.Dispose();
        return processes.Length > 0;
    }
}
