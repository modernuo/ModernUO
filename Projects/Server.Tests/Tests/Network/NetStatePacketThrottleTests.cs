using System;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStatePacketThrottleTests : IDisposable
{
    private readonly long _previousTickCount = Core._tickCount;
    private readonly NetState _ns = PacketTestUtilities.CreateTestNetState();
    private readonly int _slot = NetState.ReserveThrottleSlot();

    public void Dispose()
    {
        Core._tickCount = _previousTickCount;
        _ns.Dispose();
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
