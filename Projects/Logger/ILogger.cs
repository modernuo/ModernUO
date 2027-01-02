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

/// <summary>
/// The server's logger. It is also a Microsoft <c>ILogger</c>, so source-generated log methods
/// (<c>[ZLoggerMessage]</c>, <c>[LoggerMessage]</c>) take it directly.
/// </summary>
public interface ILogger : Microsoft.Extensions.Logging.ILogger
{
    /// <summary>Whether an entry at <paramref name="level"/> would be written; check it before costly formatting.</summary>
    bool IsEnabled(LogLevel level);

    // The generic overloads keep each property's type, so a call allocates nothing for plain values and
    // strings whether or not its level is on. Calls with more properties go through a params array.

    void Debug<T0>(string message, T0 arg0);
    void Debug<T0, T1>(string message, T0 arg0, T1 arg1);
    void Debug<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Debug<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Debug<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Debug<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Debug(string message, params object[] args);
    void Debug<T0>(Exception exception, string message, T0 arg0);
    void Debug<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Debug<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Debug<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Debug<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Debug<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Debug(Exception exception, string message, params object[] args);

    void Information<T0>(string message, T0 arg0);
    void Information<T0, T1>(string message, T0 arg0, T1 arg1);
    void Information<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Information<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Information<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Information<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Information(string message, params object[] args);
    void Information<T0>(Exception exception, string message, T0 arg0);
    void Information<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Information<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Information<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Information<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Information<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Information(Exception exception, string message, params object[] args);

    void Warning<T0>(string message, T0 arg0);
    void Warning<T0, T1>(string message, T0 arg0, T1 arg1);
    void Warning<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Warning<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Warning<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Warning<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Warning(string message, params object[] args);
    void Warning<T0>(Exception exception, string message, T0 arg0);
    void Warning<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Warning<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Warning<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Warning<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Warning<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Warning(Exception exception, string message, params object[] args);

    void Error<T0>(string message, T0 arg0);
    void Error<T0, T1>(string message, T0 arg0, T1 arg1);
    void Error<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Error<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Error<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Error<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Error(string message, params object[] args);
    void Error<T0>(Exception exception, string message, T0 arg0);
    void Error<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Error<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Error<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Error<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Error<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Error(Exception exception, string message, params object[] args);

    void Fatal<T0>(string message, T0 arg0);
    void Fatal<T0, T1>(string message, T0 arg0, T1 arg1);
    void Fatal<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2);
    void Fatal<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Fatal<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Fatal<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Fatal(string message, params object[] args);
    void Fatal<T0>(Exception exception, string message, T0 arg0);
    void Fatal<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1);
    void Fatal<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2);
    void Fatal<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3);
    void Fatal<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4);
    void Fatal<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5);
    void Fatal(Exception exception, string message, params object[] args);
}
