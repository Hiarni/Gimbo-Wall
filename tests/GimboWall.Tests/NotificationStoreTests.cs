using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Tests;

public class NotificationStoreTests
{
    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), $"gimbowall-notifications-{Guid.NewGuid():N}.json");

    /// <summary>The service's copy wrote back what the app had removed or read meanwhile.</summary>
    [Fact]
    public void ARemovalOrReadInTheOtherProcessIsNotUndone()
    {
        var path = TempPath();
        try
        {
            var app = new NotificationStore(path);
            var gone = app.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\Gone.exe", "Gone");
            app.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\Seen.exe", "Seen");
            var service = new NotificationStore(path);

            app.Remove(gone.Id);
            app.MarkAllRead();
            service.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\New.exe", "New");

            var now = new NotificationStore(path).All;
            Assert.DoesNotContain(now, n => n.AppName == "Gone");
            Assert.True(now.Single(n => n.AppName == "Seen").Read);
            Assert.False(now.Single(n => n.AppName == "New").Read);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    /// <summary>A write that failed cleared the unsaved mark first: the read marks were not saved on exit and came back unread.</summary>
    [Fact]
    public void AFailedWriteIsSavedByTheFlush()
    {
        var path = TempPath();
        try
        {
            var store = new NotificationStore(path);
            store.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\Seen.exe", "Seen");
            File.SetAttributes(path, FileAttributes.ReadOnly);
            store.MarkAllRead();
            Assert.False(new NotificationStore(path).All.Single().Read);

            File.SetAttributes(path, FileAttributes.Normal);
            Assert.True(store.Flush());

            Assert.True(new NotificationStore(path).All.Single().Read);
        }
        finally
        {
            if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); }
        }
    }

    /// <summary>A file held by a scanner was overwritten with this copy only: the service's warning in it was gone.</summary>
    [Fact]
    public void AHeldFileIsNotWrittenOverWhatTheOtherProcessAdded()
    {
        var path = TempPath();
        try
        {
            new NotificationStore(path).Add(AppNotificationKind.AutoBlocked, @"C:\Apps\FromService.exe", "FromService");
            NotificationStore app;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                app = new NotificationStore(path);
                app.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\FromApp.exe", "FromApp");
            }
            app.Flush();

            var names = new NotificationStore(path).All.Select(n => n.AppName).OrderBy(n => n).ToList();
            Assert.Equal(["FromApp", "FromService"], names);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void APendingDecisionIsReusedAfterBeingRead()
    {
        var path = TempPath();
        try
        {
            var store = new NotificationStore(path);
            store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo", "1.2.3.4:443");
            store.MarkAllRead();

            store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo", "5.6.7.8:443");

            var item = Assert.Single(store.All);
            Assert.False(item.Read);
            Assert.Equal("5.6.7.8:443", item.Detail);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void ABrokenNotificationsFileIsKeptBeforeItIsOverwritten()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GimboWallTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "notifications.json");
        try
        {
            File.WriteAllText(path, "not json");

            var store = new NotificationStore(path);
            store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Demo.exe", "Demo");

            var copy = Assert.Single(Directory.GetFiles(dir, "notifications.json.corrupt-*"));
            Assert.Equal("not json", File.ReadAllText(copy));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void RemoveRelatedOnlyRemovesTheRequestedKindAndApp()
    {
        var path = TempPath();
        try
        {
            var store = new NotificationStore(path);
            store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\A.exe", "A");
            store.Add(AppNotificationKind.PendingDecision, @"C:\Apps\B.exe", "B");
            store.Add(AppNotificationKind.AutoBlocked, @"C:\Apps\A.exe", "A");

            store.RemoveRelated(AppNotificationKind.PendingDecision, @"C:\Apps\A.exe");

            Assert.DoesNotContain(store.All, n =>
                n.Kind == AppNotificationKind.PendingDecision &&
                n.AppPath == @"C:\Apps\A.exe");
            Assert.Contains(store.All, n =>
                n.Kind == AppNotificationKind.PendingDecision &&
                n.AppPath == @"C:\Apps\B.exe");
            Assert.Contains(store.All, n =>
                n.Kind == AppNotificationKind.AutoBlocked &&
                n.AppPath == @"C:\Apps\A.exe");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
