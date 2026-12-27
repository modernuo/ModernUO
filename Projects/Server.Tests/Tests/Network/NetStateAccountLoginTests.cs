using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

[Collection("Sequential Server Tests")]
public class NetStateAccountLoginTests : IDisposable
{
    private static readonly FieldInfo _addressField =
        typeof(NetState).GetField("<Address>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly DateTime _previousNow = Core._now;
    private readonly List<(NetState ns, Socket client)> _connections = [];
    private readonly MockAccount _account = new();

    public void Dispose()
    {
        Core._now = _previousNow;

        for (var i = 0; i < _connections.Count; i++)
        {
            _connections[i].ns.Mobile = null;
            _connections[i].ns.Dispose();
            _connections[i].client.Close();
        }
    }

    private NetState Connect(string address = "192.0.2.1")
    {
        var ns = PacketTestUtilities.CreateTestNetState(out var client);
        _addressField.SetValue(ns, IPAddress.Parse(address));
        _connections.Add((ns, client));
        return ns;
    }

    [Fact]
    public void NewerLogin_ReplacesTheOneOutsideTheWorld()
    {
        var older = Connect();
        var other = Connect();
        var newer = Connect();
        older.Account = _account;
        other.Account = new MockAccount();

        newer.Account = _account;

        Assert.False(older.Running);
        Assert.True(other.Running);
        Assert.True(newer.Running);
    }

    [Fact]
    public void NewerLogin_StillReplacesAfterTheOlderIsDisposed()
    {
        var first = Connect();
        var second = Connect();
        var third = Connect();
        first.Account = _account;
        second.Account = _account;
        first.Dispose();

        third.Account = _account;

        Assert.False(second.Running);
        Assert.True(third.Running);
    }

    [Fact]
    public void NewerLogin_LeavesAPlayerInTheWorldAlone()
    {
        var player = Connect();
        var newer = Connect();
        player.Account = _account;
        player.Mobile = new Mobile((Serial)0x1);

        newer.Account = _account;

        Assert.True(player.Running);
        Assert.True(newer.Running);
    }

    [Fact]
    public void PasswordChecks_FromNewAddressesAreLimitedPerAccount()
    {
        var first = Connect("192.0.2.1");
        var second = Connect("192.0.2.2");
        var third = Connect("192.0.2.3");
        Assert.True(first.TryReservePasswordCheck(_account, false));
        Assert.True(second.TryReservePasswordCheck(_account, false));

        Assert.False(third.TryReservePasswordCheck(_account, false));
        Assert.True(third.TryReservePasswordCheck(new MockAccount(), false));
    }

    [Fact]
    public void PasswordChecks_KnownAddressGetsInDuringAFlood()
    {
        Assert.True(Connect("192.0.2.1").TryReservePasswordCheck(_account, false));
        Assert.True(Connect("192.0.2.2").TryReservePasswordCheck(_account, false));

        Assert.True(Connect("192.0.2.3").TryReservePasswordCheck(_account, true));
        Assert.False(Connect("192.0.2.3").TryReservePasswordCheck(_account, true));
        Assert.True(Connect("192.0.2.4").TryReservePasswordCheck(_account, true));
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("rejected")]
    [InlineData("disconnected")]
    [InlineData("disposed")]
    public void PasswordChecks_GiveTheirPlaceBack(string ending)
    {
        var waiting = Connect();
        Assert.True(waiting.TryReservePasswordCheck(_account, false));
        var next = Connect();
        Assert.False(next.TryReservePasswordCheck(_account, false));

        switch (ending)
        {
            case "accepted":
                {
                    waiting.Account = _account;
                    break;
                }
            case "rejected":
                {
                    waiting.Account = null;
                    break;
                }
            case "disconnected":
                {
                    waiting.Disconnect("test");
                    break;
                }
            case "disposed":
                {
                    waiting.Dispose();
                    break;
                }
        }

        Assert.True(next.TryReservePasswordCheck(_account, false));
    }
}
