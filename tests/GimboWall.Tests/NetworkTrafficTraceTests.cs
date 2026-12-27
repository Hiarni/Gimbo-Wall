using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class NetworkTrafficTraceTests
{
    // Process, size, remote address, local address, ports: as Windows lays the event out.
    private static byte[] Event(int pid, uint size, string remote)
    {
        var address = IPAddress.Parse(remote).GetAddressBytes();
        var data = new byte[8 + address.Length * 2 + 4];
        BinaryPrimitives.WriteInt32LittleEndian(data, pid);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), size);
        address.CopyTo(data, 8);
        return data;
    }

    /// <summary>A download used to show as nothing, and saving it to disk as an upload.</summary>
    [Theory]
    [InlineData(10, "93.184.216.34", 0, 1400)]
    [InlineData(11, "93.184.216.34", 1400, 0)]
    [InlineData(42, "93.184.216.34", 0, 1400)]
    [InlineData(43, "93.184.216.34", 1400, 0)]
    [InlineData(26, "2606:2800::1", 0, 1400)]
    [InlineData(27, "2606:2800::1", 1400, 0)]
    [InlineData(58, "2606:2800::1", 0, 1400)]
    [InlineData(59, "2606:2800::1", 1400, 0)]
    public void ReceivedIsDownloadAndSentIsUpload(int id, string remote, long down, long up)
    {
        Assert.True(NetworkTrafficTrace.TryRead(id, Event(4711, 1400, remote), out var pid, out var d, out var u, out _));
        Assert.Equal((4711, down, up), (pid, d, u));
    }

    /// <summary>A program that ends right after its download lost the bytes of the last second.</summary>
    [Fact]
    public void AProgramThatJustEndedKeepsItsPath()
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c pause")
            { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        var pid = process.Id;
        var path = ProcessBandwidthService.Instance.ResolvePidToPath(pid);
        process.Kill();
        process.WaitForExit();
        process.Close(); // an open handle keeps the start time readable
        Assert.NotNull(path);
        Assert.Equal(path, ProcessBandwidthService.Instance.ResolvePidToPath(pid));
    }

    /// <summary>A media server on the same PC, reached by the PC's own network address: nothing crosses the adapter.</summary>
    [Theory]
    [InlineData("192.168.1.20", 11)]
    [InlineData("fd00::20", 27)]
    public void TrafficToThePcsOwnAddressDoesNotCount(string own, int id)
    {
        var data = Event(4711, 1400, own);
        var address = IPAddress.Parse(own).GetAddressBytes();
        address.CopyTo(data, 8 + address.Length);
        Assert.False(NetworkTrafficTrace.TryRead(id, data, out _, out _, out _, out _));
    }

    [Fact]
    public void TrafficWithinThePcAndOtherEventsDoNotCount()
    {
        Assert.False(NetworkTrafficTrace.TryRead(11, Event(4711, 1400, "127.0.0.1"), out _, out _, out _, out _));
        Assert.False(NetworkTrafficTrace.TryRead(27, Event(4711, 1400, "::1"), out _, out _, out _, out _));
        // 18: the same bytes again, copied on to the program.
        Assert.False(NetworkTrafficTrace.TryRead(18, Event(4711, 1400, "93.184.216.34"), out _, out _, out _, out _));
        Assert.False(NetworkTrafficTrace.TryRead(11, new byte[8], out _, out _, out _, out _));
        Assert.False(NetworkTrafficTrace.TryRead(27, Event(4711, 1400, "93.184.216.34"), out _, out _, out _, out _));
    }
}
