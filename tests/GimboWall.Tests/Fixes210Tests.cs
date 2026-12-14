using GimboWall.Common;
using GimboWall.Common.Models;
using GimboWall.Common.Notifications;

namespace GimboWall.Tests;

public class Fixes210Tests
{
    [Fact]
    public void ProgramNamesCannotForgeLinesOrReverseText()
    {
        Assert.Equal("Mozilla Firefox ✓ Verified", AppIdentity.Clean("Mozilla Firefox\n✓ Verified\r\n"));
        Assert.Equal("photo gpj.exe", AppIdentity.Clean("photo\u202Egpj.exe"));
        Assert.Null(AppIdentity.Clean(" \u200B\t "));
        var longName = AppIdentity.Clean(new string('a', 5000))!;
        Assert.Equal(100, longName.Length);
        Assert.EndsWith("…", longName);
        Assert.Equal(new string('b', 100), AppIdentity.Clean(new string('b', 100)));
    }

    [Fact]
    public void InvisibleCharactersInAPathAreShownAsCodes()
    {
        Assert.Equal(@"C:\x\photo<U+202E>gpj.exe", AppIdentity.ShowPath("C:\\x\\photo\u202Egpj.exe"));
        Assert.Equal(@"C:\Program Files\App\app.exe", AppIdentity.ShowPath(@"C:\Program Files\App\app.exe"));
        Assert.Equal(@"C:\x\a<U+2028>✓ Signed<U+2029>b<U+0009>.exe", AppIdentity.ShowPath("C:\\x\\a\u2028✓ Signed\u2029b\t.exe"));
    }

    [Fact]
    public void AFileNameCannotForgeLinesOrReverseText()
    {
        Assert.Equal("a ✓ Signed b.exe", AppIdentity.DisplayFileName("C:\\x\\a\u2028✓ Signed\u2029b.exe"));
        Assert.Equal("photo gpj.exe", AppIdentity.DisplayFileName("C:\\x\\photo\u202Egpj.exe"));
        Assert.Equal("unknown", AppIdentity.DisplayFileName(@"C:\x\"));
        // The name of a program without metadata falls back to the cleaned file name.
        Assert.Equal("a ✓ Signed b.exe", AppIdentity.ResolveName($"C:\\does-not-exist-{Guid.NewGuid():N}\\a\u2028✓ Signed\u2029b.exe"));
    }

    [Fact]
    public void ANoticeTheOtherProcessWroteSurvivesOurSave()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gimbowall-notifications-{Guid.NewGuid():N}.json");
        try
        {
            var app = new NotificationStore(path);
            app.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Old.exe", "Old", "1.2.3.4:443");
            var removed = app.All.Single().Id;

            // The service loads the file, adds its notice and saves.
            var service = new NotificationStore(path);
            service.Add(AppNotificationKind.PendingDecision, @"C:\Apps\Swapped.exe", "Swapped", "5.6.7.8:443");

            // The app removes its own item and saves from its older copy.
            app.Remove(removed);

            var onDisk = new NotificationStore(path).All;
            Assert.Contains(onDisk, n => n.AppPath == @"C:\Apps\Swapped.exe");
            Assert.DoesNotContain(onDisk, n => n.Id == removed);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
