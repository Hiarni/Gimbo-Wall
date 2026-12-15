using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class ConnectivityConfirmTests
{
    private static Func<Task<bool>> Answers(params bool[] results)
    {
        var queue = new Queue<bool>(results);
        return () => Task.FromResult(queue.Dequeue());
    }

    [Fact]
    public async Task OneFailedProbeIsNotYetALoss() =>
        Assert.True(await ConnectivityService.ConfirmedAsync(Answers(false, true), wasOnline: true, TimeSpan.Zero));

    [Fact]
    public async Task TwoFailedProbesAreALoss() =>
        Assert.False(await ConnectivityService.ConfirmedAsync(Answers(false, false), wasOnline: true, TimeSpan.Zero));

    [Fact]
    public async Task WhileOfflineOneProbeDecides()
    {
        Assert.False(await ConnectivityService.ConfirmedAsync(Answers(false), wasOnline: false, TimeSpan.Zero));
        Assert.True(await ConnectivityService.ConfirmedAsync(Answers(true), wasOnline: false, TimeSpan.Zero));
    }
}
