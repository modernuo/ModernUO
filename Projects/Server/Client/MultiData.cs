/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: MultiData.cs                                                    *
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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Server.Buffers;
using Server.ClientPacks;
using Server.Compression;
using Server.Logging;

namespace Server;

/// <summary>
/// Multi component lists by multi id. The components of every multi are loaded into one table (from a client pack's
/// multis.bin, MultiCollection.uop or multi.idx/multi.mul); a <see cref="MultiComponentList"/> is built for an id the
/// first time it is asked for, so a shard pays only for the multis it uses.
/// </summary>
public static class MultiData
{
    internal const int MaxMultis = 0x4000;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(MultiData));

    public static string HousingUOPPath { get; private set; }
    public static UOPEntry HousingEntry { get; private set; }

    private static MultiTileEntry[] _entries = [];

    // Per multi id: the first entry and the count; a count of 0 is no such multi.
    private static readonly (int Start, int Count)[] _index = new (int, int)[MaxMultis];
    private static readonly MultiComponentList[] _components = new MultiComponentList[MaxMultis];

    public static void Configure()
    {
        var multiUOPPath = Core.FindDataFile("MultiCollection.uop", false);

        if (PackMultis.TryLoad(out var entries, out var index))
        {
            SetEntries(entries, index);
            if (multiUOPPath != null)
            {
                LoadHousingEntry(multiUOPPath);
            }

            return;
        }

        if (multiUOPPath != null)
        {
            LoadUOP(multiUOPPath);
            return;
        }

        // OSI Client 7.0.9.0+ uses 64bit tiledata flags
        var postHSMulFormat = ServerConfiguration.GetSetting(
            "maps.enablePostHSMultiComponentFormat",
            UOClient.ServerClientVersion == null || UOClient.ServerClientVersion >= ClientVersion.Version7090
        );

        LoadMul(postHSMulFormat);
    }

    public static MultiComponentList GetComponents(int multiID)
    {
        var id = multiID & 0x3FFF;
        var components = _components[id];
        if (components != null)
        {
            return components;
        }

        var (start, count) = _index[id];
        if (count == 0)
        {
            return MultiComponentList.Empty;
        }

        return _components[id] = MultiComponentList.FromEntries(_entries.AsSpan(start, count));
    }

    /// <summary>
    /// Registers a footprint without multi files, for hosts that generate their own (tests).
    /// </summary>
    internal static void SetComponents(int multiID, MultiComponentList components) =>
        _components[multiID & 0x3FFF] = components;

    private static void SetEntries(List<MultiTileEntry> entries, (int Start, int Count)[] index)
    {
        _entries = entries.ToArray();
        Array.Copy(index, _index, MaxMultis);
        Array.Clear(_components);
    }

    private static Dictionary<int, UOPEntry> ReadUOPIndexes(string path, out UOPEntry housing)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        var housingHash = UOPFiles.HashLittle2("build/multicollection/housing.bin");
        var additionalHashes = new Dictionary<ulong, UOPEntry> { [housingHash] = default };
        var entries = UOPFiles.ReadUOPIndexes(stream, ".bin", 0x10000, 4, 6, additionalHashes);
        housing = additionalHashes[housingHash];
        return entries;
    }

    private static void LoadHousingEntry(string path)
    {
        ReadUOPIndexes(path, out var housing);
        if (housing.Size > 0)
        {
            HousingUOPPath = path;
            HousingEntry = housing;
        }
    }

    private static void LoadUOP(string path)
    {
        var uopEntries = ReadUOPIndexes(path, out var housing);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        List<MultiTileEntry> entries = [];
        var index = new (int, int)[MaxMultis];
        byte[] stored = null;
        byte[] unpacked = null;

        try
        {
            foreach (var (i, entry) in uopEntries)
            {
                if (i >= MaxMultis)
                {
                    continue;
                }

                var storedSize = entry.Compressed ? entry.CompressedSize : entry.Size;
                if (stored == null || stored.Length < storedSize)
                {
                    if (stored != null)
                    {
                        STArrayPool<byte>.Shared.Return(stored);
                    }

                    stored = STArrayPool<byte>.Shared.Rent(storedSize);
                }

                stream.Seek(entry.Offset, SeekOrigin.Begin);
                stream.ReadExactly(stored.AsSpan(0, storedSize));

                Span<byte> data;
                if (entry.Compressed)
                {
                    if (unpacked == null || unpacked.Length < entry.Size)
                    {
                        if (unpacked != null)
                        {
                            STArrayPool<byte>.Shared.Return(unpacked);
                        }

                        unpacked = STArrayPool<byte>.Shared.Rent(entry.Size);
                    }

                    var dest = unpacked.AsSpan(0, entry.Size);
                    if (Deflate.Standard.Unpack(dest, stored.AsSpan(0, storedSize), out var bytesDecompressed) != IGzipResult.Success
                        || bytesDecompressed != entry.Size)
                    {
                        throw new FileLoadException($"Error loading file {path}. Failed to unpack entry {i}.");
                    }

                    data = dest;
                }
                else
                {
                    data = stored.AsSpan(0, storedSize);
                }

                var reader = new SpanReader(data);

                reader.Seek(4, SeekOrigin.Begin); // Skip the first 4 bytes
                var count = reader.ReadUInt32LE();
                var start = entries.Count;

                for (uint t = 0; t < count; t++)
                {
                    var itemId = reader.ReadUInt16LE();
                    var x = reader.ReadInt16LE();
                    var y = reader.ReadInt16LE();
                    var z = reader.ReadInt16LE();
                    var flagValue = reader.ReadUInt16LE();

                    // The client hides a component whose low flag byte is set; the high byte only stops it taking the multi's hue.
                    var tileFlag = (flagValue & 0xFF) != 0 ? TileFlag.None : TileFlag.Background;

                    var clilocsCount = reader.ReadUInt32LE();
                    var skip = (int)Math.Min(clilocsCount, int.MaxValue) * 4; // bypass binary block
                    reader.Seek(skip, SeekOrigin.Current);

                    entries.Add(new MultiTileEntry(itemId, x, y, z, tileFlag));
                }

                index[i] = (start, entries.Count - start);
            }
        }
        finally
        {
            if (stored != null)
            {
                STArrayPool<byte>.Shared.Return(stored);
            }

            if (unpacked != null)
            {
                STArrayPool<byte>.Shared.Return(unpacked);
            }
        }

        SetEntries(entries, index);

        if (housing.Size > 0)
        {
            HousingUOPPath = path;
            HousingEntry = housing;
        }
    }

    private static void LoadMul(bool postHSMulFormat)
    {
        var idx = File.ReadAllBytes(Core.FindDataFile("multi.idx"));
        var mul = File.ReadAllBytes(Core.FindDataFile("multi.mul"));
        var entrySize = postHSMulFormat ? 16 : 12;

        List<MultiTileEntry> entries = [];
        var index = new (int, int)[MaxMultis];
        var count = Math.Min(idx.Length / 12, MaxMultis);
        for (var i = 0; i < count; i++)
        {
            var lookup = BinaryPrimitives.ReadInt32LittleEndian(idx.AsSpan(i * 12));
            var length = BinaryPrimitives.ReadInt32LittleEndian(idx.AsSpan(i * 12 + 4));

            if (lookup < 0 || length <= 0)
            {
                continue;
            }

            var components = length / entrySize;
            if (lookup + (long)components * entrySize > mul.Length)
            {
                logger.Warning("Multi {Id} lies outside multi.mul and will not load", i);
                continue;
            }

            var start = entries.Count;
            for (var c = 0; c < components; c++)
            {
                var e = mul.AsSpan(lookup + c * entrySize, entrySize);
                entries.Add(
                    new MultiTileEntry(
                        BinaryPrimitives.ReadUInt16LittleEndian(e),
                        BinaryPrimitives.ReadInt16LittleEndian(e[2..]),
                        BinaryPrimitives.ReadInt16LittleEndian(e[4..]),
                        BinaryPrimitives.ReadInt16LittleEndian(e[6..]),
                        // Post-HS records append a u32 that only stops the component taking the multi's hue; it is not part of the flags.
                        (TileFlag)BinaryPrimitives.ReadUInt32LittleEndian(e[8..])
                    )
                );
            }

            index[i] = (start, components);
        }

        SetEntries(entries, index);
    }
}

