using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Tests;

public class NotificationTrimTests
{
    [Fact]
    public void AFloodOfBlockEntriesNeverPushesOutAnUnreadWarning()
    {
        var items = new List<AppNotification> { new() { Kind = AppNotificationKind.AppExecutableChanged } }; // the oldest entry
        for (var i = 0; i < NotificationStore.MaxItems + 20; i++)
        {
            items.Insert(0, new AppNotification { Kind = AppNotificationKind.SilentBlock, AppPath = $@"C:\x\a{i}.exe" });
            NotificationStore.Trim(items);
        }

        Assert.Equal(NotificationStore.MaxItems, items.Count);
        Assert.Contains(items, n => n.Kind == AppNotificationKind.AppExecutableChanged);
    }

    [Fact]
    public void ReadEntriesGoBeforeUnreadOnes()
    {
        var items = Enumerable.Range(0, NotificationStore.MaxItems).Select(_ => new AppNotification { Kind = AppNotificationKind.SilentBlock }).ToList();
        items[10].Read = true;
        var read = items[10];
        items.Insert(0, new AppNotification { Kind = AppNotificationKind.SilentBlock });
        NotificationStore.Trim(items);
        Assert.DoesNotContain(read, items);
    }
}
