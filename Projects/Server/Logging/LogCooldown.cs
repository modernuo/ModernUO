/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: LogCooldown.cs                                                  *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

namespace Server.Logging;

/// <summary>
/// Rate limit for a log line that can repeat: the first call passes, then at most one call per cooldown.
/// A mutable struct: keep it in a field and call <see cref="TryEnter"/> on the field, never on a copy.
/// </summary>
public struct LogCooldown
{
    // The tick is valid only once _entered is set; ticks can start anywhere, so 0 is not a sentinel.
    private long _lastEntered;
    private bool _entered;

    public bool TryEnter(long cooldown)
    {
        var now = Core.TickCount;

        if (_entered && now - _lastEntered < cooldown)
        {
            return false;
        }

        _entered = true;
        _lastEntered = now;
        return true;
    }
}