public struct MultiTileEntry
{
    public ushort ItemId { get; set; }
    public short OffsetX { get; set; }
    public short OffsetY { get; set; }
    public short OffsetZ { get; set; }
    public TileFlag Flags { get; set; }

    public MultiTileEntry(ushort itemID, short xOffset, short yOffset, short zOffset, TileFlag flags)
    {
        ItemId = itemID;
        OffsetX = xOffset;
        OffsetY = yOffset;
        OffsetZ = zOffset;
        Flags = flags;
    }
}

public sealed class MultiComponentList
{
    public static readonly MultiComponentList Empty = new();

    private Point2D m_Min, m_Max;

    public MultiComponentList(MultiComponentList toCopy)
    {
        m_Min = toCopy.m_Min;
        m_Max = toCopy.m_Max;

        Center = toCopy.Center;

        Width = toCopy.Width;
        Height = toCopy.Height;

        Tiles = new StaticTile[Width][][];

        for (var x = 0; x < Width; ++x)
        {
            Tiles[x] = new StaticTile[Height][];

            for (var y = 0; y < Height; ++y)
            {
                Tiles[x][y] = new StaticTile[toCopy.Tiles[x][y].Length];

                for (var i = 0; i < Tiles[x][y].Length; ++i)
                {
                    Tiles[x][y][i] = toCopy.Tiles[x][y][i];
                }
            }
        }

        List = new MultiTileEntry[toCopy.List.Length];

        for (var i = 0; i < List.Length; ++i)
        {
            List[i] = toCopy.List[i];
        }
    }

