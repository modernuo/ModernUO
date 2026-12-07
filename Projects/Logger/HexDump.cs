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

namespace Server.Logging;

/// <summary>
/// A 16-bytes-per-row hex dump, rendered when the log sink writes it rather than when it is logged.
/// Owns its bytes: pass a copy, since the caller's buffer is reused before the sink runs.
/// </summary>
public sealed class HexDump
{
    private const string Header0 = "        0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F";
    private const string Header1 = "       -- -- -- -- -- -- -- -- -- -- -- -- -- -- -- --";

    private readonly byte[] _data;

    public HexDump(byte[] data) => _data = data;

    /// <summary>Starts with a newline so the dump begins on the line after its message.</summary>
    public override string ToString()
    {
        var data = _data.AsSpan();
        var newLine = Environment.NewLine.AsSpan();
        var rows = Math.Max((data.Length + 15) / 16, 1);

        // Offsets past 0xFFFF widen beyond four digits; eight covers any int
        var capacity = 3 * newLine.Length + Header0.Length + Header1.Length + rows * (8 + 3 + 48 + newLine.Length);

        // Runs on the sink thread, so the thread-safe shared pool rather than STArrayPool
        var rented = ArrayPool<char>.Shared.Rent(capacity);
        var buffer = rented.AsSpan();

        var pos = Append(buffer, 0, newLine);
        pos = Append(buffer, pos, Header0);
        pos = Append(buffer, pos, newLine);
        pos = Append(buffer, pos, Header1);
        pos = Append(buffer, pos, newLine);

        if (data.IsEmpty)
        {
            pos = Append(buffer, pos, "0000   ");
            pos = Append(buffer, pos, newLine);
        }

        for (var i = 0; i < data.Length; i += 16)
        {
            var row = data.Slice(i, Math.Min(data.Length - i, 16));
            i.TryFormat(buffer[pos..], out var written, "X4");
            pos += written;
            pos = Append(buffer, pos, "   ");

            for (var b = 0; b < row.Length; b++)
            {
                if (b > 0)
                {
                    buffer[pos++] = ' ';
                }

                buffer[pos++] = "0123456789ABCDEF"[row[b] >> 4];
                buffer[pos++] = "0123456789ABCDEF"[row[b] & 0xF];
            }

            pos = Append(buffer, pos, newLine);
        }

        var result = new string(buffer[..pos]);
        ArrayPool<char>.Shared.Return(rented);
        return result;
    }

    private static int Append(Span<char> buffer, int pos, ReadOnlySpan<char> text)
    {
        text.CopyTo(buffer[pos..]);
        return pos + text.Length;
    }
}
