using System;
using System.Net.Sockets;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public unsafe class NetStatePacketThrottleTests : IDisposable
{
    private readonly long _previousTickCount = Core._tickCount;
    private readonly long _previousSocketsReadAt = NetState._socketsReadAt;
    private readonly long _previousTimeout = NetState._throttleTimeout;
    private readonly NetTestHelpers.HandlerRegistration _ping = NetTestHelpers.RegisterPing();
    private readonly int _slot = NetState.ReserveThrottleSlot();
    private readonly NetState _ns;
    private readonly Socket _client;

    // Packets the throttle lets through before it holds the rest
    private static int _allowed;

    public NetStatePacketThrottleTests()
    {
        _ns = PacketTestUtilities.CreateTestNetState(out _client);
        _ns.Account = new MockAccount();
        _ns._protocolState = NetState.ProtocolState.GameServer_LoggedIn;

        NetState._throttleTimeout = 3000;
        _allowed = 0;
        IncomingPackets.RegisterThrottler(NetTestHelpers.PingPacketId, &HoldUnlessAllowed);
    }

    public void Dispose()
    {
        _ping.Dispose();
        _ns.Dispose();
        _client.Close();
        NetState._throttleTimeout = _previousTimeout;
        NetState._socketsReadAt = _previousSocketsReadAt;
        Core._tickCount = _previousTickCount;
    }

    private static bool HoldUnlessAllowed(int packetId, NetState ns) => _allowed-- <= 0;

    private void SendPingsUntilThrottled(int count)
    {
        var pings = new byte[count * 2];
        for (var i = 0; i < pings.Length; i += 2)
        {
            pings[i] = NetTestHelpers.PingPacketId;
        }

        _client.Send(pings);
        NetTestHelpers.SliceUntil(() => _ns._isThrottled && _ns._socket.RecvBuffer.ReadableBytes == pings.Length);
    }

    private static void Pass(long milliseconds, int allowed = 0)
    {
        _allowed = allowed;
        Core._tickCount += milliseconds;
        NetState.Slice();
    }

    [Fact]
    public void Throttled_ForTheTimeout_Disconnects()
    {
        SendPingsUntilThrottled(1);

        Pass(1000);
        Pass(1000);
        Pass(999);
        Assert.Equal("", _ns._disconnectReason);

        Pass(1);
        Assert.Contains("Throttled", _ns._disconnectReason);
    }

    [Fact]
    public void Throttled_LettingSomeThrough_StillDisconnects()
    {
        SendPingsUntilThrottled(10);

        Pass(1000, 1);
        Pass(1000, 1);
        Assert.Equal("", _ns._disconnectReason);

        Pass(1000, 1);
        Assert.Contains("Throttled", _ns._disconnectReason);
        Assert.Equal(14, _ns._socket.RecvBuffer.ReadableBytes);
    }

    [Fact]
    public void Throttled_CatchingUp_StartsOver()
    {
        SendPingsUntilThrottled(2);
        Pass(1000);
        Pass(1000);

        Pass(500, 2);
        Assert.False(_ns._isThrottled);

        SendPingsUntilThrottled(1);
        Pass(1000);
        Pass(1000);
        Assert.Equal("", _ns._disconnectReason);
    }

    [Fact]
    public void Throttled_DuringAStall_CountsASecondAtMost()
    {
        SendPingsUntilThrottled(1);

        Pass(20000);
        Pass(1);
        Assert.Equal("", _ns._disconnectReason);
    }

    [Fact]
    public void Throttled_LetsTheLoopSleep()
    {
        SendPingsUntilThrottled(1);

        Assert.True(NetState.IsIdle);
    }

    [Fact]
    public void Throttled_TimeoutOff_NeverDisconnects()
    {
        NetState._throttleTimeout = 0;
        SendPingsUntilThrottled(1);

        for (var i = 0; i < 10; i++)
        {
            Pass(1000);
        }

        Assert.Equal("", _ns._disconnectReason);
        Assert.True(_ns._isThrottled);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    [InlineData(long.MaxValue - 10)] // wraps during the test
    [InlineData(long.MinValue)]
    public void TryTakePacket_NoBurst_AllowsOnePerDelay(long start)
    {
        Core._tickCount = start;
        Assert.True(_ns.TryTakePacket(_slot, 25));
        Assert.False(_ns.TryTakePacket(_slot, 25));

        Core._tickCount = unchecked(start + 24);
        Assert.False(_ns.TryTakePacket(_slot, 25));

        Core._tickCount = unchecked(start + 25);
        Assert.True(_ns.TryTakePacket(_slot, 25));
        Assert.False(_ns.TryTakePacket(_slot, 25));
    }

    [Fact]
    public void TryTakePacket_Burst_RefillsOnePerDelayUpToTheBurst()
    {
        Core._tickCount = 1000;
        AssertAllows(3);

        Core._tickCount += 100;
        AssertAllows(1);

        Core._tickCount += 250;
        AssertAllows(2);

        // Idle time does not build up more than the burst
        Core._tickCount += 100000;
        AssertAllows(3);

        void AssertAllows(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Assert.True(_ns.TryTakePacket(_slot, 100, 3));
            }

            Assert.False(_ns.TryTakePacket(_slot, 100, 3));
        }
    }

    [Fact]
    public void TryTakePacket_LimitLowered_DoesNotWaitOutTheOldLimit()
    {
        Core._tickCount = 1000;
        Assert.True(_ns.TryTakePacket(_slot, 5000));

        Assert.True(_ns.TryTakePacket(_slot, 25));
        Assert.False(_ns.TryTakePacket(_slot, 25));
    }

    [Fact]
    public void TryTakePacket_SlotsAreIndependent()
    {
        Core._tickCount = 1000;
        Assert.True(_ns.TryTakePacket(_slot, 25));

        // Reserved after this connection already has throttle state
        var later = NetState.ReserveThrottleSlot();
        Assert.True(_ns.TryTakePacket(later, 25));
        Assert.False(_ns.TryTakePacket(_slot, 25));
    }
}
