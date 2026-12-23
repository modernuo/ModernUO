/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: NetState.ConnectionLimits.cs                                    *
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

namespace Server.Network;

public partial class NetState
{
    // Slots kept free by dropping connections early, because a dropped one gives its slot back a few passes later.
    // Twice what one listener accepts in a pass.
    private const int MaxSlotReserve = PendingAcceptsPerListener * 2;

    private const long ConnectionLimitWarnIntervalMs = 60000;

    // A connection younger than this is never dropped to make room. Clients send their login as soon as they
    // connect, and a longer time makes a flood fill the limit with connections too new to drop.
    internal const long MinimumLoginTime = 250;

    // Longer than the password checks take when every connection the server allows is waiting for one
    internal const long LoginResultTimeout = 3 * 60 * 1000;

    // The most one pass of the loop adds to the login clock
    private const long MaxLoginClockStepMs = 100;

    /// <summary>
    /// Whether a connection from this address is let in over the unauthenticated limit, if the server has a free slot.
    /// </summary>
    public static unsafe delegate*<IPAddress, bool> CanExceedLoginLimit { get; set; }

    private static readonly Queue<NetState> _closingLogins = [];

    // Milliseconds the loop has been running, for how long a connection has had to log in. The wall clock also counts
    // stalls, when nothing the client sent could be read. The loop reads it once per pass, so a connection accepted
    // after a stall gets a time from before it. Internal for tests.
    internal static long _loginClock;
    private static long _loginClockTicks;

    // 0 leaves only MaxConnections; internal for tests
    internal static int _maxUnauthenticatedConnections;

    private static int _unauthenticatedCount;
    private static int _droppedCount; // dropped, but still holding a slot
    private static int _connectionsRefused;
    private static int _connectionsReplaced;
    private static long _connectionLimitWarnedAt;
    private static bool _connectionLimitWarned;

    private bool _unauthenticated;
    private bool _dropped;
    private readonly long _connectedAt; // On the login clock
    private long _closingSince;

    internal static int UnauthenticatedCount => _unauthenticatedCount;

    internal static int SlotReserve => Math.Min(MaxSlotReserve, MaxConnections / 8);

    internal static int GetDefaultMaxUnauthenticatedConnections(int maxConnections) =>
        Math.Max(maxConnections / 4, Math.Min(512, maxConnections / 2));

    private static void ConfigureMaxConnections()
    {
        MaxConnections = CoerceSetting(
            "network.maxConnections",
            ServerConfiguration.GetOrUpdateSetting("network.maxConnections", DefaultMaxConnections),
            MinMaxConnections,
            MaxMaxConnections
        );
    }

    private static void ConfigureMaxUnauthenticatedConnections()
    {
        _maxUnauthenticatedConnections = CoerceSetting(
            "network.maxUnauthenticatedConnections",
            // Not saved: the default follows network.maxConnections
            ServerConfiguration.GetSetting(
                "network.maxUnauthenticatedConnections",
                GetDefaultMaxUnauthenticatedConnections(MaxConnections)
            ),
            0,
            MaxConnections
        );
    }

    internal static int CoerceSetting(string name, int configured, int minimum, int maximum)
    {
        var value = Math.Clamp(configured, minimum, maximum);

        if (value != configured)
        {
            logger.Warning(
                "{Setting} {Configured} is outside {Minimum}..{Maximum}; using {Adjusted}",
                name,
                configured,
                minimum,
                maximum,
                value
            );
        }

        return value;
    }

    private void SetUnauthenticated(bool value)
    {
        if (_unauthenticated != value)
        {
            _unauthenticated = value;
            _unauthenticatedCount += value ? 1 : -1;
        }
    }

    /// <summary>
    /// Makes sure one more connection fits, both under the unauthenticated limit and in the server. When either is
    /// full, drops one that is not logging in. Returns false when the new connection has to be refused.
    /// </summary>
    internal static unsafe bool TryMakeRoomForConnection(IPAddress address)
    {
        var loginsFull = _maxUnauthenticatedConnections > 0 && _unauthenticatedCount >= _maxUnauthenticatedConnections;

        if (!loginsFull && _instances.Count - _droppedCount < MaxConnections - SlotReserve)
        {
            return true;
        }

        var slotFree = _instances.Count < MaxConnections;

        // With every slot taken, dropped connections that still hold theirs make the room
        if ((slotFree || _droppedCount == 0) && TryDropUnauthenticated())
        {
            _connectionsReplaced++;
            WarnConnectionLimit();

            if (slotFree)
            {
                return true;
            }
        }
        else if (slotFree && (!loginsFull || CanExceedLoginLimit != null && CanExceedLoginLimit(address)))
        {
            return true;
        }

        _connectionsRefused++;
        WarnConnectionLimit();
        return false;
    }

    private static bool TryDropUnauthenticated()
    {
        PruneClosingLogins();

        if (_closingLogins.TryPeek(out var closing) && _loginClock - closing._closingSince >= MinimumLoginTime)
        {
            _closingLogins.Dequeue();
            closing.Drop();
            return true;
        }

        while (_connectingQueue.TryPeek(out var oldest))
        {
            // One that sent its login waits for the password check: when many players reconnect at once, the
            // oldest are the next to get in. The connecting queue has no further use for it either.
            if (!oldest._running || !oldest._unauthenticated || oldest.SentFirstPacket)
            {
                _connectingQueue.Dequeue();
                continue;
            }

            if (_loginClock - oldest._connectedAt < MinimumLoginTime)
            {
                return false;
            }

            _connectingQueue.Dequeue();
            oldest.Drop();
            return true;
        }

        return false;
    }

    // A graceful close can wait seconds for the peer, so these are the first to go when room is needed
    private void TrackClosingLogin()
    {
        if (_unauthenticated)
        {
            _closingSince = _loginClock;
            _closingLogins.Enqueue(this);
        }
    }

    private static void PruneClosingLogins()
    {
        while (_closingLogins.TryPeek(out var ns) && (!ns._running || !ns._unauthenticated))
        {
            _closingLogins.Dequeue();
        }
    }

    // Sent its login and has no answer yet. The client has nothing to send until it does.
    private bool AwaitingLoginResult() =>
        _unauthenticated && SentFirstPacket && !_disconnectQueued && _loginClock - _connectedAt < LoginResultTimeout;

    // Closes at once: a graceful close waits for a peer that may never read
    private void Drop()
    {
        // Data that arrived in this pass must not log it in
        _running = false;
        SetUnauthenticated(false);
        _dropped = true;
        _droppedCount++;

        if (_socket != null)
        {
            _socketManager.DisconnectImmediate(_socket);
        }
    }

    private static void WarnConnectionLimit()
    {
        var now = Core.TickCount;
        if (_connectionLimitWarned && now - (_connectionLimitWarnedAt + ConnectionLimitWarnIntervalMs) < 0)
        {
            return;
        }

        _connectionLimitWarned = true;
        _connectionLimitWarnedAt = now;

        logger.Warning(
            "Connection limit reached: {Unauthenticated} of {Limit} before login, {Total} of {Maximum} in total. Since the last warning {Replaced} were dropped to make room and {Refused} refused",
            _unauthenticatedCount,
            _maxUnauthenticatedConnections,
            _instances.Count,
            MaxConnections,
            _connectionsReplaced,
            _connectionsRefused
        );

        _connectionsReplaced = 0;
        _connectionsRefused = 0;
    }
}
