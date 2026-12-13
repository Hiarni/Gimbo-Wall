using System.Net;
using System.Net.Sockets;
using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// The prompt only warns about ports another computer can reach. Loopback, short-lived
/// UDP client ports and the discovery ports every browser binds do not count.
/// </summary>
public class ListeningPortsTests
{
    /// <summary>
    /// Reads the real tables of this process. Only loopback is bound here: a listener on
    /// 0.0.0.0 would make Windows Firewall show its "allow access" dialog during the test.
    /// </summary>
    [Fact]
    public void ReadsTheOwnSocketsButDoesNotCountLoopback()
    {
        var tcp4 = new TcpListener(IPAddress.Loopback, 0);
        var tcp6 = new TcpListener(IPAddress.IPv6Loopback, 0);
        tcp4.Start();
        tcp6.Start();
        using var udp4 = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        try
        {
            var pid = Environment.ProcessId;
            var tcp4Port = ((IPEndPoint)tcp4.LocalEndpoint).Port;
            var tcp6Port = ((IPEndPoint)tcp6.LocalEndpoint).Port;
            var udp4Port = ((IPEndPoint)udp4.Client.LocalEndPoint!).Port;

            var raw = ProcessIdentity.ReadBoundEndpoints(pid);
            Assert.Contains(raw, e => !e.Udp && e.Port == tcp4Port && e.Address.Equals(IPAddress.Loopback));
            Assert.Contains(raw, e => !e.Udp && e.Port == tcp6Port && e.Address.Equals(IPAddress.IPv6Loopback));
            Assert.Contains(raw, e => e.Udp && e.Port == udp4Port && e.Address.Equals(IPAddress.Loopback));

            var counted = ProcessIdentity.GetListeningPorts(pid);
            Assert.DoesNotContain(counted, p => p.Port == tcp4Port || p.Port == tcp6Port || p.Port == udp4Port);
        }
        finally
        {
            tcp4.Stop();
            tcp6.Stop();
        }
    }

    [Theory]
    [InlineData(false, "0.0.0.0", 27036, true)]
    [InlineData(true, "0.0.0.0", 27036, true)]
    [InlineData(false, "::", 8080, true)]
    [InlineData(false, "192.168.1.20", 3389, true)]
    [InlineData(false, "0.0.0.0", 60000, true)]
    [InlineData(false, "127.0.0.1", 8080, false)]
    [InlineData(false, "127.5.5.5", 8080, false)]
    [InlineData(false, "::1", 8080, false)]
    [InlineData(true, "0.0.0.0", 49152, false)]
    [InlineData(true, "::", 60000, false)]
    [InlineData(true, "0.0.0.0", 5353, false)]
    [InlineData(true, "::", 5355, false)]
    [InlineData(true, "0.0.0.0", 1900, false)]
    [InlineData(true, "0.0.0.0", 3702, false)]
    [InlineData(true, "0.0.0.0", 137, false)]
    [InlineData(true, "0.0.0.0", 138, false)]
    public void CountsOnlyPortsReachableFromOutside(bool udp, string address, int port, bool expected)
    {
        Assert.Equal(expected, ProcessIdentity.IsReachableFromOutside(udp, IPAddress.Parse(address), port));
    }
}
