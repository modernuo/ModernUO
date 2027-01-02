/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: StaticRegion.cs                                                 *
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
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Server;

/// <summary>
/// The statics of a group of blocks in one array, sorted by block and then by cell (file order kept inside a cell),
/// with a cell table per non-empty block, so a cell's statics are one slice found with three dependent reads. A cell table is 65 offsets from the block's first static (cell c is [t[c], t[c + 1])): bytes when
/// the block holds at most 255 statics (nearly every block), else ushorts. Empty blocks share the zero table at 0.
/// </summary>
internal sealed class StaticRegion
{
    private const int TableLength = 65;

    private static readonly byte[] ZeroTable = new byte[TableLength];

    /// <summary>A region of <see cref="MapSource.RegionBlocks"/> squared blocks with no statics.</summary>
    public static readonly StaticRegion Empty = new(
        [],
        new BlockEntry[MapSource.RegionBlocks * MapSource.RegionBlocks + 1],
        ZeroTable,
        []
    );

    // Start is the block's first static; Table is its cell table in the small tables, or for a large table
    // -(offset + 65) in the large tables. The extra last entry holds the total so block b ends at entry b + 1's Start.
    private struct BlockEntry
    {
        public int Start;
        public int Table;
    }

    private readonly StaticTile[] _tiles;
    private readonly BlockEntry[] _blocks;
    private readonly byte[] _smallEnds;
    private readonly ushort[] _largeEnds;

    private StaticRegion(StaticTile[] tiles, BlockEntry[] blocks, byte[] smallEnds, ushort[] largeEnds)
    {
        _tiles = tiles;
        _blocks = blocks;
        _smallEnds = smallEnds;
        _largeEnds = largeEnds;
    }

    public int BlockCount => _blocks.Length - 1;

    public long MemoryBytes =>
        (long)_tiles.Length * Unsafe.SizeOf<StaticTile>() + _blocks.Length * 8L + _smallEnds.Length + _largeEnds.Length * 2L;

