using System.Net;
using GimboWall.UI.Services;

namespace GimboWall.Tests;

public class MonitorFixes201Tests
{
    [Fact]
    public void OnlyTheRealNcsiTextCountsAsOnline()
    {
        Assert.True(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.OK, "Microsoft Connect Test", "Microsoft Connect Test"));
        Assert.True(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.OK, "Microsoft Connect Test\r\n", "Microsoft Connect Test"));
        // A captive portal answers 200 with its own login page.
        Assert.False(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.OK, "<html>Hotel Wi-Fi login</html>", "Microsoft Connect Test"));
        Assert.False(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.Found, "Microsoft Connect Test", "Microsoft Connect Test"));
    }

    [Fact]
    public void A204EndpointMustAnswerExactly204()
    {
        Assert.True(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.NoContent, "", null));
        Assert.False(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.OK, "", null));
        Assert.False(ConnectivityService.IsGenuineProbeAnswer(HttpStatusCode.OK, "<html>login</html>", null));
    }
}
