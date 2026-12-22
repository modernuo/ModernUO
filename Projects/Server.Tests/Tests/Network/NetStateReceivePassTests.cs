using System.Threading;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateReceivePassTests
{
    [Fact]
    public void Slice_HandlesAPacketThatArrivedBehindACompletedReceive()
    {
        using var ping = NetTestHelpers.RegisterPing();
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        try
        {
            ns._protocolState = NetState.ProtocolState.GameServer_LoggedIn;
            client.NoDelay = true;

            // Arms the receive
            client.Send(new byte[] { NetTestHelpers.PingPacketId, 0x01 });
            NetTestHelpers.SliceUntil(() => NetTestHelpers.LastPing == 0x01);

            // The first completes the armed receive; the second waits in the socket for the next one
            client.Send(new byte[] { NetTestHelpers.PingPacketId, 0x02 });
            Thread.Sleep(50);
            client.Send(new byte[] { NetTestHelpers.PingPacketId, 0x03 });
            Thread.Sleep(50);

            NetState.Slice();
            Assert.Equal(0x03, NetTestHelpers.LastPing);
        }
        finally
        {
            ns.Dispose();
            client.Close();
        }
    }
}
