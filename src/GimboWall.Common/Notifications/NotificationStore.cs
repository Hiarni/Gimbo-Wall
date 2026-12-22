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
    internal const int MaxItems = 150;
    private bool _dirty;
    // Ids this store has read or written: one missing from memory was removed here, one unknown was added by the other process.
    private readonly HashSet<Guid> _known = new();
    // Ids in the file as of the last read or write, and ids changed here since: an entry not changed here takes the file's
    // state, so a removal or "read" by the other process is not written back from this copy.
    private HashSet<Guid> _synced = new();
    private readonly HashSet<Guid> _touched = new();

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

    /// <summary>Read and routine entries go first: a program blocked under many names must not push an unread warning about itself out.</summary>
    internal static void Trim(List<AppNotification> items)
    {
        while (items.Count > MaxItems)
        {
            var oldest = items.FindLastIndex(n => n.Read);
            if (oldest < 0) oldest = items.FindLastIndex(n => n.Kind is AppNotificationKind.SilentBlock or AppNotificationKind.AutoBlocked
                or AppNotificationKind.PendingDecision or AppNotificationKind.InternetLost or AppNotificationKind.InternetRestored
                or AppNotificationKind.AppVersionChanged or AppNotificationKind.UpdateAvailable);
            items.RemoveAt(oldest < 0 ? items.Count - 1 : oldest);
        }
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
                (kind is not (AppNotificationKind.ForeignRule or AppNotificationKind.ForeignRuleKeptOff) || n.AppName == appName) &&
                (kind == AppNotificationKind.PendingDecision || !n.Read));
            // Refreshing an entry that is still unread is not saved: in Block All every retry of a program lands here.
            var save = existing == null || existing.Read;
            if (existing != null)
            {
                existing.Timestamp = DateTime.UtcNow;
                existing.Read = false;
                _touched.Add(existing.Id);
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
                _touched.Add(item.Id);
                _items.Insert(0, item);
                Trim(_items);
            }
            if (save) Save();
            else _dirty = true;
        }
        Changed?.Invoke();
        return item;
    }

    /// <summary>Saves the refreshes that <see cref="Add"/> kept in memory only; call it on exit.</summary>
    /// <returns>False while something is still unsaved (the file was held or could not be written).</returns>
    public bool Flush()
    {
        lock (_lock)
        {
            if (_dirty) Save();
            return !_dirty;
        }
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
                _touched.Add(n.Id);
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
                _touched.Add(n.Id);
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

    public int RemoveAll(Predicate<AppNotification> match)
    {
        int removed;
        lock (_lock)
        {
            removed = _items.RemoveAll(match);
            if (removed == 0) return 0;
            Save();
        }
        Changed?.Invoke();
        return removed;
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
                _known.UnionWith(list.Select(n => n.Id));
                _synced = list.Select(n => n.Id).ToHashSet();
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
            // The service and the app both write this file; keep what the other one added since we read it.
            List<AppNotification>? onDisk = null;
            try
            {
                if (System.IO.File.Exists(_path)) onDisk = JsonSerializer.Deserialize<List<AppNotification>>(AtomicFile.ReadAllTextRetrying(_path));
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                // Held by a scanner: written now, the file would lose what the other process added (a signer warning of the
                // service). Saved with the next change or the flush instead.
                lock (_lock) _dirty = true;
                return;
            }
            catch { }
            List<AppNotification> snap;
            lock (_lock)
            {
                if (onDisk != null)
                {
                    var disk = new Dictionary<Guid, AppNotification>();
                    foreach (var n in onDisk) disk.TryAdd(n.Id, n);
                    // Removed or changed there since this copy last saw the file, and not changed here: the file's state stands.
                    _items.RemoveAll(i => _synced.Contains(i.Id) && !disk.ContainsKey(i.Id) && !_touched.Contains(i.Id));
                    for (var i = 0; i < _items.Count; i++)
                        if (!_touched.Contains(_items[i].Id) && disk.TryGetValue(_items[i].Id, out var there)) _items[i] = there;
                    var added = onDisk.Where(n => !_known.Contains(n.Id) && _items.All(i => i.Id != n.Id)).ToList();
                    if (added.Count > 0)
                    {
                        _items.AddRange(added);
                        _items.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));
                        Trim(_items);
                    }
                    _known.UnionWith(onDisk.Select(n => n.Id));
                }
                snap = _items.ToList();
                _known.UnionWith(snap.Select(n => n.Id));
                _dirty = false;
            }
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(snap, new JsonSerializerOptions { WriteIndented = true }));
            lock (_lock)
            {
                _synced = snap.Select(n => n.Id).ToHashSet();
                _touched.Clear();
            }
        }
        catch (Exception ex)
        {
            // Saved again by the next change or the flush on exit.
            lock (_lock) _dirty = true;
            Debug.WriteLine($"NotificationStore: could not save notifications: {ex.Message}");
        }
    }
}
