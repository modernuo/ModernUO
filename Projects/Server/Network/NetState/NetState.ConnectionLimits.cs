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

namespace Server.Network;

public partial class NetState
{
    internal const int DefaultMaxUnauthenticatedConnections = 2048;

    private const long ConnectionLimitWarnIntervalMs = 60000;

    // A connection younger than this is never dropped to make room. Clients send their login as soon as they
    // connect, and a longer time makes a flood fill the limit with connections too new to drop.
    internal static readonly TimeSpan MinimumLoginTime = TimeSpan.FromMilliseconds(250);

    // 0 leaves only MaxConnections; internal for tests
    internal static int _maxUnauthenticatedConnections;

    private static int _unauthenticatedCount;
    private static int _connectionsRefused;
    private static int _connectionsReplaced;
    private static long _connectionLimitWarnedAt;
    private static bool _connectionLimitWarned;

    private bool _unauthenticated;

    internal static int UnauthenticatedCount => _unauthenticatedCount;

    private static void ConfigureConnectionLimits()
    {
        MaxConnections = CoerceSetting(
            "network.maxConnections",
            ServerConfiguration.GetOrUpdateSetting("network.maxConnections", DefaultMaxConnections),
            MinMaxConnections,
            MaxMaxConnections
        );

        _maxUnauthenticatedConnections = CoerceSetting(
            "network.maxUnauthenticatedConnections",
            ServerConfiguration.GetOrUpdateSetting(
                "network.maxUnauthenticatedConnections",
                DefaultMaxUnauthenticatedConnections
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
    /// Makes sure one more connection fits under the unauthenticated limit. When it is full, drops the oldest one
    /// that has had time to send a login but did not. Returns false when there is none to drop.
    /// </summary>
    internal static bool TryMakeRoomForConnection()
    {
        if (_maxUnauthenticatedConnections <= 0 || _unauthenticatedCount < _maxUnauthenticatedConnections)
        {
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

            if (Core.Now - oldest.ConnectedOn < MinimumLoginTime)
            {
                break;
            }

            _connectingQueue.Dequeue();
            _connectionsReplaced++;
            oldest.DropUnauthenticated();
            WarnConnectionLimit();
            return true;
        }

        _connectionsRefused++;
        WarnConnectionLimit();
        return false;
    }

    // Closes at once: a graceful close waits for a peer that may never read
    private void DropUnauthenticated()
    {
        // Data that arrived in this pass must not log it in
        _running = false;
        SetUnauthenticated(false);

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
            "All {Limit} connections allowed before login are in use; since the last warning {Replaced} were dropped to make room and {Refused} refused",
            _maxUnauthenticatedConnections,
            _connectionsReplaced,
            _connectionsRefused
        );

        _connectionsReplaced = 0;
        _connectionsRefused = 0;
    }
}
