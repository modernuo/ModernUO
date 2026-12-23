using System;
using System.Collections.Generic;
using System.Net.Sockets;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateConnectionLimitTests : IDisposable
{
    private readonly int _previousLimit = NetState._maxUnauthenticatedConnections;
    private readonly DateTime _previousNow = Core._now;
    private readonly List<(NetState ns, Socket client)> _connections = [];
    private readonly int _baseline;

    public NetStateConnectionLimitTests()
    {
        // Earlier tests can leave connections behind, which would be dropped before the ones made here
        NetState._maxUnauthenticatedConnections = 1;
        Advance(NetState.MinimumLoginTime);
        while (NetState.UnauthenticatedCount > 0 && NetState.TryMakeRoomForConnection())
        {
        }

        NetState._maxUnauthenticatedConnections = 0;
        NetState.Slice();
        _baseline = NetState.UnauthenticatedCount;
    }

    public void Dispose()
    {
        NetState._maxUnauthenticatedConnections = _previousLimit;
        Core._now = _previousNow;

        for (var i = 0; i < _connections.Count; i++)
        {
            _connections[i].ns.Dispose();
            _connections[i].client.Close();
        }
    }

    private NetState Connect()
    {
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        _connections.Add((ns, client));
        return ns;
    }

    private static void Advance(TimeSpan time) => Core._now = Core.Now + time;

    [Fact]
    public void Count_FollowsTheAccount()
    {
        var ns = Connect();
        Assert.Equal(_baseline + 1, NetState.UnauthenticatedCount);

        ns.Account = new MockAccount();
        Assert.Equal(_baseline, NetState.UnauthenticatedCount);

        ns.Account = null;
        Assert.Equal(_baseline + 1, NetState.UnauthenticatedCount);

        ns.Dispose();
        Assert.Equal(_baseline, NetState.UnauthenticatedCount);

        // A late login verdict clears the account of a connection that is already gone
        ns.Account = null;
        Assert.Equal(_baseline, NetState.UnauthenticatedCount);
    }

    [Fact]
    public void Full_RefusesWhileEveryoneIsNew()
    {
        var ns = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 1;

        Assert.False(NetState.TryMakeRoomForConnection());
        Assert.True(ns.Running);
    }

    [Fact]
    public void Full_DropsTheOldestThatHasNotLoggedIn()
    {
        var player = Connect();
        player.Account = new MockAccount();
        var oldest = Connect();
        var newer = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 2;
        Advance(NetState.MinimumLoginTime);

        Assert.True(NetState.TryMakeRoomForConnection());

        Assert.True(player.Running);
        Assert.False(oldest.Running);
        Assert.True(newer.Running);
        Assert.Equal(_baseline + 1, NetState.UnauthenticatedCount);
    }

    [Fact]
    public void Zero_TurnsTheLimitOff()
    {
        Connect();
        NetState._maxUnauthenticatedConnections = 0;

        Assert.True(NetState.TryMakeRoomForConnection());
    }

    [Fact]
    public void Full_NeverDropsOneWaitingForItsPasswordCheck()
    {
        var waiting = Connect();
        waiting.SentFirstPacket = true;
        var idle = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 2;
        Advance(NetState.MinimumLoginTime);

        Assert.True(NetState.TryMakeRoomForConnection());
        Assert.True(waiting.Running);
        Assert.False(idle.Running);

        NetState._maxUnauthenticatedConnections = _baseline + 1;
        Assert.False(NetState.TryMakeRoomForConnection());
        Assert.True(waiting.Running);
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(1, 64)]
    [InlineData(50000, 16000)]
    public void CoerceSetting_StaysInRange(int configured, int expected)
    {
        Assert.Equal(
            expected,
            NetState.CoerceSetting("test", configured, NetState.MinMaxConnections, NetState.MaxMaxConnections)
        );
    }

    [Theory]
    [InlineData(64, 128)]
    [InlineData(5000, 16384)]
    [InlineData(8192, 16384)]
    [InlineData(16000, 32768)]
    public void RingQueueSize_IsAPowerOfTwo(int maxConnections, int expected) =>
        Assert.Equal(expected, NetState.GetRingQueueSize(maxConnections));
}
