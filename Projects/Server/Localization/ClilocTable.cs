/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: ClilocTable.cs                                                  *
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
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Server.Buffers;

namespace Server;

/// <summary>
/// One language's cliloc strings in one array:
/// <code>
///   count u32, blobBytes u32
///   ids  i32[count]    strictly ascending
///   ends u32[count]    string i is blob[ends[i-1] (0 for i = 0) .. ends[i])
///   blob               UTF-8, the strings back to back in id order
/// </code>
/// A string is decoded when it is looked up; nothing is kept per entry.
/// </summary>
public sealed class ClilocTable
{
    private const int HeaderBytes = 8;

    /// <summary>Largest payload accepted (the largest client file, Cliloc.jpn, is about 9 MiB decoded).</summary>
    public const int MaxBytes = 256 << 20;

    private readonly byte[] _data;
    private readonly int _count;

    private ClilocTable(byte[] data, int count)
    {
        _data = data;
        _count = count;
    }

    public int Count => _count;

    public int MemoryBytes => _data.Length;

    private ReadOnlySpan<int> Ids => MemoryMarshal.Cast<byte, int>(_data.AsSpan(HeaderBytes, _count * 4));
    private ReadOnlySpan<uint> Ends => MemoryMarshal.Cast<byte, uint>(_data.AsSpan(HeaderBytes + _count * 4, _count * 4));

    public bool Contains(int number) => Ids.BinarySearch(number) >= 0;

    internal int NumberAt(int index) => Ids[index];

    public bool TryGetText(int number, out string text)
    {
        var i = Ids.BinarySearch(number);
        if (i < 0)
        {
            text = null;
            return false;
        }

        var ends = Ends;
        var start = i == 0 ? 0 : ends[i - 1];
        text = Encoding.UTF8.GetString(_data.AsSpan(HeaderBytes + _count * 8 + (int)start, (int)(ends[i] - start)));
        return true;
    }

    /// <summary>A table from a payload in the layout above (taking ownership of it), or null when it is malformed.</summary>
    public static ClilocTable TryParse(byte[] data)
    {
        if (data.Length < HeaderBytes || data.Length > MaxBytes)
        {
            return null;
        }

        var count = BinaryPrimitives.ReadUInt32LittleEndian(data);
        var blob = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4));
        if (count > (uint)(data.Length - HeaderBytes) / 8 || HeaderBytes + count * 8UL + blob != (ulong)data.Length)
        {
            return null;
        }

        var table = new ClilocTable(data, (int)count);
        var ids = table.Ids;
        var ends = table.Ends;
        uint previous = 0;
        for (var i = 0; i < ids.Length; i++)
        {
            if (i > 0 && ids[i] <= ids[i - 1] || ends[i] < previous || ends[i] > blob)
            {
                return null;
            }

            previous = ends[i];
        }

        return previous == blob ? table : null;
    }

    /// <summary>
    /// A table from a client <c>Cliloc.*</c> file: BWT-compressed, or raw (int 2, short 1, then records of number i32,
    /// flag u8, length u16, UTF-8 text). A later record of a number wins, as in the client.
    /// </summary>
    public static ClilocTable FromClientFile(string path)
    {
        var file = File.ReadAllBytes(path);
        byte[] data;
        int at;

        if (file.Length >= 6 && BinaryPrimitives.ReadInt32LittleEndian(file) == 2 && BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(4)) == 1)
        {
            data = file;
            at = 6;
        }
        else
        {
            using var ms = new MemoryStream(file, 4, file.Length - 4, false);
            data = BwtDecompress.Decompress(ms, file.Length - 4);
            if (data.Length < 6 || BinaryPrimitives.ReadInt32LittleEndian(data) != 2 || BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(4)) != 1)
            {
                throw new InvalidDataException($"Invalid cliloc header in {path}");
            }

            at = 6;
        }

        // First pass counts the records, second collects (number, start, length).
        var count = 0;
        for (var p = at; p + 7 <= data.Length; count++)
        {
            p += 7 + BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p + 5));
        }

        var records = STArrayPool<(int Number, int Start, int Length)>.Shared.Rent(count);
        try
        {
            var n = 0;
            var sorted = true;
            for (var p = at; p + 7 <= data.Length; n++)
            {
                var number = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(p));
                var length = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p + 5));
                var start = p + 7;
                if (start + length > data.Length)
                {
                    throw new InvalidDataException($"Cliloc record {number} in {path} runs past the end of the file");
                }

                records[n] = (number, start, length);
                sorted &= n == 0 || number > records[n - 1].Number;
                p = start + length;
            }

            var span = records.AsSpan(0, n);
            if (!sorted)
            {
                // Stable by number so the last duplicate stays last.
                var keys = new long[n];
                for (var i = 0; i < n; i++)
                {
                    keys[i] = ((long)span[i].Number << 32) | (uint)i;
                }

                keys.AsSpan().Sort(span);
            }

            return Build(data, span);
        }
        finally
        {
            STArrayPool<(int, int, int)>.Shared.Return(records);
        }
    }

    // records are sorted by number; for a repeated number the last one wins
    private static ClilocTable Build(ReadOnlySpan<byte> source, ReadOnlySpan<(int Number, int Start, int Length)> records)
    {
        var unique = 0;
        long blob = 0;
        for (var i = 0; i < records.Length; i++)
        {
            if (i + 1 < records.Length && records[i + 1].Number == records[i].Number)
            {
                continue;
            }

            unique++;
            blob += records[i].Length;
        }

        var data = GC.AllocateUninitializedArray<byte>(checked(HeaderBytes + unique * 8 + (int)blob));
        BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)unique);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), (uint)blob);
        var ids = MemoryMarshal.Cast<byte, int>(data.AsSpan(HeaderBytes, unique * 4));
        var ends = MemoryMarshal.Cast<byte, uint>(data.AsSpan(HeaderBytes + unique * 4, unique * 4));
        var blobAt = HeaderBytes + unique * 8;

        var j = 0;
        uint end = 0;
        for (var i = 0; i < records.Length; i++)
        {
            if (i + 1 < records.Length && records[i + 1].Number == records[i].Number)
            {
                continue;
            }

            var (number, start, length) = records[i];
            ids[j] = number;
            source.Slice(start, length).CopyTo(data.AsSpan(blobAt + (int)end));
            end += (uint)length;
            ends[j++] = end;
        }

        return new ClilocTable(data, unique);
    }
}
