using Server.Logging;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateLoggingTests
{
    private int _evaluated;

    private int Evaluate() => ++_evaluated;

    // The holes of a disabled level must not run: that is what makes LogDebug free in release builds
    [Fact]
    public void HolesAreEvaluatedOnlyWhenTheLevelIsEnabled()
    {
        var ns = PacketTestUtilities.CreateTestNetState();
        var debugEnabled = LogFactory.GetLogger(typeof(NetState)).IsEnabled(LogLevel.Debug);

        ns.LogDebug($"value {Evaluate()}");
        Assert.Equal(debugEnabled ? 1 : 0, _evaluated);

        _evaluated = 0;
        ns.LogInfo($"value {Evaluate()}");
        Assert.Equal(1, _evaluated);
    }
}
