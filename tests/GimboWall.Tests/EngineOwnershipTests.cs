using GimboWall.Service.Engine;

namespace GimboWall.Tests;

/// <summary>
/// Ownership is taken and given back on thread-pool threads. It must stay taken when the
/// acquiring thread ends and must really be given back from another thread, otherwise the
/// app and the service both believe they own the firewall.
/// </summary>
public class EngineOwnershipTests : IDisposable
{
    private readonly string _name = @"Local\GimboWallTest_" + Guid.NewGuid().ToString("N");

    public EngineOwnershipTests() => EngineOwnership.Name = _name;

    public void Dispose()
    {
        EngineOwnership.Release();
        EngineOwnership.Name = EngineOwnership.DefaultName;
        GC.SuppressFinalize(this);
    }

    private bool OtherHostCanAcquire()
    {
        using var other = new Semaphore(1, 1, _name);
        if (!other.WaitOne(0)) return false;
        other.Release();
        return true;
    }

    [Fact]
    public void OwnershipSurvivesTheAcquiringThreadAndIsReleasedFromAnother()
    {
        var acquired = false;
        var acquirer = new Thread(() => acquired = EngineOwnership.TryAcquire());
        acquirer.Start();
        acquirer.Join();
        Assert.True(acquired);

        // The thread is gone: a mutex would now be abandoned and handed to the next caller.
        Assert.False(OtherHostCanAcquire());

        var releaser = new Thread(EngineOwnership.Release);
        releaser.Start();
        releaser.Join();

        Assert.False(EngineOwnership.IsOwned);
        Assert.True(OtherHostCanAcquire());
    }

    [Fact]
    public void AnotherOwnerBlocksTheAcquire()
    {
        using var other = new Semaphore(1, 1, _name);
        Assert.True(other.WaitOne(0));

        Assert.False(EngineOwnership.TryAcquire());

        other.Release();
        Assert.True(EngineOwnership.TryAcquire());
    }
}
