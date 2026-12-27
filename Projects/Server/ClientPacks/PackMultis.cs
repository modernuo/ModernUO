/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackMultis.cs                                                 *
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
using System.Collections.Generic;
using System.IO;

namespace Server.ClientPacks;

/// <summary>A client pack's <c>multis.bin</c>.</summary>
internal static class PackMultis
{
    public static bool TryLoad(out List<MultiTileEntry> entries, out (int Start, int Count)[] index)
    {
        var path = ClientPack.GetFile("multis.bin");
        if (path == null)
        {
            entries = null;
            index = null;
            return false;
        }

        (entries, index) = Read(path);
        return true;
    }

    // multis.bin: header, multiCount i32, componentCount i32, MultiEntry[multiCount] (firstComponent u32,
    // componentCount u32), MultiComponent[componentCount] (graphic u16, x i16, y i16, z i16, flags u16).
    internal static (List<MultiTileEntry> Entries, (int Start, int Count)[] Index) Read(string path)
    {
        const int entrySize = 8;
        const int componentSize = 10;

        var file = File.ReadAllBytes(path);
        var header = PackFormat.ReadHeader(file, PackFormat.MagicMultis, path);
        if (header.Kind != PackFormat.KindRaw)
        {
            throw new InvalidDataException($"{path}: compression kind {header.Kind}, expected 0 (raw)");
        }

        var body = file.AsSpan(PackFormat.HeaderSize);
        var multiCount = BinaryPrimitives.ReadInt32LittleEndian(body);
        var componentCount = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
        if (multiCount < 0 || componentCount < 0 ||
            8L + (long)multiCount * entrySize + (long)componentCount * componentSize != body.Length)
        {
            throw new InvalidDataException($"{path}: {multiCount} multis and {componentCount} components do not match the file");
        }

        var multis = body.Slice(8, multiCount * entrySize);
        var components = body.Slice(8 + multis.Length);

        var entries = new List<MultiTileEntry>(componentCount);
        var index = new (int, int)[MultiData.MaxMultis];
        for (var id = 0; id < Math.Min(multiCount, MultiData.MaxMultis); id++)
        {
            var first = BinaryPrimitives.ReadUInt32LittleEndian(multis[(id * entrySize)..]);
            var count = BinaryPrimitives.ReadUInt32LittleEndian(multis[(id * entrySize + 4)..]);
            if (count == 0)
            {
                continue;
            }

            if (first + (ulong)count > (ulong)componentCount)
            {
                throw new InvalidDataException($"{path}: multi {id} lies outside the component table");
            }

            index[id] = (entries.Count, (int)count);
            for (var i = 0; i < count; i++)
            {
                var c = components.Slice((int)(first + i) * componentSize, componentSize);
                entries.Add(
                    new MultiTileEntry(
                        BinaryPrimitives.ReadUInt16LittleEndian(c),
                        BinaryPrimitives.ReadInt16LittleEndian(c[2..]),
                        BinaryPrimitives.ReadInt16LittleEndian(c[4..]),
                        BinaryPrimitives.ReadInt16LittleEndian(c[6..]),
                        // flags bit 0 = visible: the client's reading of the source flags; a hidden component is a fixture
                        (BinaryPrimitives.ReadUInt16LittleEndian(c[8..]) & 1) != 0 ? TileFlag.Background : TileFlag.None
                    )
                );
            }
        }

        return (entries, index);
    }
}
