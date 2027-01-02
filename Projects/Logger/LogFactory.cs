/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: LogFactory.cs                                                   *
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
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ZLogger;
using MsLogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Server.Logging;

/// <summary>
/// Creates the server's loggers. Entries go to the console; a shard adds its own sinks, such as a
/// structured logging system, with <see cref="AddProvider"/>.
/// </summary>
public static class LogFactory
{
    // Entries past this are dropped: a console paused by a text selection must not use up the memory
    private const int ConsoleCapacity = 10_000;
    private const int DefaultSinkCapacity = 10_000;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    private static readonly ILoggerFactory _factory = Create();
    private static volatile bool _closed;

    private static ILoggerFactory Create()
    {
        var color = !Console.IsOutputRedirected;

        return LoggerFactory.Create(
            builder =>
            {
#if DEBUG
                builder.SetMinimumLevel(MsLogLevel.Debug);
#else
                builder.SetMinimumLevel(MsLogLevel.Information);
#endif
                builder.AddZLoggerConsole(
                    options =>
                    {
                        options.ConfigureEnableAnsiEscapeCode = color;
                        options.FullMode = BackgroundBufferFullMode.Drop;
                        options.BackgroundBufferCapacity = ConsoleCapacity;
                        options.UsePlainTextFormatter(
                            formatter =>
                            {
                                formatter.SetPrefixFormatter(
                                    $"[{0:HH:mm:ss} {1}{2}{3}] ",
                                    (in MessageTemplate template, in LogInfo info) => template.Format(
                                        info.Timestamp.Local,
                                        color ? Color(info.LogLevel) : "",
                                        Name(info.LogLevel),
                                        color ? "\e[0m" : ""
                                    )
                                );
                                formatter.SetSuffixFormatter(
                                    $" <s:{0}>",
                                    (in MessageTemplate template, in LogInfo info) => template.Format(info.Category)
                                );
                            }
                        );
                    }
                );
            }
        );
    }

    private static string Name(MsLogLevel level) =>
        level switch
        {
            MsLogLevel.Trace       => "VRB",
            MsLogLevel.Debug       => "DBG",
            MsLogLevel.Information => "INF",
            MsLogLevel.Warning     => "WRN",
            MsLogLevel.Error       => "ERR",
            _                      => "FTL"
        };

    private static string Color(MsLogLevel level) =>
        level switch
        {
            MsLogLevel.Trace or MsLogLevel.Debug => "\e[90m",
            MsLogLevel.Information               => "\e[97m",
            MsLogLevel.Warning                   => "\e[93m",
            _                                    => "\e[97;41m"
        };

    public static ILogger GetLogger(Type declaringType) =>
        new ModernUOLogger(
            _closed ? NullLogger.Instance : _factory.CreateLogger(declaringType.FullName ?? declaringType.Name)
        );

    /// <summary>
    /// Adds a sink, for loggers that already exist too. It runs on its own thread behind a queue of
    /// <paramref name="capacity"/> entries, so it cannot hold up the game loop; a full queue drops entries.
    /// </summary>
    public static void AddProvider(ILoggerProvider provider, int capacity = DefaultSinkCapacity)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _factory.AddProvider(new QueuedLoggerProvider(provider, capacity));
    }

    /// <summary>Writes what is queued and stops logging. Call once, as the process exits.</summary>
    public static void CloseAndFlush()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;

        // Closing waits for the console without a limit, and a paused one never finishes
        var closing = new Thread(_factory.Dispose) { IsBackground = true, Name = "Log Close" };
        closing.Start();
        closing.Join(CloseTimeout);
    }
}
