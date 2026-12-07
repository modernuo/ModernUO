/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: GumpStringsWriter.cs                                            *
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

namespace Server.Gumps;

/// <summary>
/// Forward-only strings section for a legacy <see cref="Gump"/>. Strings are encoded as they are added and are not
/// deduplicated: clients accept repeated strings, and the section is deflated, so a repeat costs only a little
/// compression time.
/// </summary>
public ref struct GumpStringsWriter
{
    private SpanWriter _writer;

    public GumpStringsWriter(Span<byte> initialBuffer) => _writer = new SpanWriter(initialBuffer, true);

    public int Count { get; private set; }

    public int BytesWritten => _writer.BytesWritten;

    public ReadOnlySpan<byte> Span => _writer.Span;

    /// <summary>
    /// Appends <paramref name="value"/> to the strings section.
    /// </summary>
    /// <returns>The index the layout uses to refer to the string.</returns>
    public int Add(ReadOnlySpan<char> value)
    {
        // The length prefix is a ushort.
        if (value.Length > ushort.MaxValue)
        {
            value = value[..ushort.MaxValue];
        }

        _writer.Write((ushort)value.Length);
        _writer.WriteBigUni(value);

        return Count++;
    }

    public void Dispose() => _writer.Dispose();
}