    /// <summary>Cell (<paramref name="cx"/>, <paramref name="cy"/>), each 0..7, of block <paramref name="block"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public StaticTile[] GetCell(int block, int cx, int cy, out int start, out int end)
    {
        // The Builder guarantees every table offset below is in range; only the caller's block is checked.
        var entry = _blocks[block];
        var cell = ((cx & 7) << 3) | (cy & 7);
        if (entry.Table >= 0)
        {
            ref var t = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_smallEnds), entry.Table + cell);
            start = entry.Start + t;
            end = entry.Start + Unsafe.Add(ref t, 1);
        }
        else
        {
            ref var t = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_largeEnds), -entry.Table - TableLength + cell);
            start = entry.Start + t;
            end = entry.Start + Unsafe.Add(ref t, 1);
        }

        return _tiles;
    }

    /// <summary>
    /// Writes <paramref name="block"/>, whose first tile is (<paramref name="x"/>, <paramref name="y"/>), again from its
    /// statics in the file, as <paramref name="season"/> shows them. The file never changes, so every static has its place already and nothing is allocated.
    /// </summary>
    public void Refill(int block, ReadOnlySpan<StaticTile> statics, int season, int x, int y)
    {
        if (statics.Length == 0)
        {
            return;
        }

        var swaps = SeasonalStatics.GetSwaps(season, x);
        Span<int> next = stackalloc int[64];
        for (var c = 0; c < next.Length; c++)
        {
            GetCell(block, c >> 3, c, out next[c], out _);
        }

        for (var i = 0; i < statics.Length; i++)
        {
            var tile = statics[i];
            tile.m_ID = SeasonalStatics.Shown(swaps, tile.m_ID, season, x + (tile.m_X & 7), y + (tile.m_Y & 7));
            _tiles[next[((tile.m_X & 7) << 3) | (tile.m_Y & 7)]++] = tile;
        }
    }

    /// <summary>Every static of <paramref name="block"/>, sorted by cell.</summary>
    public ReadOnlySpan<StaticTile> GetBlock(int block)
    {
        var start = _blocks[block].Start;
        return _tiles.AsSpan(start, _blocks[block + 1].Start - start);
    }

    /// <summary>Collects blocks in index order (<see cref="Add"/> once per block, empty ones included) and builds the region.</summary>
    public ref struct Builder
    {
        private readonly int _blocks;
        private readonly BlockEntry[] _entries;
        private StaticTile[] _tiles;
        private byte[] _smallEnds;
        private ushort[] _largeEnds;
        private int _count;
        private int _block;
        private int _small;
        private int _large;

        public Builder(int blocks, int statics)
        {
            _blocks = blocks;
            _entries = new BlockEntry[blocks + 1];
            _tiles = statics == 0 ? [] : new StaticTile[statics];
            // The shared zero table of empty blocks (every entry's Table starts at 0).
            _smallEnds = new byte[TableLength];
            _small = TableLength;
            _largeEnds = [];
        }

        /// <summary>Adds the next block's statics in file order; cell = (X &amp; 7, Y &amp; 7).</summary>
        public void Add(scoped ReadOnlySpan<StaticTile> statics)
        {
            _entries[_block].Start = _count;

            if (statics.Length == 0)
            {
                _block++;
                return;
            }

            if (_tiles.Length < _count + statics.Length)
            {
                Array.Resize(ref _tiles, Math.Max(_count + statics.Length, _tiles.Length * 2));
            }

            // Stable counting sort by cell, straight into the region array. ends[c + 1] is cell c's end.
            Span<int> ends = stackalloc int[TableLength];
            ends.Clear();
            for (var i = 0; i < statics.Length; i++)
            {
                ref readonly var t = ref statics[i];
                ends[(((t.m_X & 7) << 3) | (t.m_Y & 7)) + 1]++;
            }

            for (var c = 1; c < TableLength; c++)
            {
                ends[c] += ends[c - 1];
            }

            if (statics.Length <= byte.MaxValue)
            {
                EnsureSmall(_small + TableLength);
                _entries[_block].Table = _small;
                for (var c = 0; c < TableLength; c++)
                {
                    _smallEnds[_small + c] = (byte)ends[c];
                }

                _small += TableLength;
            }
            else
            {
                EnsureLarge(_large + TableLength);
                // At most -65 so it can never be read as a small table offset.
                _entries[_block].Table = -(_large + TableLength);
                for (var c = 0; c < TableLength; c++)
                {
                    _largeEnds[_large + c] = (ushort)ends[c];
                }

                _large += TableLength;
            }

            // Walking backwards places each static at its cell's next free slot from the top.
            var dest = _tiles.AsSpan(_count, statics.Length);
            for (var i = statics.Length - 1; i >= 0; i--)
            {
                ref readonly var t = ref statics[i];
                dest[--ends[(((t.m_X & 7) << 3) | (t.m_Y & 7)) + 1]] = t;
            }

            _count += statics.Length;
            _block++;
        }

        public StaticRegion Build()
        {
            for (; _block <= _blocks; _block++)
            {
                _entries[_block].Start = _count;
            }

            if (_count == 0)
            {
                return new StaticRegion([], _entries, ZeroTable, []);
            }

            if (_tiles.Length != _count)
            {
                Array.Resize(ref _tiles, _count);
            }

            if (_smallEnds.Length != _small)
            {
                Array.Resize(ref _smallEnds, _small);
            }

            if (_largeEnds.Length != _large)
            {
                Array.Resize(ref _largeEnds, _large);
            }

            return new StaticRegion(_tiles, _entries, _smallEnds, _largeEnds);
        }

        private void EnsureSmall(int length)
        {
            if (_smallEnds.Length < length)
            {
                Array.Resize(ref _smallEnds, Math.Max(length, _smallEnds.Length * 2));
            }
        }

        private void EnsureLarge(int length)
        {
            if (_largeEnds.Length < length)
            {
                Array.Resize(ref _largeEnds, Math.Max(length, _largeEnds.Length * 2));
            }
        }
    }

    /// <summary>
    /// A block's statics in the shape <see cref="TileMatrix.SetStaticBlock(int,int,StaticTile[][][])"/> takes: [x][y]
    /// arrays, file order kept inside a cell; empty cells share one empty array.
    /// </summary>
    public static StaticTile[][][] ToJagged(ReadOnlySpan<StaticTile> statics)
    {
        Span<int> counts = stackalloc int[64];
        counts.Clear();
        for (var i = 0; i < statics.Length; i++)
        {
            counts[((statics[i].m_X & 7) << 3) | (statics[i].m_Y & 7)]++;
        }

        var block = new StaticTile[8][][];
        for (var x = 0; x < 8; x++)
        {
            var column = block[x] = new StaticTile[8][];
            for (var y = 0; y < 8; y++)
            {
                var n = counts[(x << 3) | y];
                column[y] = n == 0 ? [] : new StaticTile[n];
                counts[(x << 3) | y] = 0;
            }
        }

        for (var i = 0; i < statics.Length; i++)
        {
            ref readonly var t = ref statics[i];
            int x = t.m_X & 7, y = t.m_Y & 7;
            block[x][y][counts[(x << 3) | y]++] = t;
        }

        return block;
    }
}
