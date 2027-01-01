/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: FileLogWriter.cs                                                *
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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

namespace Server.Logging;

/// <summary>The queue, thread and open files behind <see cref="FileLog"/>.</summary>
internal sealed class FileLogWriter : IDisposable
{
    private const int SaveGatePollMs = 50;

    private readonly BlockingCollection<Entry> _queue;
    private readonly Dictionary<string, RollingLogFile> _files = [];
    private readonly Thread _thread;
    private readonly int _maxOpenFiles;
    private readonly long _fileSizeLimit;
    private readonly int _retainedFiles;
    private volatile Func<bool> _canWrite = static () => true;
    private volatile bool _closing;
    private long _entries;

    public FileLogWriter(
        int queueCapacity = 1000, int maxOpenFiles = 16, long fileSizeLimit = 16 * 1024 * 1024, int retainedFiles = 4
    )
    {
        _maxOpenFiles = maxOpenFiles;
        _fileSizeLimit = fileSizeLimit;
        _retainedFiles = retainedFiles;
        _queue = new BlockingCollection<Entry>(queueCapacity);
        _thread = new Thread(Run) { IsBackground = true, Name = "File Log" };
        _thread.Start();
    }

    public Func<bool> CanWrite
    {
        set => _canWrite = value ?? (static () => true);
    }

    public void Write(string path, string messageTemplate, object[] args)
    {
        if (_queue.IsAddingCompleted)
        {
            return;
        }

        var template = LogTemplate.Get(messageTemplate);

        // Objects become text here, since the game may change them before the writer runs. The copy
        // keeps an array the caller passed in as it was.
        var values = args is { Length: > 0 } ? new object[args.Length] : [];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = args[i] is HexDump
                ? args[i]
                : LogValue.Capture(args[i], i < template.Holes.Length ? template.Holes[i].Format : null);
        }

        try
        {
            _queue.TryAdd(new Entry(path, template, values));
        }
        catch (InvalidOperationException)
        {
            // Closed since the check above
        }
    }

    /// <summary>Writes what is queued, then closes the files.</summary>
    public void Dispose()
    {
        // Shutdown may run while the gate is closed; draining must not wait on it
        _closing = true;
        _queue.CompleteAdding();
        _thread.Join();
    }

    private void Run()
    {
        foreach (var entry in _queue.GetConsumingEnumerable())
        {
            try
            {
                while (!_closing && !_canWrite())
                {
                    Thread.Sleep(SaveGatePollMs);
                }

                var file = GetFile(entry.Path);
                file.LastUsed = ++_entries;
                Format(entry, file.BeginEntry());
                file.EndEntry();
            }
            catch
            {
                // The entry is lost; the file is opened again for the next one
                Close(entry.Path);
            }
        }

        foreach (var file in _files.Values)
        {
            file.Dispose();
        }
    }

    private RollingLogFile GetFile(string path)
    {
        if (_files.TryGetValue(path, out var file))
        {
            return file;
        }

        if (_files.Count >= _maxOpenFiles)
        {
            string oldest = null;
            foreach (var (key, open) in _files)
            {
                if (oldest == null || open.LastUsed < _files[oldest].LastUsed)
                {
                    oldest = key;
                }
            }

            Close(oldest);
        }

        return _files[path] = new RollingLogFile(path, _fileSizeLimit, _retainedFiles);
    }

    private void Close(string path)
    {
        if (_files.Remove(path, out var file))
        {
            file.Dispose();
        }
    }

    private static void Format(Entry entry, TextWriter output)
    {
        var template = entry.Template;
        for (var i = 0; i < template.Holes.Length; i++)
        {
            output.Write(template.TextLiterals[i]);

            if (i < entry.Values.Length)
            {
                WriteValue(entry.Values[i], template.Holes[i].Format, output);
            }
            else
            {
                output.Write(template.Holes[i].RawText);
            }
        }

        output.Write(template.TextLiterals[^1]);
        output.WriteLine();
        output.WriteLine();
    }

    private static void WriteValue(object value, string format, TextWriter output)
    {
        switch (value)
        {
            case null:
                {
                    output.Write("null");
                    return;
                }
            case string text:
                {
                    output.Write(text);
                    return;
                }
            case HexDump dump:
                {
                    try
                    {
                        dump.WriteTo(output);
                    }
                    finally
                    {
                        dump.Release();
                    }

                    return;
                }
            case ISpanFormattable formattable:
                {
                    Span<char> buffer = stackalloc char[128];
                    if (formattable.TryFormat(buffer, out var written, format, CultureInfo.InvariantCulture))
                    {
                        output.Write(buffer[..written]);
                    }
                    else
                    {
                        output.Write(formattable.ToString(format, CultureInfo.InvariantCulture));
                    }

                    return;
                }
            default:
                {
                    output.Write(value.ToString());
                    return;
                }
        }
    }

    private readonly record struct Entry(string Path, LogTemplate Template, object[] Values);
}
