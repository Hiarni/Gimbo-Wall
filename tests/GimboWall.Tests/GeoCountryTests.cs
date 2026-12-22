using System.Net;
using GimboWall.Common.Geo;
using Xunit;

namespace GimboWall.Tests;

public sealed class GeoCountryTests
{
    [Fact]
    public void Lookup_WellKnownAnycast_ReturnsExpectedCountry()
    {
        var resGoogle = GeoCountry.Lookup("8.8.8.8");
        Assert.True(resGoogle.HasCountry);
        Assert.Equal("US", resGoogle.Iso2);

        var resCloudflare = GeoCountry.Lookup("1.1.1.1:443");
        Assert.True(resCloudflare.HasCountry);
        Assert.Equal("US", resCloudflare.Iso2);

        var resQuad9 = GeoCountry.Lookup("9.9.9.9:53");
        Assert.True(resQuad9.HasCountry);
        Assert.Equal("US", resQuad9.Iso2);
    }

    [Fact]
    public void Lookup_LocalAndPrivateIPs_ReturnsLocal()
    {
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("127.0.0.1").Kind);
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("192.168.1.1").Kind);
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("10.0.0.5:8080").Kind);
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("172.16.0.1").Kind);
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("0.0.0.0").Kind);
        Assert.Equal(GeoKind.Local, GeoCountry.Lookup("::1").Kind);
    }

    // Unsorted, with a gap between .127 and .200, an unusable country and a broken line; whole numbers like the real list.
    private const string V4Csv = "16909256,16909311,\"de\"\n16909056,16909183,AT\n# comment\n16909312,16909567,ZZ\nbroken,1,US\n";

    [Theory]
    [InlineData("1.2.2.255", null)]
    [InlineData("1.2.3.0", "AT")]
    [InlineData("1.2.3.127", "AT")]
    [InlineData("1.2.3.128", null)]
    [InlineData("1.2.3.200", "DE")]
    [InlineData("1.2.3.255", "DE")]
    [InlineData("1.2.4.1", null)]
    [InlineData("255.255.255.254", null)]
    public void AnIPv4AddressIsFoundUpToTheEdgesOfItsRange(string address, string? expected) =>
        Assert.Equal(expected, GeoCountry.FindV4(GeoCountry.ParseV4(V4Csv), IPAddress.Parse(address)).Iso2);

    [Theory]
    [InlineData("2001:db7:ffff:ffff:ffff:ffff:ffff:ffff", null)]
    [InlineData("2001:db8::", "AT")]
    [InlineData("2001:db8::ffff", "AT")]
    [InlineData("2001:db8::1:0", null)]
    [InlineData("ffff::1", null)]
    public void AnIPv6AddressIsFoundUpToTheEdgesOfItsRange(string address, string? expected)
    {
        var start = System.Buffers.Binary.BinaryPrimitives.ReadUInt128BigEndian(IPAddress.Parse("2001:db8::").GetAddressBytes());
        Assert.Equal(expected, GeoCountry.FindV6(GeoCountry.ParseV6($"{start},{start + 0xFFFF},AT\n"), IPAddress.Parse(address)).Iso2);
    }

    [Fact]
    public void AnEmptyTableFindsNothing()
    {
        Assert.Equal(GeoKind.Unknown, GeoCountry.FindV4([], IPAddress.Parse("1.2.3.4")).Kind);
        Assert.Equal(GeoKind.Unknown, GeoCountry.FindV6([], IPAddress.Parse("2001:db8::1")).Kind);
    }

    /// <summary>A list cut off on the disk must be downloaded again, not used in part.</summary>
    [Fact]
    public void ASavedListIsReadBackAndACutOneIsRefused()
    {
        var dir = Directory.CreateTempSubdirectory("GimboWall-geo-").FullName;
        try
        {
            string p4 = Path.Combine(dir, "v4.bin"), p6 = Path.Combine(dir, "v6.bin");
            var v4 = GeoCountry.ParseV4(V4Csv);
            var v6 = GeoCountry.ParseV6("5,9,AT\n20,340282366920938463463374607431768211455,DE\n");
            GeoCountry.WriteV4(p4, v4);
            GeoCountry.WriteV6(p6, v6);
            Assert.True(GeoCountry.TryLoadV4(p4, out var read4));
            Assert.True(GeoCountry.TryLoadV6(p6, out var read6));
            Assert.Equal(v4, read4);
            Assert.Equal(v6, read6);

            foreach (var path in new[] { p4, p6 }) File.WriteAllBytes(path, File.ReadAllBytes(path)[..^1]);
            Assert.False(GeoCountry.TryLoadV4(p4, out read4));
            Assert.False(GeoCountry.TryLoadV6(p6, out read6));
            Assert.Empty(read4);
            Assert.Empty(read6);
            Assert.False(GeoCountry.TryLoadV4(p6, out _)); // the other list's file
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Lookup_InvalidOrEmpty_ReturnsUnknown()
    {
        Assert.Equal(GeoKind.Unknown, GeoCountry.Lookup("").Kind);
        Assert.Equal(GeoKind.Unknown, GeoCountry.Lookup(null).Kind);
        Assert.Equal(GeoKind.Unknown, GeoCountry.Lookup("invalid_ip").Kind);
    }
}