    public MultiComponentList(IGenericReader reader)
    {
        var version = reader.ReadInt();

        m_Min = reader.ReadPoint2D();
        m_Max = reader.ReadPoint2D();
        Center = reader.ReadPoint2D();
        Width = reader.ReadInt();
        Height = reader.ReadInt();

        var length = reader.ReadInt();

        var allTiles = List = new MultiTileEntry[length];

        if (version == 0)
        {
            for (var i = 0; i < length; ++i)
            {
                int id = reader.ReadShort();
                if (id >= 0x4000)
                {
                    id -= 0x4000;
                }

                allTiles[i].ItemId = (ushort)id;
                allTiles[i].OffsetX = reader.ReadShort();
                allTiles[i].OffsetY = reader.ReadShort();
                allTiles[i].OffsetZ = reader.ReadShort();
                allTiles[i].Flags = (TileFlag)reader.ReadInt();
            }
        }
        else
        {
            for (var i = 0; i < length; ++i)
            {
                allTiles[i].ItemId = reader.ReadUShort();
                allTiles[i].OffsetX = reader.ReadShort();
                allTiles[i].OffsetY = reader.ReadShort();
                allTiles[i].OffsetZ = reader.ReadShort();
                allTiles[i].Flags = (TileFlag)reader.ReadInt();
            }
        }

        Tiles = BuildTiles(allTiles, Center, Width, Height);
    }

    public MultiComponentList(List<MultiTileEntry> list) : this(CollectionsMarshal.AsSpan(list), true)
    {
    }

    public static MultiComponentList FromEntries(ReadOnlySpan<MultiTileEntry> entries) => new(entries, true);

    /// <summary>
    /// A footprint from its entries. The first entry and every entry with flags count; an entry without flags after
    /// the first is a fixture that takes no space.
    /// </summary>
    private MultiComponentList(ReadOnlySpan<MultiTileEntry> entries, bool _)
    {
        List = entries.ToArray();

        for (var i = 0; i < entries.Length; ++i)
        {
            ref readonly var e = ref entries[i];

            if (i == 0 || e.Flags != 0)
            {
                if (e.OffsetX < m_Min.m_X)
                {
                    m_Min.m_X = e.OffsetX;
                }

                if (e.OffsetY < m_Min.m_Y)
                {
                    m_Min.m_Y = e.OffsetY;
                }

                if (e.OffsetX > m_Max.m_X)
                {
                    m_Max.m_X = e.OffsetX;
                }

                if (e.OffsetY > m_Max.m_Y)
                {
                    m_Max.m_Y = e.OffsetY;
                }
            }
        }

        Center = new Point2D(-m_Min.m_X, -m_Min.m_Y);
        Width = m_Max.m_X - m_Min.m_X + 1;
        Height = m_Max.m_Y - m_Min.m_Y + 1;
        Tiles = BuildTiles(entries, Center, Width, Height);
    }

