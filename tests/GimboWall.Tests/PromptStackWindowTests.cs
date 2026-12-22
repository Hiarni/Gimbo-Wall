using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using GimboWall.Common.Models;
using GimboWall.Common.Settings;
using GimboWall.UI.Popup;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class PromptStackWindowTests
{
    private static readonly object StaLock = new();
    private static Dispatcher? _staDispatcher;

    internal static void RunInSta(Action action)
    {
        var dispatcher = GetOrStartStaDispatcher();
        Exception? captured = null;
        dispatcher.Invoke(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });

        if (captured != null)
        {
            ExceptionDispatchInfo.Capture(captured).Throw();
        }
    }

    private static Dispatcher GetOrStartStaDispatcher()
    {
        lock (StaLock)
        {
            if (_staDispatcher != null)
            {
                return _staDispatcher;
            }

            using var ready = new ManualResetEventSlim(false);
            Dispatcher? created = null;
            var thread = new Thread(() =>
            {
                if (System.Windows.Application.Current == null)
                {
                    _ = new System.Windows.Application
                    {
                        ShutdownMode = ShutdownMode.OnExplicitShutdown
                    };
                }
                ThemeManager.Apply(AppTheme.GimboWall);

                created = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            ready.Wait();
            _staDispatcher = created!;
            return _staDispatcher;
        }
    }

    private static ConnectionEvent MakeEvent(string appPath) => new()
    {
        AppPath = appPath,
        RemoteAddress = "93.184.216.34",
        RemotePort = 443,
        Protocol = "TCP",
        Direction = Direction.Outbound,
        ProcessId = 4242
    };

    /// <summary>The stack read "block on timeout" once at open: switched off from its own gear meanwhile, it still blocked every card for good.</summary>
    [Fact]
    public void ATimeoutFollowsTheSettingAtExpiryNotAtOpen()
    {
        var settingsProperty = typeof(GimboWall.UI.App).GetProperty(nameof(GimboWall.UI.App.Settings))!;
        var before = GimboWall.UI.App.Settings;
        try
        {
            RunInSta(() =>
            {
                settingsProperty.SetValue(null, new AppSettings { PopupAutoBlockEnabled = true, PopupAutoBlockSeconds = 60 });
                var win = new PromptStackWindow { Topmost = false, Opacity = 0 };
                var decisions = new List<(PopupDecision Decision, bool TimedOut)>();
                win.CardResolved += (_, d, t) => decisions.Add((d, t));
                win.AddCard(MakeEvent(@"C:\Tests\Waiting.exe"));

                GimboWall.UI.App.Settings.PopupAutoBlockEnabled = false;
                typeof(PromptStackWindow).GetField("_remaining", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(win, 1);
                typeof(PromptStackWindow).GetMethod("TickCountdown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(win, null);

                Assert.Equal([(PopupDecision.Dismiss, false)], decisions);

                // Opened without auto-block, the bar said "closes": switching it on meanwhile must not block for good.
                var quiet = new PromptStackWindow { Topmost = false, Opacity = 0 };
                var quietDecisions = new List<(PopupDecision Decision, bool TimedOut)>();
                quiet.CardResolved += (_, d, t) => quietDecisions.Add((d, t));
                quiet.AddCard(MakeEvent(@"C:\Tests\Quiet.exe"));
                GimboWall.UI.App.Settings.PopupAutoBlockEnabled = true;
                typeof(PromptStackWindow).GetField("_remaining", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(quiet, 1);
                typeof(PromptStackWindow).GetMethod("TickCountdown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(quiet, null);

                Assert.Equal([(PopupDecision.Dismiss, false)], quietDecisions);
            });
        }
        finally { RunInSta(() => settingsProperty.SetValue(null, before)); }
    }

    [Fact]
    public void AtTheBottomANewCardGoesOnTopSoTheOlderOneStaysUnderThePointer()
    {
        RunInSta(() =>
        {
            var win = new PromptStackWindow { Topmost = false, Opacity = 0 };
            win.AddCard(MakeEvent(@"C:\Tests\Older.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\Newer.exe"));

            var paths = win.CardsContainer.Children.OfType<PromptCardControl>().Select(c => c.Event.AppPath).ToList();
            Assert.Equal([@"C:\Tests\Newer.exe", @"C:\Tests\Older.exe"], paths);
            win.Close();
        });
    }

    [Fact]
    public void NewCardHoldsAllowButtonsButNotBlock()
    {
        RunInSta(() =>
        {
            var win = new PromptStackWindow
            {
                Topmost = false,
                Opacity = 0,
                IsCursorOverWindow = () => false
            };
            win.AddCard(MakeEvent(@"C:\Tests\GuardOne.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\GuardTwo.exe"));
            win.Show();

            var cards = win.CardsContainer.Children.OfType<PromptCardControl>().ToList();
            Assert.All(cards, card =>
            {
                Assert.False(card.AllowBtn.IsEnabled);
                Assert.False(card.AllowOnceBtn.IsEnabled);
                Assert.True(card.BlockBtn.IsEnabled);
            });
            Assert.False(win.AllowAllBtn.IsEnabled);
            Assert.False(win.BlockAllBtn.IsEnabled);

            win.Close();
        });
    }

    [Fact]
    public void ScrollingStackIsAsHighAsTheCardsItShows()
    {
        RunInSta(() =>
        {
            var win = new PromptStackWindow { Topmost = false, Opacity = 0 };
            win.AddCard(MakeEvent(@"C:\Tests\ShortOne.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\ShortTwo.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\TallInbound.exe") with { Direction = Direction.Inbound });
            win.Show();
            win.RecalculateLayoutAndPosition(guard: false);

            var shown = win.CardsContainer.Children.OfType<PromptCardControl>().Take(2).Sum(c => c.DesiredSize.Height);
            var workArea = GimboWall.UI.Services.WorkAreaMaximize.GetWorkAreaDip(win).Height;
            if (win.ActualHeight >= workArea - 1)
            {
                // A small screen (build server): FitToWorkArea already cut the stack to the screen, so only that is checked.
                Assert.True(win.ActualHeight <= workArea + 1);
                win.Close();
                return;
            }
            Assert.Equal(shown, win.CardsScrollViewer.MaxHeight, 1);
            win.Close();
        });
    }

    [Fact]
    public void AStackThatJumpsUnderAStillPointerHoldsItsButtons()
    {
        RunInSta(() =>
        {
            var cursorOver = false;
            var win = new PromptStackWindow { Topmost = false, Opacity = 0, IsPointerOver = () => false, IsCursorOverWindow = () => cursorOver };
            win.AddCard(MakeEvent(@"C:\Tests\JumpOne.exe"));
            win.Show();
            var card = win.CardsContainer.Children.OfType<PromptCardControl>().Single();
            card.AllowBtn.IsEnabled = true;
            card.BlockBtn.IsEnabled = true;

            // A card grew while the pointer was elsewhere: no guard.
            win.RecalculateLayoutAndPosition(guard: false);
            Assert.True(card.AllowBtn.IsEnabled);

            // The stack snapped back under the pointer: IsMouseOver does not know yet, the cursor check does.
            cursorOver = true;
            win.RecalculateLayoutAndPosition(guard: false);
            Assert.False(card.AllowBtn.IsEnabled);
            Assert.False(card.BlockBtn.IsEnabled);

            win.Close();
        });
    }

    [Fact]
    public void UnderThePointerBlockIsHeldAfterTheCardsMove()
    {
        RunInSta(() =>
        {
            var win = new PromptStackWindow { Topmost = false, Opacity = 0, IsPointerOver = () => true };
            win.AddCard(MakeEvent(@"C:\Tests\MoveOne.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\MoveTwo.exe"));
            win.Show();

            var cards = win.CardsContainer.Children.OfType<PromptCardControl>().ToList();
            Assert.All(cards, card => Assert.False(card.BlockBtn.IsEnabled));

            // A double click on Block: the second click must not reach the card that slid in.
            win.RemoveCard(cards[1], PopupDecision.BlockAlways);
            Assert.False(cards[0].BlockBtn.IsEnabled);

            win.Close();
        });
    }

    [Fact]
    public void ExternalCloseResolvesAllPendingCardsAsDismissOnce()
    {
        RunInSta(() =>
        {
            var resolved = new List<(string AppPath, PopupDecision Decision, bool TimedOut)>();
            var win = new PromptStackWindow
            {
                Topmost = false,
                Opacity = 0
            };
            win.CardResolved += (card, decision, timedOut) =>
                resolved.Add((card.Event.AppPath, decision, timedOut));

            win.AddCard(MakeEvent(@"C:\Tests\AppOne.exe"));
            win.AddCard(MakeEvent(@"C:\Tests\AppTwo.exe"));

            win.Show();
            win.Close();

            Assert.Equal(0, win.ActiveCount);
            Assert.Equal(2, resolved.Count);
            Assert.All(resolved, item =>
            {
                Assert.Equal(PopupDecision.Dismiss, item.Decision);
                Assert.False(item.TimedOut);
            });
            Assert.Equal(@"C:\Tests\AppOne.exe", resolved[0].AppPath);
            Assert.Equal(@"C:\Tests\AppTwo.exe", resolved[1].AppPath);
        });
    }

    [Fact]
    public void ExplicitDismissAndIndividualDecisionsDoNotDoubleResolveOnClose()
    {
        RunInSta(() =>
        {
            var dismissResolved = new List<(string AppPath, PopupDecision Decision, bool TimedOut)>();
            var win1 = new PromptStackWindow
            {
                Topmost = false,
                Opacity = 0
            };
            win1.CardResolved += (card, decision, timedOut) =>
                dismissResolved.Add((card.Event.AppPath, decision, timedOut));

            win1.AddCard(MakeEvent(@"C:\Tests\BulkOne.exe"));
            win1.AddCard(MakeEvent(@"C:\Tests\BulkTwo.exe"));
            win1.Show();
            win1.DismissAll();

            Assert.Equal(2, dismissResolved.Count);
            Assert.All(dismissResolved, item => Assert.Equal(PopupDecision.Dismiss, item.Decision));

            var singleResolved = new List<(string AppPath, PopupDecision Decision, bool TimedOut)>();
            var win2 = new PromptStackWindow
            {
                Topmost = false,
                Opacity = 0
            };
            win2.CardResolved += (card, decision, timedOut) =>
                singleResolved.Add((card.Event.AppPath, decision, timedOut));

            var ev1 = MakeEvent(@"C:\Tests\SingleOne.exe");
            var ev2 = MakeEvent(@"C:\Tests\SingleTwo.exe");
            win2.AddCard(ev1);
            win2.AddCard(ev2);
            win2.Show();

            var card1 = win2.CardsContainer.Children.OfType<PromptCardControl>().First();
            card1.TriggerDecision(PopupDecision.AllowOnce);
            var card2 = win2.CardsContainer.Children.OfType<PromptCardControl>().First();
            card2.TriggerDecision(PopupDecision.AllowAlways);

            Assert.Equal(0, win2.ActiveCount);
            Assert.Equal(2, singleResolved.Count);
            Assert.Equal(PopupDecision.AllowOnce, singleResolved[0].Decision);
            Assert.Equal(PopupDecision.AllowAlways, singleResolved[1].Decision);
        });
    }
}
