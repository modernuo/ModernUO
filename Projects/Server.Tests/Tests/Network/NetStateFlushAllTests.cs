using System.Net.Sockets;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateFlushAllTests
{
    [Fact]
    public void FlushAll_SendsWithoutAnotherSlice()
    {
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        try
        {
            ns.Send([0x01, 0x02]);
            NetState.FlushAll();

            Assert.True(client.Poll(1_000_000, SelectMode.SelectRead), "nothing was sent");
            Assert.Equal(new byte[] { 0x01, 0x02 }, NetTestHelpers.ReadAll(client, 2));
        }
        finally
        {
            ns.Dispose();
            client.Close();
        }
    }
}
