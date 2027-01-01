/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ModernUOLogger.cs                                               *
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
using Microsoft.Extensions.Logging;
using MsLogger = Microsoft.Extensions.Logging.ILogger;
using MsLogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Server.Logging;

/// <summary>Passes the server's log calls to Microsoft's logging, which hands them to every provider.</summary>
internal sealed class ModernUOLogger : ILogger
{
    private readonly MsLogger _logger;

    public ModernUOLogger(MsLogger logger) => _logger = logger;

    // The two enums have the same values
    public bool IsEnabled(LogLevel level) => _logger.IsEnabled((MsLogLevel)level);

    bool MsLogger.IsEnabled(MsLogLevel logLevel) => _logger.IsEnabled(logLevel);

    IDisposable MsLogger.BeginScope<TState>(TState state) => _logger.BeginScope(state);

    void MsLogger.Log<TState>(
        MsLogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter
    ) => _logger.Log(logLevel, eventId, state, exception, formatter);

    private void Write<TArgs>(MsLogLevel level, Exception exception, string message, LogTemplate template, TArgs args)
        where TArgs : struct, ILogArgs =>
        _logger.Log(
            level, default, new LogState<TArgs>(message, template, args), exception, LogState<TArgs>.Formatter
        );

    private static LogArgs<T, TRest> Args<T, TRest>(LogValue<T> first, TRest rest) where TRest : struct, ILogArgs =>
        new(first, rest);