    // [x][y] cell arrays of the entries that count (see the span constructor), in entry order; empty cells share one array.
    private static StaticTile[][][] BuildTiles(ReadOnlySpan<MultiTileEntry> entries, Point2D center, int width, int height)
    {
        var counts = new int[width * height];
        for (var i = 0; i < entries.Length; ++i)
        {
            ref readonly var e = ref entries[i];
            if (i == 0 || e.Flags != 0)
            {
                counts[(e.OffsetX + center.m_X) * height + e.OffsetY + center.m_Y]++;
            }
        }

        var tiles = new StaticTile[width][][];
        for (var x = 0; x < width; ++x)
        {
            var column = tiles[x] = new StaticTile[height][];
            for (var y = 0; y < height; ++y)
            {
                var n = counts[x * height + y];
                column[y] = n == 0 ? [] : new StaticTile[n];
                counts[x * height + y] = 0;
            }
        }

        for (var i = 0; i < entries.Length; ++i)
        {
            ref readonly var e = ref entries[i];
            if (i == 0 || e.Flags != 0)
            {
                var x = e.OffsetX + center.m_X;
                var y = e.OffsetY + center.m_Y;
                tiles[x][y][counts[x * height + y]++] = new StaticTile(e.ItemId, (sbyte)e.OffsetZ);
            }
        }

        return tiles;
    }

    private MultiComponentList()
    {
        Tiles = Array.Empty<StaticTile[][]>();
        List = Array.Empty<MultiTileEntry>();
    }

    public Point2D Min => m_Min;
    public Point2D Max => m_Max;

