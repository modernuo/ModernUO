using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Server.Network;
using Xunit;

namespace Server.Tests.Network;

public class PingServerTests
{
    [SkippableTheory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public async Task ListenerReceivesOnItsFamily(string address)
    {
        var ip = IPAddress.Parse(address);
        Skip.If(ip.AddressFamily == AddressFamily.InterNetworkV6 && !Socket.OSSupportsIPv6, "IPv6 unavailable");

        using var listener = PingServer.CreateListener(new IPEndPoint(ip, 0));
        Assert.NotNull(listener);
        var port = ((IPEndPoint)listener.LocalEndPoint!).Port;

        using var sender = new Socket(ip.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        sender.Bind(new IPEndPoint(ip, 0));
        byte[] payload = [1, 2, 3, 4];
        await sender.SendToAsync(payload, SocketFlags.None, new IPEndPoint(ip, port));

        var buffer = new byte[64];
        var remote = new SocketAddress(listener.AddressFamily);
        var length = await listener.ReceiveFromAsync(buffer, SocketFlags.None, remote).AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(payload, buffer[..length]);
        Assert.Equal(((IPEndPoint)sender.LocalEndPoint!).Port, PingServer.GetPort(remote));
    }

    /// <summary>
    /// The receive loop keys senders straight from the native socket address, so the key must match
    /// what <see cref="IPAddressUtility.ToUInt128"/> gives the gateway for the same address.
    /// </summary>
    [Theory]
    [InlineData("203.0.113.7")]
    [InlineData("::ffff:203.0.113.7")]
    [InlineData("2001:db8::1234:5678")]
    public void SocketAddressKeyMatchesGatewayKey(string address)
    {
        var ip = IPAddress.Parse(address);
        var socketAddress = new IPEndPoint(ip, 50123).Serialize();

        Assert.Equal(ip.ToUInt128(), PingServer.GetKey(socketAddress));
        Assert.Equal(50123, PingServer.GetPort(socketAddress));
    }
}
