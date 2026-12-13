using System.Collections.Generic;
using System.Net;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

/// <summary>
/// The ping echo answers only addresses that just received the server list. Answering anyone else
/// would let a forged source aim replies at a victim or loop them against another echo service.
/// </summary>
[Collection("Sequential Server Tests")]
public class PingServerAuthorizationTests
{
    private const long Now = 1_000_000;
    private static readonly IPAddress Player = IPAddress.Parse("203.0.113.7");

    private static bool Reply(IPEndPoint remote, int length = 4, long now = Now) =>
        PingServer.ShouldReply(remote.Address.ToUInt128(), remote.Port, length, now, new Dictionary<System.UInt128, int>());

    [Fact]
    public void AddressThatHasNotLoggedInGetsNoReply()
    {
        PingServer.ClearAuthorized();

        Assert.False(Reply(new IPEndPoint(Player, 50000)));
    }

    [Fact]
    public void AddressThatLoggedInGetsAReply()
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();

        Assert.True(Reply(new IPEndPoint(Player, 50000)));
    }

    [Fact]
    public void LoginMatchesTheSameAddressMappedToIPv6()
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();

        Assert.True(Reply(new IPEndPoint(Player.MapToIPv6(), 50000)));
    }

    [Fact]
    public void LoginExpiresAfterTheWindow()
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();

        Assert.False(Reply(new IPEndPoint(Player, 50000), now: Now + PingServer.LoginWindowMs));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PingServer.MaxPayloadLength + 1)]
    public void EmptyOrOversizedDatagramGetsNoReply(int length)
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();

        Assert.False(Reply(new IPEndPoint(Player, 50000), length));
    }

    [Theory]
    [InlineData(7)]    // echo
    [InlineData(19)]   // chargen
    [InlineData(1023)]
    public void ServicePortGetsNoReply(int port)
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();

        Assert.False(Reply(new IPEndPoint(Player, port)));
    }

    [Fact]
    public void RepliesPerAddressAreCappedWithinAWindow()
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Publish();
        var replies = new Dictionary<System.UInt128, int>();
        var remote = new IPEndPoint(Player, 50000);
        var key = remote.Address.ToUInt128();

        for (var i = 0; i < PingServer.MaxRepliesPerSecond; i++)
        {
            Assert.True(PingServer.ShouldReply(key, remote.Port, 4, Now, replies));
        }

        Assert.False(PingServer.ShouldReply(key, remote.Port, 4, Now, replies));
    }

    [Fact]
    public void PruneDropsOnlyExpiredLogins()
    {
        PingServer.ClearAuthorized();
        PingServer.Authorize(Player, Now);
        PingServer.Authorize(IPAddress.Parse("198.51.100.9"), Now + 1000);

        PingServer.PruneExpired(Now + PingServer.LoginWindowMs);

        Assert.Equal(1, PingServer.AuthorizedCount);
    }
}
