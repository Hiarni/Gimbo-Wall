using GimboWall.Common;

namespace GimboWall.Tests;

public class NetworkEndpointTests
{
    [Theory]
    [InlineData(443, "HTTPS")]
    [InlineData(53, "DNS")]
    [InlineData(445, "SMB")]
    [InlineData(22, "SSH")]
    public void KnownPortsGetTheirServiceName(int port, string expected)
    {
        Assert.Equal(expected, NetworkEndpoint.ServiceLabel("TCP", port));
    }

    [Theory]
    [InlineData(465)]
    [InlineData(853)]
    [InlineData(135)]
    [InlineData(5228)]
    public void PromptCardAndLogNameAPortAlike(int port)
    {
        Assert.Equal(ServiceNames.Get(port), NetworkEndpoint.ServiceLabel("TCP", port));
    }

    [Fact]
    public void UnknownPortsFallBackToTheProtocol()
    {
        Assert.Equal("UDP", NetworkEndpoint.ServiceLabel("UDP", 51234));
        Assert.Equal("TCP", NetworkEndpoint.ServiceLabel("", 51234));
    }

    [Theory]
    [InlineData("93.184.216.34:443", "93.184.216.34")]
    [InlineData("[2606:2800:220:1:248:1893:25c8:1946]:443", "2606:2800:220:1:248:1893:25c8:1946")]
    [InlineData("93.184.216.34", "93.184.216.34")]
    public void ExtractAddressReadsTheAddressOfAnEndpoint(string endpoint, string expected)
    {
        Assert.Equal(expected, NetworkEndpoint.ExtractAddress(endpoint));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-address")]
    [InlineData("host:not-an-address")]
    public void ExtractAddressRejectsInvalidEndpoints(string? endpoint)
    {
        Assert.Null(NetworkEndpoint.ExtractAddress(endpoint));
    }

    [Theory]
    [InlineData("2606:4700::6810:84e5", "[2606:4700::6810:84e5]:443")]
    [InlineData("1.2.3.4", "1.2.3.4:443")]
    public void AJoinedEndpointReadsBackToItsAddress(string address, string joined)
    {
        Assert.Equal(joined, NetworkEndpoint.Join(address, 443));
        Assert.Equal(address, NetworkEndpoint.ExtractAddress(joined));
    }
}
