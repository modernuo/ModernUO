/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackTileData.cs                                               *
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

namespace Server.ClientPacks;

/// <summary>A client pack's <c>tiledata.bin</c>.</summary>
internal static class PackTileData
{
    public static bool TryLoad(LandData[] landTable, ItemData[] itemTable, out string path)
    {
        path = ClientPack.GetFile("tiledata.bin");
        if (path == null)
        {
            return false;
        }

        Read(path, landTable, itemTable);
        return true;
    }

    // tiledata.bin: header, landCount, staticCount, nameBytes, LandTileInfo[0x4000] (20 bytes),
    // StaticTileInfo[0x10000] (32 bytes), then the UTF-8 name table. See the pack format's "Tile data".
    internal static void Read(string path, LandData[] landTable, ItemData[] itemTable)
    {
        const int landEntry = 20;
        const int staticEntry = 32;
        const int maxName = 64;

        var file = File.ReadAllBytes(path);
        var header = PackFormat.ReadHeader(file, PackFormat.MagicTileData, path);
        if (header.Kind != PackFormat.KindRaw)
        {
            throw new InvalidDataException($"{path}: compression kind {header.Kind}, expected 0 (raw)");
        }

        var body = file.AsSpan(PackFormat.HeaderSize);
        var landCount = BinaryPrimitives.ReadInt32LittleEndian(body);
        var staticCount = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
        var nameBytes = BinaryPrimitives.ReadInt32LittleEndian(body[8..]);
        if (landCount != landTable.Length || staticCount != itemTable.Length || nameBytes < 0 ||
            PackFormat.HeaderSize + 12L + (long)landCount * landEntry + (long)staticCount * staticEntry + nameBytes != file.Length)
        {
            throw new InvalidDataException($"{path}: {landCount} land and {staticCount} static entries do not match the file");
        }

        var land = body.Slice(12, landCount * landEntry);
        var statics = body.Slice(12 + land.Length, staticCount * staticEntry);
        var names = new TileData.NameCache();

        string Name(ReadOnlySpan<byte> entry, int at) => ReadName(entry, at, file.AsSpan(file.Length - nameBytes), names, path);

        static string ReadName(ReadOnlySpan<byte> entry, int at, ReadOnlySpan<byte> nameTable, TileData.NameCache names, string path)
        {
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(entry[at..]);
            var length = BinaryPrimitives.ReadUInt16LittleEndian(entry[(at + 4)..]);
            if (length > maxName || offset + (ulong)length > (ulong)nameTable.Length)
            {
                throw new InvalidDataException($"{path}: a tile name lies outside the name table");
            }

            return names.GetUtf8(nameTable.Slice((int)offset, length));
        }

        // flags u64, nameOffset u32, nameLength u16, texId u16, packFlags u16, pad u16
        for (var i = 0; i < landCount; i++)
        {
            var e = land.Slice(i * landEntry, landEntry);
            landTable[i] = new LandData(Name(e, 8), (TileFlag)BinaryPrimitives.ReadUInt64LittleEndian(e));
        }

        // flags u64, count i32, nameOffset u32, nameLength u16, animId u16, hue u16, lightIndex u16, weight u8,
        // layer u8, height u8, pad u8, packFlags u16, pad2 u16.
        // count and lightIndex are the client's reads of the tiledata.mul bytes: count spans misc u16, an unknown byte
        // and quantity; lightIndex spans stacking offset and value.
        for (var i = 0; i < staticCount; i++)
        {
            var e = statics.Slice(i * staticEntry, staticEntry);
            var count = BinaryPrimitives.ReadUInt32LittleEndian(e[8..]);
            var lightIndex = BinaryPrimitives.ReadUInt16LittleEndian(e[22..]);
            itemTable[i] = new ItemData(
                Name(e, 12),
                (TileFlag)BinaryPrimitives.ReadUInt64LittleEndian(e),
                e[24],
                e[25],
                (int)(count & 0xFFFF),
                (int)(count >> 24),
                lightIndex >> 8,
                e[26]
            );
        }
    }
}
