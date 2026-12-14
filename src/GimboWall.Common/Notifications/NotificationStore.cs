using System.Diagnostics;
using System.IO;
using System.Text.Json;
using GimboWall.Common.IO;
using GimboWall.Common.Models;

namespace GimboWall.Common.Notifications;

public sealed class NotificationStore
{
    private readonly string _path;
    private readonly List<AppNotification> _items = new();
    private readonly object _lock = new();
    private const int MaxItems = 150;
    private bool _dirty;

    public event Action? Changed;

    public NotificationStore(string? path = null)
    {
        _path = path ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "GimboWall", "notifications.json");
        Load();
    }

    public IReadOnlyList<AppNotification> All
    {
        get { lock (_lock) return _items.ToList(); }
    }

    public int UnreadCount
    {
        get { lock (_lock) return _items.Count(n => !n.Read); }
    }

    public AppNotification Add(AppNotificationKind kind, string? appPath = null, string? appName = null, string? detail = null)
    {
        AppNotification item;
        lock (_lock)
        {
            var existing = _items.FirstOrDefault(n =>
                n.Kind == kind &&
                string.Equals(n.AppPath ?? "", appPath ?? "", StringComparison.OrdinalIgnoreCase) &&
                // A program can have several foreign rules; each keeps its own "disable" action.
                (kind != AppNotificationKind.ForeignRule || n.AppName == appName) &&
                (kind == AppNotificationKind.PendingDecision || !n.Read));
            // Refreshing an entry that is still unread is not saved: in Block All every retry of a program lands here.
            var save = existing == null || existing.Read;
            if (existing != null)
            {
                existing.Timestamp = DateTime.UtcNow;
                existing.Read = false;
                if (!string.IsNullOrEmpty(appName)) existing.AppName = appName;
                if (!string.IsNullOrEmpty(detail)) existing.Detail = detail;
                item = existing;
            }
            else
            {
                item = new AppNotification
                {
                    Kind = kind,
                    AppPath = appPath,
                    AppName = appName,
                    Detail = detail
                };
                _items.Insert(0, item);
                while (_items.Count > MaxItems)
                    _items.RemoveAt(_items.Count - 1);
            }
            if (save) Save();
            else _dirty = true;
        }
        Changed?.Invoke();
        return item;
    }

    /// <summary>Saves the refreshes that <see cref="Add"/> kept in memory only; call it on exit.</summary>
    public void Flush()
    {
        lock (_lock)
            if (_dirty) Save();
    }

    public void MarkAllRead()
    {
        lock (_lock)
        {
            var any = false;
            foreach (var n in _items)
            {
                if (n.Read) continue;
                n.Read = true;
                any = true;
            }
            if (!any) return;
            Save();
        }
        Changed?.Invoke();
    }

    public void MarkRelatedRead(AppNotificationKind kind, string? appPath)
    {
        lock (_lock)
        {
            var any = false;
            foreach (var n in _items)
            {
                if (n.Read || n.Kind != kind) continue;
                if (!string.Equals(n.AppPath ?? "", appPath ?? "", StringComparison.OrdinalIgnoreCase)) continue;
                n.Read = true;
                any = true;
            }
            if (!any) return;
            Save();
        }
        Changed?.Invoke();
    }

    public void Remove(Guid id)
    {
        lock (_lock)
        {
            var n = _items.FirstOrDefault(i => i.Id == id);
            if (n == null) return;
            _items.Remove(n);
            Save();
        }
        Changed?.Invoke();
    }

    /// <summary>Removes every notification of a kind for one app (e.g. a resolved pending decision).</summary>
    public void RemoveRelated(AppNotificationKind kind, string? appPath)
    {
        lock (_lock)
        {
            var removed = _items.RemoveAll(n =>
                n.Kind == kind &&
                string.Equals(n.AppPath ?? "", appPath ?? "", StringComparison.OrdinalIgnoreCase));
            if (removed == 0) return;
            Save();
        }
        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_lock)
        {
            if (_items.Count == 0) return;
            _items.Clear();
            Save();
        }
        Changed?.Invoke();
    }

    public void PurgeObsoleteUpdateNotifications(Version currentVersion)
    {
        lock (_lock)
        {
            var removed = _items.RemoveAll(n =>
            {
                if (n.Kind != AppNotificationKind.UpdateAvailable) return false;
                var verStr = (n.Detail ?? n.AppName ?? "").Trim().TrimStart('v', 'V');
                if (Version.TryParse(verStr, out var v))
                {
                    return currentVersion >= v;
                }
                return false;
            });

            if (removed <= 0) return;
            Save();
        }
        Changed?.Invoke();
    }

    public void PurgeObsoleteProtectionOffNotifications()
    {
        lock (_lock)
        {
            var removed = _items.RemoveAll(n => n.Kind == AppNotificationKind.ProtectionOff);
            if (removed <= 0) return;
            Save();
        }
        Changed?.Invoke();
    }

    private void Load()
    {
        try
        {
            if (!System.IO.File.Exists(_path)) return;
            var json = AtomicFile.ReadAllTextRetrying(_path);
            var list = JsonSerializer.Deserialize<List<AppNotification>>(json);
            if (list == null) return;
            lock (_lock)
            {
                _items.Clear();
                _items.AddRange(list.OrderByDescending(n => n.Timestamp).Take(MaxItems));
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NotificationStore: could not load notifications: {ex.Message}");
            AtomicFile.PreserveUnreadable(_path);
        }
    }

    private void Save()
    {
        try
        {
            List<AppNotification> snap;
            lock (_lock)
            {
                snap = _items.ToList();
                _dirty = false;
            }
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NotificationStore: could not save notifications: {ex.Message}");
        }
    }
}
