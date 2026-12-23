using System;
using System.Buffers;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public unsafe class NetStateConnectionLimitTests : IDisposable
{
    private static readonly IPAddress _address = IPAddress.Parse("192.0.2.1");

    private readonly delegate*<IPAddress, bool> _previousCanExceed = NetState.CanExceedLoginLimit;
    private readonly int _previousMaximum = NetState.MaxConnections;
    private readonly int _previousLimit = NetState._maxUnauthenticatedConnections;
    private readonly long _previousTickCount = Core._tickCount;
    private readonly long _previousSocketsReadAt = NetState._socketsReadAt;
    private readonly List<(NetState ns, Socket client)> _connections = [];
    private readonly int _baseline;

    public NetStateConnectionLimitTests()
    {
        // Earlier tests can leave connections behind, which would be dropped before the ones made here
        NetState._maxUnauthenticatedConnections = 1;
        Advance(NetState.MinimumLoginTime);
        while (NetState.UnauthenticatedCount > 0 && NetState.TryMakeRoomForConnection(_address))
        {
        }

        NetState._maxUnauthenticatedConnections = 0;
        NetState.CanExceedLoginLimit = null;
        NetState.Slice();
        _baseline = NetState.UnauthenticatedCount;
    }

    public void Dispose()
    {
        NetState._maxUnauthenticatedConnections = _previousLimit;
        NetState.MaxConnections = _previousMaximum;
        NetState.CanExceedLoginLimit = _previousCanExceed;
        Core._tickCount = _previousTickCount;
        NetState._socketsReadAt = _previousSocketsReadAt;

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

    private static bool IsTestAddress(IPAddress address) => address.Equals(_address);

    // Makes every connection older, since they are stamped with the real time
    private static void Advance(long milliseconds)
    {
        foreach (var ns in NetState.Instances)
        {
            ns._connectedAt -= milliseconds;
            ns._closingSince -= milliseconds;
        }

        NextPass();
        NetState._socketsReadAt = Core._tickCount;
    }

    private static void NextPass() => Core._tickCount = Core.GetTimestamp();

    // As the login packet does in game content
    private static void OnLogin(NetState ns, SpanReader reader) => ns.SentFirstPacket = true;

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

        Assert.False(NetState.TryMakeRoomForConnection(_address));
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

        Assert.True(NetState.TryMakeRoomForConnection(_address));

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

        Assert.True(NetState.TryMakeRoomForConnection(_address));
    }

    [Fact]
    public void Full_NeverDropsOneWaitingForItsPasswordCheck()
    {
        var waiting = Connect();
        waiting.SentFirstPacket = true;
        var idle = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 2;
        Advance(NetState.MinimumLoginTime);

        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.True(waiting.Running);
        Assert.False(idle.Running);

        NetState._maxUnauthenticatedConnections = _baseline + 1;
        Assert.False(NetState.TryMakeRoomForConnection(_address));
        Assert.True(waiting.Running);
    }

    [Fact]
    public void Full_DropsARejectedLoginBeforeAnIdleConnection()
    {
        var idle = Connect();
        var rejected = Connect();
        rejected.SentFirstPacket = true;
        var newer = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 3;
        Advance(NetState.MinimumLoginTime);
        rejected.Disconnect("rejected");

        // Too soon: its rejection may not have been sent yet
        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.True(rejected.Running);
        Assert.False(idle.Running);

        NetState._maxUnauthenticatedConnections = _baseline + 2;
        Advance(NetState.MinimumLoginTime);
        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.False(rejected.Running);
        Assert.True(newer.Running);
    }

    [Fact]
    public void Full_LetsInAnAddressThatCanExceedTheLimit()
    {
        Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 1;
        NetState.CanExceedLoginLimit = &IsTestAddress;

        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.False(NetState.TryMakeRoomForConnection(IPAddress.Parse("192.0.2.2")));
    }

    [Fact]
    public void ServerNearlyFull_DropsAnIdleConnectionButNeverAPlayer()
    {
        var player = Connect();
        player.Account = new MockAccount();
        var idle = Connect();

        while (NetState.Instances.Count < 16)
        {
            Connect().Account = new MockAccount();
        }

        Advance(NetState.MinimumLoginTime);

        // Reserve reached, slots still free
        NetState.MaxConnections = NetState.Instances.Count + 1;
        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.False(idle.Running);

        // Nothing left to drop: the free slot is used, then the server is full
        Assert.True(NetState.TryMakeRoomForConnection(_address));
        NetState.MaxConnections = NetState.Instances.Count;
        Assert.False(NetState.TryMakeRoomForConnection(_address));
        Assert.True(player.Running);
    }

    [Fact]
    public void LoginDeadline_ClosesASilentConnection()
    {
        var ns = Connect();

        Advance(NetState.ConnectingSocketIdleLimit - 1000);
        NetState.Slice();
        Assert.NotNull(ns._disconnectReason);

        // The sweep closes without a reason
        Advance(1000);
        NetState.Slice();
        Assert.Null(ns._disconnectReason);
    }

    [Fact]
    public void LoginDeadline_ReadsALoginThatWaitedOutAStall()
    {
        var previous = IncomingPackets.GetHandler(0x80);
        IncomingPackets.Register(0x80, 62, false, &OnLogin);

        try
        {
            var ns = Connect();
            var login = new byte[4 + 62];
            login[0] = 1; // Seed
            login[4] = 0x80;
            _connections[^1].client.Send(login);
            System.Threading.Thread.Sleep(50);

            Advance(NetState.ConnectingSocketIdleLimit + 1000);
            NetState.Slice();

            Assert.True(ns.SentFirstPacket);
            Assert.NotNull(ns._disconnectReason);
        }
        finally
        {
            IncomingPackets.Handlers[0x80] = previous;
        }
    }

    [Fact]
    public void LoginDeadline_StartsWhenAcceptedNotWhenThePassBegan()
    {
        // The stall came before the sockets were read in this pass
        Core._tickCount = Core.GetTimestamp() - NetState.ConnectingSocketIdleLimit - 1000;
        var ns = Connect();

        NextPass();
        NetState.Slice();
        Assert.NotNull(ns._disconnectReason);
    }

    [Fact]
    public void Full_DoesNotCountAStallAsLoginTime()
    {
        var ns = Connect();
        NetState._maxUnauthenticatedConnections = _baseline + 1;
        var read = NetState._socketsReadAt;
        Advance(NetState.MinimumLoginTime);

        // The pass after a stall has not read what the connection sent yet
        NetState._socketsReadAt = read - NetState.MinimumLoginTime;
        Assert.False(NetState.TryMakeRoomForConnection(_address));
        Assert.True(ns.Running);

        NetState._socketsReadAt = Core._tickCount;
        Assert.True(NetState.TryMakeRoomForConnection(_address));
        Assert.False(ns.Running);
    }

    [Fact]
    public void CheckAlive_KeepsAConnectionWaitingForItsPasswordCheck()
    {
        var waiting = Connect();
        waiting.SentFirstPacket = true;
        var silent = Connect();
        NextPass();
        var late = Core.TickCount + 31000;

        waiting.CheckAlive(late);
        silent.CheckAlive(late);
        Assert.Empty(waiting._disconnectReason);
        Assert.NotEmpty(silent._disconnectReason);

        Advance(NetState.LoginResultTimeout);
        waiting.CheckAlive(late);
        Assert.NotEmpty(waiting._disconnectReason);
    }

    [Theory]
    [InlineData(64, 32)]
    [InlineData(1000, 500)]
    [InlineData(2000, 512)]
    [InlineData(8192, 2048)]
    public void DefaultLimit_FollowsMaxConnections(int maxConnections, int expected) =>
        Assert.Equal(expected, NetState.GetDefaultMaxUnauthenticatedConnections(maxConnections));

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