    private void Log<T0>(MsLogLevel level, Exception exception, string message, T0 arg0)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), default(NoLogArgs))
            );
        }
    }

    private void Log<T0, T1>(MsLogLevel level, Exception exception, string message, T0 arg0, T1 arg1)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), Args(new LogValue<T1>(arg1, template, 1), default(NoLogArgs)))
            );
        }
    }

    private void Log<T0, T1, T2>(MsLogLevel level, Exception exception, string message, T0 arg0, T1 arg1, T2 arg2)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), Args(new LogValue<T1>(arg1, template, 1), Args(new LogValue<T2>(arg2, template, 2), default(NoLogArgs))))
            );
        }
    }

    private void Log<T0, T1, T2, T3>(MsLogLevel level, Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), Args(new LogValue<T1>(arg1, template, 1), Args(new LogValue<T2>(arg2, template, 2), Args(new LogValue<T3>(arg3, template, 3), default(NoLogArgs)))))
            );
        }
    }

    private void Log<T0, T1, T2, T3, T4>(MsLogLevel level, Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), Args(new LogValue<T1>(arg1, template, 1), Args(new LogValue<T2>(arg2, template, 2), Args(new LogValue<T3>(arg3, template, 3), Args(new LogValue<T4>(arg4, template, 4), default(NoLogArgs))))))
            );
        }
    }

    private void Log<T0, T1, T2, T3, T4, T5>(MsLogLevel level, Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5)
    {
        if (_logger.IsEnabled(level))
        {
            var template = LogTemplate.Get(message);
            Write(
                level, exception, message, template,
                Args(new LogValue<T0>(arg0, template, 0), Args(new LogValue<T1>(arg1, template, 1), Args(new LogValue<T2>(arg2, template, 2), Args(new LogValue<T3>(arg3, template, 3), Args(new LogValue<T4>(arg4, template, 4), Args(new LogValue<T5>(arg5, template, 5), default(NoLogArgs)))))))
            );
        }
    }

    private void LogArray(MsLogLevel level, Exception exception, string message, object[] args)
    {
        if (!_logger.IsEnabled(level))
        {
            return;
        }

        if (args == null || args.Length == 0)
        {
            Write(level, exception, message ?? "", null, default(NoLogArgs));
            return;
        }

        var template = LogTemplate.Get(message);
        Write(level, exception, message, template, new LogArgArray(args, template));
    }

    public void Debug<T0>(string message, T0 arg0) =>
        Log(MsLogLevel.Debug, null, message, arg0);

    public void Debug<T0, T1>(string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Debug, null, message, arg0, arg1);

    public void Debug<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Debug, null, message, arg0, arg1, arg2);

    public void Debug<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Debug, null, message, arg0, arg1, arg2, arg3);

    public void Debug<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Debug, null, message, arg0, arg1, arg2, arg3, arg4);

    public void Debug<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Debug, null, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Debug(string message, params object[] args) => LogArray(MsLogLevel.Debug, null, message, args);

    public void Debug<T0>(Exception exception, string message, T0 arg0) =>
        Log(MsLogLevel.Debug, exception, message, arg0);

    public void Debug<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Debug, exception, message, arg0, arg1);

    public void Debug<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Debug, exception, message, arg0, arg1, arg2);

    public void Debug<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Debug, exception, message, arg0, arg1, arg2, arg3);

    public void Debug<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Debug, exception, message, arg0, arg1, arg2, arg3, arg4);

    public void Debug<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Debug, exception, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Debug(Exception exception, string message, params object[] args) => LogArray(MsLogLevel.Debug, exception, message, args);

    public void Information<T0>(string message, T0 arg0) =>
        Log(MsLogLevel.Information, null, message, arg0);

    public void Information<T0, T1>(string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Information, null, message, arg0, arg1);

    public void Information<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Information, null, message, arg0, arg1, arg2);

    public void Information<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Information, null, message, arg0, arg1, arg2, arg3);

    public void Information<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Information, null, message, arg0, arg1, arg2, arg3, arg4);

    public void Information<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Information, null, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Information(string message, params object[] args) => LogArray(MsLogLevel.Information, null, message, args);

    public void Information<T0>(Exception exception, string message, T0 arg0) =>
        Log(MsLogLevel.Information, exception, message, arg0);

    public void Information<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Information, exception, message, arg0, arg1);

    public void Information<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Information, exception, message, arg0, arg1, arg2);

    public void Information<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Information, exception, message, arg0, arg1, arg2, arg3);

    public void Information<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Information, exception, message, arg0, arg1, arg2, arg3, arg4);

    public void Information<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Information, exception, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Information(Exception exception, string message, params object[] args) => LogArray(MsLogLevel.Information, exception, message, args);

    public void Warning<T0>(string message, T0 arg0) =>
        Log(MsLogLevel.Warning, null, message, arg0);

    public void Warning<T0, T1>(string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Warning, null, message, arg0, arg1);

    public void Warning<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Warning, null, message, arg0, arg1, arg2);

    public void Warning<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Warning, null, message, arg0, arg1, arg2, arg3);

    public void Warning<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Warning, null, message, arg0, arg1, arg2, arg3, arg4);

    public void Warning<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Warning, null, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Warning(string message, params object[] args) => LogArray(MsLogLevel.Warning, null, message, args);

    public void Warning<T0>(Exception exception, string message, T0 arg0) =>
        Log(MsLogLevel.Warning, exception, message, arg0);

    public void Warning<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Warning, exception, message, arg0, arg1);

    public void Warning<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Warning, exception, message, arg0, arg1, arg2);

    public void Warning<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Warning, exception, message, arg0, arg1, arg2, arg3);

    public void Warning<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Warning, exception, message, arg0, arg1, arg2, arg3, arg4);

    public void Warning<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Warning, exception, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Warning(Exception exception, string message, params object[] args) => LogArray(MsLogLevel.Warning, exception, message, args);

    public void Error<T0>(string message, T0 arg0) =>
        Log(MsLogLevel.Error, null, message, arg0);

    public void Error<T0, T1>(string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Error, null, message, arg0, arg1);

    public void Error<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Error, null, message, arg0, arg1, arg2);

    public void Error<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Error, null, message, arg0, arg1, arg2, arg3);

    public void Error<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Error, null, message, arg0, arg1, arg2, arg3, arg4);

    public void Error<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Error, null, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Error(string message, params object[] args) => LogArray(MsLogLevel.Error, null, message, args);

    public void Error<T0>(Exception exception, string message, T0 arg0) =>
        Log(MsLogLevel.Error, exception, message, arg0);

    public void Error<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Error, exception, message, arg0, arg1);

    public void Error<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Error, exception, message, arg0, arg1, arg2);

    public void Error<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Error, exception, message, arg0, arg1, arg2, arg3);

    public void Error<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Error, exception, message, arg0, arg1, arg2, arg3, arg4);

    public void Error<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Error, exception, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Error(Exception exception, string message, params object[] args) => LogArray(MsLogLevel.Error, exception, message, args);

    public void Fatal<T0>(string message, T0 arg0) =>
        Log(MsLogLevel.Critical, null, message, arg0);

    public void Fatal<T0, T1>(string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Critical, null, message, arg0, arg1);

    public void Fatal<T0, T1, T2>(string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Critical, null, message, arg0, arg1, arg2);

    public void Fatal<T0, T1, T2, T3>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Critical, null, message, arg0, arg1, arg2, arg3);

    public void Fatal<T0, T1, T2, T3, T4>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Critical, null, message, arg0, arg1, arg2, arg3, arg4);

    public void Fatal<T0, T1, T2, T3, T4, T5>(string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Critical, null, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Fatal(string message, params object[] args) => LogArray(MsLogLevel.Critical, null, message, args);

    public void Fatal<T0>(Exception exception, string message, T0 arg0) =>
        Log(MsLogLevel.Critical, exception, message, arg0);

    public void Fatal<T0, T1>(Exception exception, string message, T0 arg0, T1 arg1) =>
        Log(MsLogLevel.Critical, exception, message, arg0, arg1);

    public void Fatal<T0, T1, T2>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2) =>
        Log(MsLogLevel.Critical, exception, message, arg0, arg1, arg2);

    public void Fatal<T0, T1, T2, T3>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3) =>
        Log(MsLogLevel.Critical, exception, message, arg0, arg1, arg2, arg3);

    public void Fatal<T0, T1, T2, T3, T4>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4) =>
        Log(MsLogLevel.Critical, exception, message, arg0, arg1, arg2, arg3, arg4);

    public void Fatal<T0, T1, T2, T3, T4, T5>(Exception exception, string message, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5) =>
        Log(MsLogLevel.Critical, exception, message, arg0, arg1, arg2, arg3, arg4, arg5);

    public void Fatal(Exception exception, string message, params object[] args) => LogArray(MsLogLevel.Critical, exception, message, args);
}
