/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: FileLog.cs                                                      *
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
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;

namespace Server.Logging;

/// <summary>
/// Diagnostic logs written to their own files, such as per-connection packet logs. Callers on the game
/// loop only build the event; the open/append/close and the formatting, including streaming any
/// <see cref="HexDump"/>, run on the async sink's worker thread. A full queue drops events rather than blocking the caller,
/// and files roll at a size cap, so a burst of logging cannot stall the loop or fill the disk.
/// </summary>
public static class FileLog
{
    private const int QueueCapacity = 1000;
    private const int MaxOpenFiles = 16;
    private const long FileSizeLimit = 16 * 1024 * 1024;
    private const int RetainedFiles = 4;
    private const string PathProperty = "LogPath";
    private const int SaveGatePollMs = 50;

    private static Func<bool> _canWrite = static () => true;
    private static volatile bool _closing;

    private static readonly Logger _logger = new LoggerConfiguration()
        // Without this Serilog would ToString() the dump on the calling thread at capture time
        .Destructure.AsScalar<HexDump>()
        .WriteTo.Async(
            a => LoggerSinkConfiguration.Wrap(
                a,
                static inner => new SaveGateSink(inner),
                static w => w.Map(
                    PathProperty,
                    "diagnostics.log",
                    static (path, wt) => wt.File(
                        FileLogFormatter.Instance,
                        path,
                        fileSizeLimitBytes: FileSizeLimit,
                        rollOnFileSizeLimit: true,
                        retainedFileCountLimit: RetainedFiles
                    ),
                    sinkMapCountLimit: MaxOpenFiles
                )
            ),
            bufferSize: QueueCapacity,
            blockWhenFull: false
        )
        .CreateLogger();

    /// <summary>
    /// Checked by the worker before each write; while false the worker waits and the queue absorbs or
    /// drops new entries. The server points this at its world state so disk writes yield to saves.
    /// </summary>
    public static Func<bool> CanWrite
    {
        set => _canWrite = value ?? (static () => true);
    }

    /// <summary>Appends one entry to the file at <paramref name="path"/>, creating its directory if needed.</summary>
    public static void Write(string path, string messageTemplate, params object[] args) =>
        _logger.ForContext(PathProperty, path).Information(messageTemplate, args);

    /// <summary>Drains queued entries to disk. Call once at shutdown.</summary>
    public static void CloseAndFlush()
    {
        // Shutdown may run while the gate is closed; draining must not wait on it
        _closing = true;
        _logger.Dispose();
    }

    private sealed class SaveGateSink : ILogEventSink, IDisposable
    {
        private readonly ILogEventSink _inner;

        public SaveGateSink(ILogEventSink inner) => _inner = inner;

        public void Emit(LogEvent logEvent)
        {
            while (!_closing && !_canWrite())
            {
                Thread.Sleep(SaveGatePollMs);
            }

            _inner.Emit(logEvent);
        }

        public void Dispose() => (_inner as IDisposable)?.Dispose();
    }
}
