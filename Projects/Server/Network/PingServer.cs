/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PingServer.cs                                                   *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using Server.Logging;

namespace Server.Network;

public static class PingServer
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(PingServer));

    public static int MaxQueued { get; set; }

    public static UdpClient[] Listeners { get; private set; }

    public static bool Enabled { get; private set; }

    public static int Port { get; private set; }

    // The client pings the shards on its server list right after the gateway sends it, so only an
    // address that just logged in gets a reply. Anything else would make the echo a reflector: a forged
    // source aims replies at a victim, or at another echo service so the two bounce a packet forever.
    internal const long LoginWindowMs = 10 * 60 * 1000;

    // Pings are tiny; replying to anything larger only lends bandwidth to a forged source.
    internal const int MaxPayloadLength = 256;

    // Caps what a forged source can aim at a logged-in player.
    internal const int MaxRepliesPerSecond = 4;

    private static readonly Dictionary<UInt128, long> _empty = [];

    // The loop owns _logins and publishes a copy to the ping threads through one volatile reference.
    // A published dictionary is never written again, so concurrent reads of it are safe.
    private static readonly Dictionary<UInt128, long> _logins = [];
    private static volatile Dictionary<UInt128, long> _authorized = _empty;
    private static bool _publishQueued;
    private static Timer _pruneTimer;

    public static void Configure()
    {
        Enabled = ServerConfiguration.GetOrUpdateSetting("pingServer.enabled", true);
        Port = ServerConfiguration.GetSetting("pingServer.port", 12000);
        MaxQueued = ServerConfiguration.GetSetting("pingServer.maxConnections", 2048);
    }

    public static void Start()
    {
        if (!Enabled)
        {
            return;
        }

        _pruneTimer = Timer.DelayCall(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1), PruneExpired);

        HashSet<IPEndPoint> listeningAddresses = [];
        List<UdpClient> listeners = [];

        foreach (var serverIpep in ServerConfiguration.Listeners)
        {
            var ipep = new IPEndPoint(serverIpep.Address, Port);

            var listener = CreateListener(ipep);
            if (listener == null)
            {
                continue;
            }

            if (ipep.Address.Equals(IPAddress.Any) || ipep.Address.Equals(IPAddress.IPv6Any))
            {
                listeningAddresses.UnionWith(NetState.GetListeningAddresses(ipep));
            }
            else
            {
                listeningAddresses.Add(ipep);
            }

            listeners.Add(listener);

            // Start on the pool, not the loop: under a ping flood every receive completes synchronously,
            // and the loop would never get the thread back.
            ThreadPool.UnsafeQueueUserWorkItem(BeginAcceptingUdpRequest, listener);
        }

        foreach (var ipep in listeningAddresses)
        {
            logger.Information("Listening: {Address}:{Port} (Pings)", ipep.Address, ipep.Port);
        }

        Listeners = listeners.ToArray();
    }

    public static UdpClient CreateListener(IPEndPoint ipep)
    {
        var listener = new Socket(ipep.AddressFamily, SocketType.Dgram, ProtocolType.Udp)
        {
            ExclusiveAddressUse = false
        };

        try
        {
            listener.Bind(ipep);

            // A UdpClient fails every ReceiveAsync on a socket of another family than its own, so
            // build it for this one and replace the socket its constructor opened.
            var client = new UdpClient(ipep.AddressFamily);
            client.Client.Dispose();
            client.Client = listener;
            return client;
        }
        catch (SocketException se)
        {
            // WSAEADDRINUSE
            if (se.ErrorCode == 10048)
            {
                logger.Warning("Ping Listener: {Address}:{Port}: Failed (In Use)", ipep.Address, ipep.Port);
            }
            // WSAEADDRNOTAVAIL
            else if (se.ErrorCode == 10049)
            {
                logger.Warning("Ping Listener {Address}:{Port}: Failed (Unavailable)", ipep.Address, ipep.Port);
            }
            else
            {
                logger.Warning(se, "Ping Listener Exception:");
            }
        }

        return null;
    }

    /// <summary>
    /// Allows <paramref name="address"/> to ping for <see cref="LoginWindowMs"/>. Called on the game loop
    /// when the gateway sends the server list.
    /// </summary>
    public static void AuthorizeLogin(IPAddress address)
    {
        if (!Enabled || address == null)
        {
            return;
        }

        Authorize(address, Environment.TickCount64);

        // One copy per loop pass however many logins land in it. High priority runs it in this pass,
        // right after the network slice, well before the client's ping can come back.
        if (!_publishQueued)
        {
            _publishQueued = true;
            Core.LoopContext.Post(Publish, EventLoopContext.Priority.High);
        }
    }

    internal static void Authorize(IPAddress address, long now) => _logins[address.ToUInt128()] = now + LoginWindowMs;

    internal static void Publish()
    {
        _publishQueued = false;
        _authorized = _logins.Count == 0 ? _empty : new Dictionary<UInt128, long>(_logins);
    }

    internal static void ClearAuthorized()
    {
        _logins.Clear();
        _authorized = _empty;
    }

    private static void PruneExpired() => PruneExpired(Environment.TickCount64);

    internal static void PruneExpired(long now)
    {
        var removed = false;

        foreach (var (key, expires) in _logins)
        {
            if (expires - now <= 0)
            {
                _logins.Remove(key);
                removed = true;
            }
        }

        if (removed)
        {
            Publish();
        }
    }

    internal static int AuthorizedCount => _authorized.Count;

    /// <summary>
    /// Decides whether a datagram gets an echo. <paramref name="replies"/> belongs to one listener's
    /// receive loop and is cleared every second, so no other thread touches it.
    /// </summary>
    internal static bool ShouldReply(IPEndPoint remote, int length, long now, Dictionary<UInt128, int> replies)
    {
        if (length is 0 or > MaxPayloadLength)
        {
            return false;
        }

        // Real clients send from an ephemeral port. A low or matching port is a service, and echoing to
        // one can start a loop.
        if (remote.Port < 1024 || remote.Port == Port)
        {
            return false;
        }

        var key = remote.Address.ToUInt128();
        if (!_authorized.TryGetValue(key, out var expires) || expires - now <= 0)
        {
            return false;
        }

        ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(replies, key, out _);
        if (count >= MaxRepliesPerSecond)
        {
            return false;
        }

        count++;
        return true;
    }

    private static async void BeginAcceptingUdpRequest(object state)
    {
        if (state is not UdpClient listener)
        {
            return;
        }

        var cancellationToken = Core.ClosingTokenSource.Token;
        var endPoint = listener.Client.LocalEndPoint;
        var replies = new Dictionary<UInt128, int>();
        var windowStart = Environment.TickCount64;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                // Every datagram resumes here; never queue that on the game loop.
                var result = await listener.ReceiveAsync(cancellationToken).ConfigureAwait(false);

                var now = Environment.TickCount64;
                if (now - windowStart >= 1000)
                {
                    replies.Clear();
                    windowStart = now;
                }

                if (!ShouldReply(result.RemoteEndPoint, result.Buffer.Length, now, replies))
                {
                    continue;
                }

                await listener.SendAsync(result.Buffer, result.RemoteEndPoint, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                // Closed by Shutdown
                break;
            }
            catch (SocketException)
            {
                // A single datagram failed, e.g. an ICMP port unreachable surfacing as a reset
            }
            catch (Exception e)
            {
                // Anything else recurs on every call; retrying it would spin a pool thread forever.
                logger.Error(e, "Ping listener {Address} stopped", endPoint);
                break;
            }
        }
    }

    public static void Shutdown()
    {
        if (Listeners == null)
        {
            return;
        }
        
        foreach (var listener in Listeners)
        {
            listener.Close();
        }
    }
}
