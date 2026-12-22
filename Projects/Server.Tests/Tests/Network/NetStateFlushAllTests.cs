using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateFlushAllTests
{
    [Fact]
    public void FlushAll_PostsSendsWithoutAnotherSlice()
    {
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        try
        {
            ns.Send([0x01, 0x02]);
            NetState.FlushAll();

            Assert.Equal(0, ns._socket.SendBuffer.SendableBytes);
        }
        finally
        {
            ns.Dispose();
            client.Close();
        }
    }
}
