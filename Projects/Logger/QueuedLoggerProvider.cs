/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: QueuedLoggerProvider.cs                                         *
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
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Extensions.Logging;
using MsLogger = Microsoft.Extensions.Logging.ILogger;
using MsLogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Server.Logging;

/// <summary>
/// Runs another provider on its own thread. Microsoft's loggers call every provider on the thread that
/// logs, which here is the game loop: a slow or blocked sink would stall the world. A full queue drops
/// entries, and the number dropped is logged once there is room again.
/// </summary>
internal sealed class QueuedLoggerProvider : ILoggerProvider
{
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly ILoggerProvider _inner;
    private readonly BlockingCollection<Entry> _queue;
    private readonly Thread _thread;
    private long _dropped;

    public QueuedLoggerProvider(ILoggerProvider inner, int capacity)
    {
        _inner = inner;
        _queue = new BlockingCollection<Entry>(capacity);
        _thread = new Thread(Run) { IsBackground = true, Name = "Log Sink" };
        _thread.Start();
    }

    public long Dropped => Interlocked.Read(ref _dropped);

    public MsLogger CreateLogger(string categoryName) => new QueuedLogger(this, _inner.CreateLogger(categoryName));

    public void Dispose()
    {
        _queue.CompleteAdding();

        // A sink that is stuck must not keep the process from exiting
        if (_thread.Join(CloseTimeout))
        {
            _inner.Dispose();
        }
    }

    private void Run()
    {
        var reported = 0L;
        foreach (var entry in _queue.GetConsumingEnumerable())
        {
            entry.Write();

            var dropped = Dropped;
            if (dropped != reported && _queue.Count < _queue.BoundedCapacity / 2)
            {
                var message = $"{dropped - reported} log entries were dropped: the sink is too slow";
                new Entry(entry.Logger, MsLogLevel.Warning, default, [new("{OriginalFormat}", message)], null, message).Write();
                reported = dropped;
            }
        }
    }

    private void Enqueue(Entry entry)
    {
        try
        {
            if (_queue.TryAdd(entry))
            {
                return;
            }
        }
        catch (InvalidOperationException)
        {
            // Closed
        }

        Interlocked.Increment(ref _dropped);
    }

    private sealed record Entry(
        MsLogger Logger, MsLogLevel Level, EventId EventId, KeyValuePair<string, object>[] Values, Exception Exception,
        string Message
    )
    {
        public void Write()
        {
            try
            {
                Logger.Log(Level, EventId, new State(Values, Message), Exception, static (state, _) => state.ToString());
            }
            catch
            {
                // A failing sink has nowhere to report to
            }
        }
    }

    private sealed class State(KeyValuePair<string, object>[] values, string message)
        : IReadOnlyList<KeyValuePair<string, object>>
    {
        public int Count => values.Length;

        public KeyValuePair<string, object> this[int index] => values[index];

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() =>
            ((IEnumerable<KeyValuePair<string, object>>)values).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => values.GetEnumerator();

        public override string ToString() => message;
    }

    private sealed class QueuedLogger(QueuedLoggerProvider provider, MsLogger inner) : MsLogger
    {
        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(MsLogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            MsLogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter
        )
        {
            if (!inner.IsEnabled(logLevel))
            {
                return;
            }

            provider.Enqueue(new Entry(inner, logLevel, eventId, Capture(state), exception, formatter(state, exception)));
        }

        // Read here: a pooled state is reused after the call, and objects may change
        private static KeyValuePair<string, object>[] Capture<TState>(TState state)
        {
            if (state is not IEnumerable<KeyValuePair<string, object>> values)
            {
                return [];
            }

            var captured = new List<KeyValuePair<string, object>>();
            foreach (var (key, value) in values)
            {
                captured.Add(new KeyValuePair<string, object>(key, LogValue.Capture(value, null)));
            }

            return [..captured];
        }
    }
}
