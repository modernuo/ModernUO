/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: NetState.Logging.cs                                             *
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
using System.Runtime.CompilerServices;
using Server.Logging;

namespace Server.Network;

public partial class NetState
{
    private const string LogTemplate = "Client: {NetState}: {Message}";

    // Per-connection limits for log lines a client can cause again and again.
    public LogCooldown GumpResponseLogCooldown;
    public LogCooldown ChatErrorLogCooldown;
    internal LogCooldown _overflowLogCooldown;

    public void LogInfo(string text) => Write(LogLevel.Information, text);

    /// <summary>Logs at Information; the message is not formatted when that level is off.</summary>
    public void LogInfo([InterpolatedStringHandlerArgument("")] ref LogHandler<InformationLevel> handler)
    {
        if (handler.Enabled)
        {
            Write(LogLevel.Information, handler.ToStringAndClear());
        }
    }

    public void LogDebug(string text) => Write(LogLevel.Debug, text);

    /// <summary>Logs at Debug; the message is not formatted when that level is off, as in release builds.</summary>
    public void LogDebug([InterpolatedStringHandlerArgument("")] ref LogHandler<DebugLevel> handler)
    {
        if (handler.Enabled)
        {
            Write(LogLevel.Debug, handler.ToStringAndClear());
        }
    }

    private void Write(LogLevel level, string text)
    {
        switch (level)
        {
            case LogLevel.Debug:
                {
                    logger.Debug(LogTemplate, this, text);
                    break;
                }
            default:
                {
                    logger.Information(LogTemplate, this, text);
                    break;
                }
        }
    }

    public interface ILogLevel
    {
        static abstract LogLevel Level { get; }
    }

    public readonly struct InformationLevel : ILogLevel
    {
        public static LogLevel Level => LogLevel.Information;
    }

    public readonly struct DebugLevel : ILogLevel
    {
        public static LogLevel Level => LogLevel.Debug;
    }

    /// <summary>
    /// Builds a log message only when <typeparamref name="TLevel"/> is enabled, so a disabled level
    /// costs a single check. Uses the shared pool: connection logging is not confined to the loop.
    /// </summary>
    [InterpolatedStringHandler]
    public ref struct LogHandler<TLevel> where TLevel : struct, ILogLevel
    {
        private DefaultInterpolatedStringHandler _builder;

        internal readonly bool Enabled;

        public LogHandler(int literalLength, int formattedCount, NetState state, out bool shouldAppend)
        {
            Enabled = shouldAppend = logger.IsEnabled(TLevel.Level);
            _builder = shouldAppend ? new DefaultInterpolatedStringHandler(literalLength, formattedCount) : default;
        }

        public void AppendLiteral(string value) => _builder.AppendLiteral(value);

        public void AppendFormatted<T>(T value) => _builder.AppendFormatted(value);

        public void AppendFormatted<T>(T value, string format) => _builder.AppendFormatted(value, format);

        public void AppendFormatted<T>(T value, int alignment) => _builder.AppendFormatted(value, alignment);

        public void AppendFormatted<T>(T value, int alignment, string format) =>
            _builder.AppendFormatted(value, alignment, format);

        public void AppendFormatted(scoped ReadOnlySpan<char> value) => _builder.AppendFormatted(value);

        public void AppendFormatted(string value) => _builder.AppendFormatted(value);

        internal string ToStringAndClear() => _builder.ToStringAndClear();
    }
}
