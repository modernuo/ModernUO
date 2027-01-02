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

namespace Server.Logging;

/// <summary>
/// Diagnostic logs written to their own files, such as per-connection packet logs. Callers on the game
/// loop only queue the entry; the open/append/close and the formatting, including streaming any
/// <see cref="HexDump"/>, run on the writer's thread. A full queue drops entries rather than blocking the caller,
/// and files roll at a size cap, so a burst of logging cannot stall the loop or fill the disk.
/// </summary>
public static class FileLog
{
    private static readonly FileLogWriter _writer = new();

    /// <summary>
    /// Checked by the writer before each entry; while false it waits and the queue absorbs or
    /// drops new entries. The server points this at its world state so disk writes yield to saves.
    /// </summary>
    public static Func<bool> CanWrite
    {
        set => _writer.CanWrite = value;
    }

    /// <summary>Appends one entry to the file at <paramref name="path"/>, creating its directory if needed.</summary>
    public static void Write(string path, string messageTemplate, params object[] args) =>
        _writer.Write(path, messageTemplate, args);

    /// <summary>Drains queued entries to disk. Call once at shutdown.</summary>
    public static void CloseAndFlush() => _writer.Dispose();
}