    public Point2D Center { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public StaticTile[][][] Tiles { get; private set; }

    public MultiTileEntry[] List { get; private set; }

    public void Add(int itemID, int x, int y, int z)
    {
        var vx = x + Center.m_X;
        var vy = y + Center.m_Y;

        if (vx >= 0 && vx < Width && vy >= 0 && vy < Height)
        {
            var oldTiles = Tiles[vx][vy];

            for (var i = oldTiles.Length - 1; i >= 0; --i)
            {
                var data = TileData.ItemTable[itemID & TileData.MaxItemValue];

                if (oldTiles[i].Z == z && oldTiles[i].Height > 0 == data.Height > 0)
                {
                    var newIsRoof = (data.Flags & TileFlag.Roof) != 0;
                    var oldIsRoof =
                        (TileData.ItemTable[oldTiles[i].ID & TileData.MaxItemValue].Flags & TileFlag.Roof) != 0;

                    if (newIsRoof == oldIsRoof)
                    {
                        Remove(oldTiles[i].ID, x, y, z);
                    }
                }
            }

            oldTiles = Tiles[vx][vy];

            var newTiles = new StaticTile[oldTiles.Length + 1];
            Array.Copy(oldTiles, newTiles, oldTiles.Length);

            newTiles[^1] = new StaticTile((ushort)itemID, (sbyte)z);

            Tiles[vx][vy] = newTiles;

            var oldList = List;
            var newList = new MultiTileEntry[oldList.Length + 1];

            for (var i = 0; i < oldList.Length; ++i)
            {
                newList[i] = oldList[i];
            }

            newList[oldList.Length] = new MultiTileEntry(
                (ushort)itemID,
                (short)x,
                (short)y,
                (short)z,
                TileFlag.Background
            );

            List = newList;

            if (x < m_Min.m_X)
            {
                m_Min.m_X = x;
            }

            if (y < m_Min.m_Y)
            {
                m_Min.m_Y = y;
            }

            if (x > m_Max.m_X)
            {
                m_Max.m_X = x;
            }

            if (y > m_Max.m_Y)
            {
                m_Max.m_Y = y;
            }
        }
    }

    public void RemoveXYZH(int x, int y, int z, int minHeight)
    {
        var vx = x + Center.m_X;
        var vy = y + Center.m_Y;

        if (vx >= 0 && vx < Width && vy >= 0 && vy < Height)
        {
            var oldTiles = Tiles[vx][vy];

            for (var i = 0; i < oldTiles.Length; ++i)
            {
                var tile = oldTiles[i];

                if (tile.Z == z && tile.Height >= minHeight)
                {
                    var newTiles = new StaticTile[oldTiles.Length - 1];
                    Array.Copy(oldTiles, newTiles, i);
                    Array.Copy(oldTiles, i + 1, newTiles, i, oldTiles.Length - i - 1);

                    Tiles[vx][vy] = newTiles;

                    break;
                }
            }

            var oldList = List;

            for (var i = 0; i < oldList.Length; ++i)
            {
                var tile = oldList[i];

                if (tile.OffsetX == (short)x && tile.OffsetY == (short)y && tile.OffsetZ == (short)z &&
                    TileData.ItemTable[tile.ItemId & TileData.MaxItemValue].Height >= minHeight)
                {
                    var newList = new MultiTileEntry[oldList.Length - 1];
                    Array.Copy(oldList, newList, i);
                    Array.Copy(oldList, i + 1, newList, i, oldList.Length - i - 1);

                    List = newList;

                    break;
                }
            }
        }
    }

    public void Remove(int itemID, int x, int y, int z)
    {
        var vx = x + Center.m_X;
        var vy = y + Center.m_Y;

        if (vx >= 0 && vx < Width && vy >= 0 && vy < Height)
        {
            var oldTiles = Tiles[vx][vy];

            for (var i = 0; i < oldTiles.Length; ++i)
            {
                var tile = oldTiles[i];

                if (tile.ID == itemID && tile.Z == z)
                {
                    var newTiles = new StaticTile[oldTiles.Length - 1];
                    Array.Copy(oldTiles, newTiles, i);
                    Array.Copy(oldTiles, i + 1, newTiles, i, oldTiles.Length - i - 1);

                    Tiles[vx][vy] = newTiles;

                    break;
                }
            }

            var oldList = List;

            for (var i = 0; i < oldList.Length; ++i)
            {
                var tile = oldList[i];

                if (tile.ItemId == itemID && tile.OffsetX == (short)x && tile.OffsetY == (short)y &&
                    tile.OffsetZ == (short)z)
                {
                    var newList = new MultiTileEntry[oldList.Length - 1];
                    Array.Copy(oldList, newList, i);
                    Array.Copy(oldList, i + 1, newList, i, oldList.Length - i - 1);

                    List = newList;

                    break;
                }
            }
        }
    }

    public void Resize(int newWidth, int newHeight)
    {
        int oldWidth = Width, oldHeight = Height;
        var oldTiles = Tiles;

        var totalLength = 0;

        var newTiles = new StaticTile[newWidth][][];

        for (var x = 0; x < newWidth; ++x)
        {
            newTiles[x] = new StaticTile[newHeight][];

            for (var y = 0; y < newHeight; ++y)
            {
                if (x < oldWidth && y < oldHeight)
                {
                    newTiles[x][y] = oldTiles[x][y];
                }
                else
                {
                    newTiles[x][y] = Array.Empty<StaticTile>();
                }

                totalLength += newTiles[x][y].Length;
            }
        }

        Tiles = newTiles;
        List = new MultiTileEntry[totalLength];
        Width = newWidth;
        Height = newHeight;

        m_Min = Point2D.Zero;
        m_Max = Point2D.Zero;

        var index = 0;

        for (var x = 0; x < newWidth; ++x)
        {
            for (var y = 0; y < newHeight; ++y)
            {
                var tiles = newTiles[x][y];

                for (var i = 0; i < tiles.Length; ++i)
                {
                    var tile = tiles[i];

                    var vx = x - Center.X;
                    var vy = y - Center.Y;

                    if (vx < m_Min.m_X)
                    {
                        m_Min.m_X = vx;
                    }

                    if (vy < m_Min.m_Y)
                    {
                        m_Min.m_Y = vy;
                    }

                    if (vx > m_Max.m_X)
                    {
                        m_Max.m_X = vx;
                    }

                    if (vy > m_Max.m_Y)
                    {
                        m_Max.m_Y = vy;
                    }

                    List[index++] = new MultiTileEntry(
                        (ushort)tile.ID,
                        (short)vx,
                        (short)vy,
                        (short)tile.Z,
                        TileFlag.Background
                    );
                }
            }
        }
    }

    public void Serialize(IGenericWriter writer)
    {
        writer.Write(1); // version;

        writer.Write(m_Min);
        writer.Write(m_Max);
        writer.Write(Center);

        writer.Write(Width);
        writer.Write(Height);

        writer.Write(List.Length);

        for (var i = 0; i < List.Length; ++i)
        {
            var ent = List[i];

            writer.Write(ent.ItemId);
            writer.Write(ent.OffsetX);
            writer.Write(ent.OffsetY);
            writer.Write(ent.OffsetZ);
            writer.Write((int)ent.Flags);
        }
    }
}
