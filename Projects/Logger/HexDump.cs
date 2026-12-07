/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: HexDump.cs                                                      *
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
using System.Buffers;
using System.IO;

namespace Server.Logging;

/// <summary>
/// A 16-bytes-per-row hex dump of a copy of the caller's bytes, written row by row when a log sink
/// formats it. Under <see cref="FileLog"/> it streams straight into the file and its buffer returns
/// to the pool once written; an event that is never written (dropped, or past the size cap) leaves
/// its buffer to the GC.
/// </summary>
public sealed class HexDump
{
    private const string Header0 = "        0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F";
    private const string Header1 = "       -- -- -- -- -- -- -- -- -- -- -- -- -- -- -- --";
    private const string Hex = "0123456789ABCDEF";

    private readonly int _length;
    private byte[] _buffer;

    // Rented on the caller's thread and returned on the sink's, so the thread-safe shared pool
    public HexDump(ReadOnlySpan<byte> data)
    {
        _length = data.Length;
        _buffer = data.IsEmpty ? [] : ArrayPool<byte>.Shared.Rent(data.Length);
        data.CopyTo(_buffer);
    }

    /// <summary>Writes the dump, starting with a newline so it begins on the line after its message.</summary>
    public void WriteTo(TextWriter output)
    {
        var data = _buffer.AsSpan(0, _buffer == null ? 0 : _length);

        output.WriteLine();
        output.WriteLine(Header0);
        output.WriteLine(Header1);

        if (data.IsEmpty)
        {
            output.WriteLine("0000   ");
            return;
        }

        // Offsets past 0xFFFF widen beyond four digits; eight covers any int
        Span<char> row = stackalloc char[8 + 3 + 47];
        for (var i = 0; i < data.Length; i += 16)
        {
            var bytes = data.Slice(i, Math.Min(data.Length - i, 16));
            i.TryFormat(row, out var pos, "X4");
            row[pos++] = ' ';
            row[pos++] = ' ';
            row[pos++] = ' ';

            for (var b = 0; b < bytes.Length; b++)
            {
                if (b > 0)
                {
                    row[pos++] = ' ';
                }

                row[pos++] = Hex[bytes[b] >> 4];
                row[pos++] = Hex[bytes[b] & 0xF];
            }

            output.Write(row[..pos]);
            output.WriteLine();
        }
    }

    /// <summary>Returns the buffer to the pool; the dump writes nothing afterwards.</summary>
    internal void Release()
    {
        var buffer = _buffer;
        _buffer = null;

        if (buffer?.Length > 0)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public override string ToString()
    {
        using var writer = new StringWriter();
        WriteTo(writer);
        return writer.ToString();
    }
}
