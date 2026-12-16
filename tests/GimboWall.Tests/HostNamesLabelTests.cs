using GimboWall.UI.Services;
using Xunit;

namespace GimboWall.Tests;

public class HostNamesLabelTests
{
    [Fact]
    public void NameAndAddressAreShownTogether() =>
        Assert.Equal("one.one.one.one (1.1.1.1)", HostNames.Label("one.one.one.one", "1.1.1.1"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.1.1.1")]
    public void WithoutAUsefulNameOnlyTheAddressIsShown(string? name) =>
        Assert.Equal("1.1.1.1", HostNames.Label(name, "1.1.1.1"));
}
