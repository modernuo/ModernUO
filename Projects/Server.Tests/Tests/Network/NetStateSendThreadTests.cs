using System;
using System.Reflection;
using System.Threading;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateSendThreadTests : IDisposable
{
    private static readonly PropertyInfo _threadProperty = typeof(Core).GetProperty(nameof(Core.Thread));

    private readonly Thread _previousThread = Core.Thread;
    private readonly EventLoopContext _previousContext = Core.LoopContext;

    public NetStateSendThreadTests()
    {
        _threadProperty.SetValue(null, Thread.CurrentThread);
        Core.LoopContext = new EventLoopContext();
    }

    public void Dispose()
    {
        _threadProperty.SetValue(null, _previousThread);
        Core.LoopContext = _previousContext;
    }

    [Fact]
    public void Send_FromAnotherThread_IsDeliveredByTheLoop_InOrder()
    {
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        try
        {
            var before = ns._socket.SendBuffer.ReadableBytes;
            var thread = new Thread(
                () =>
                {
                    // Reused, as a stack buffer would be
                    var packet = new byte[] { 0x01, 0x02 };
                    ns.Send(packet);
                    packet[1] = 0x03;
                    ns.Send(packet);
                }
            );
            thread.Start();
            thread.Join();

            Assert.Equal(before, ns._socket.SendBuffer.ReadableBytes);

            Core.LoopContext.ExecuteTasks();
            Assert.Equal(new byte[] { 0x01, 0x02, 0x01, 0x03 }, NetTestHelpers.ReadAll(client, 4));
        }
        finally
        {
            ns.Dispose();
            client.Close();
        }
    }
}
