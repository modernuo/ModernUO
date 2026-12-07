/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ILogger.cs                                                      *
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

namespace Server.Logging;

public interface ILogger
{
    /// <summary>Whether an entry at <paramref name="level"/> would be written; check it before costly formatting.</summary>
    bool IsEnabled(LogLevel level);

    // The generic overloads take one to three properties without a params array or boxing at the call
    // site, and build nothing when the level is off; Serilog allocates only for an entry it writes.

    void Debug<T0>(string message, T0 arg0);
    void Debug<T0, T1>(string message, T0 arg0, T1 arg1);
    void Debug<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Debug(string message, params object[] args);
    void Debug<T0>(Exception exception, string message, T0 arg0);
    void Debug<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Debug<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Debug(Exception exception, string message, params object[] args);

    void Information<T0>(string message, T0 arg0);
    void Information<T0, T1>(string message, T0 arg0, T1 arg1);
    void Information<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Information(string message, params object[] args);
    void Information<T0>(Exception exception, string message, T0 arg0);
    void Information<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Information<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Information(Exception exception, string message, params object[] args);

    void Warning<T0>(string message, T0 arg0);
    void Warning<T0, T1>(string message, T0 arg0, T1 arg1);
    void Warning<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Warning(string message, params object[] args);
    void Warning<T0>(Exception exception, string message, T0 arg0);
    void Warning<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Warning<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Warning(Exception exception, string message, params object[] args);

    void Error<T0>(string message, T0 arg0);
    void Error<T0, T1>(string message, T0 arg0, T1 arg1);
    void Error<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Error(string message, params object[] args);
    void Error<T0>(Exception exception, string message, T0 arg0);
    void Error<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Error<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Error(Exception exception, string message, params object[] args);

    void Fatal<T0>(string message, T0 arg0);
    void Fatal<T0, T1>(string message, T0 arg0, T1 arg1);
    void Fatal<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Fatal(string message, params object[] args);
    void Fatal<T0>(Exception exception, string message, T0 arg0);
    void Fatal<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Fatal<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Fatal(Exception exception, string message, params object[] args);
}
