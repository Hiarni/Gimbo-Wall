using GimboWall.Service.Wfp;

namespace GimboWall.Tests;

/// <summary>
/// While the protection starts, removes of rules that are not in the firewall are skipped. A wrong "not there"
/// would leave a stale rule behind or add a second rule of the same name, so only a sure miss may skip.
/// </summary>
public class KnownRuleNamesTests
{
    [Fact]
    public void OnlyASureMissSkipsTheRemove()
    {
        try
        {
            RealFirewall.SetKnownRuleNames(null);
            Assert.True(RealFirewall.MayExist("GimboWall-Allow-a", forget: true)); // no snapshot: always remove

            RealFirewall.SetKnownRuleNames(new[] { "GimboWall-Allow-a" });
            Assert.True(RealFirewall.MayExist("gimbowall-allow-A", forget: false)); // firewall names ignore case
            Assert.False(RealFirewall.MayExist("GimboWall-Block-a", forget: true));
            Assert.True(RealFirewall.MayExist("GimboWall-Allow-a", forget: true));
            Assert.False(RealFirewall.MayExist("GimboWall-Allow-a", forget: true)); // removed once, gone

            RealFirewall.Remember("GimboWall-Allow-a"); // added again during the same start
            Assert.True(RealFirewall.MayExist("GimboWall-Allow-a", forget: false));
        }
        finally { RealFirewall.SetKnownRuleNames(null); }
    }
}
