/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: MulMapSource.cs                                                 *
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
using System.Collections.Generic;
using System.IO;
using System.IO.Hashing;
using System.Runtime.CompilerServices;
using Server.Logging;

namespace Server;

/// <summary>
/// map#.mul or map#LegacyMUL.uop, staidx#.mul and statics#.mul. Land is read in place from the mapped map file; the
/// statics of a region are copied into a <see cref="StaticRegion"/> on first use.
/// </summary>
internal sealed unsafe class MulMapSource : MapSource
{
    private const int LandBlockSize = 196;
    private const int UopChunkShift = 12;
    private const int UopBlocksPerChunk = 1 << UopChunkShift;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(MulMapSource));
    internal static readonly LandTile[] InvalidLandBlock = new LandTile[64];

    private readonly ReadOnlyMappedFile _map;
    private readonly ReadOnlyMappedFile _index;
    private readonly ReadOnlyMappedFile _statics;

    // Land by 4096-block chunk, the unit map UOPs are addressed in; a .mul map is cut into the same chunks.
    private readonly struct LandChunk(byte* first, int blocks)
    {
        public readonly byte* First = first; // the chunk's first block, past its 4-byte header
        public readonly int Blocks = blocks; // whole blocks the file holds for this chunk
    }

    private readonly LandChunk[] _landChunks;
    private readonly int _regionsY;
    private readonly StaticRegion[] _regions;

    // Regions of an earlier season. They are not in _regions, so the next use refills their arrays instead of making new ones.
    private readonly StaticRegion[] _staleRegions;
    private ulong _fingerprint;
    private bool _fingerprinted;
    private long _loadedStaticBytes;

    private MulMapSource(int blockWidth, int blockHeight, ReadOnlyMappedFile map, UOPEntry[] uopChunks, ReadOnlyMappedFile index, ReadOnlyMappedFile statics)
        : base(blockWidth, blockHeight)
    {
        _map = map;
        _landChunks = BuildLandChunks(map, uopChunks, blockWidth * blockHeight);
        _index = index;
        _statics = statics;
        _regionsY = (blockHeight + RegionBlocks - 1) >> RegionShift;
        _regions = new StaticRegion[((blockWidth + RegionBlocks - 1) >> RegionShift) * _regionsY];
        _staleRegions = new StaticRegion[_regions.Length];
    }

    private static LandChunk[] BuildLandChunks(ReadOnlyMappedFile map, UOPEntry[] uopChunks, int blocks)
    {
        if (map == null)
        {
            return [];
        }

        var chunks = new LandChunk[(blocks + UopBlocksPerChunk - 1) >> UopChunkShift];
        for (var i = 0; i < chunks.Length; i++)
        {
            long offset, size;
            if (uopChunks == null)
            {
                offset = (long)i * UopBlocksPerChunk * LandBlockSize;
                size = map.Length - offset;
            }
            else if (i < uopChunks.Length && uopChunks[i].Offset != 0)
            {
                offset = uopChunks[i].Offset;
                size = Math.Min(uopChunks[i].Size, map.Length - offset);
            }
            else
            {
                continue;
            }

            var whole = (int)Math.Clamp(size / LandBlockSize, 0, Math.Min(UopBlocksPerChunk, blocks - i * UopBlocksPerChunk));
            if (whole > 0)
            {
                chunks[i] = new LandChunk(map.Pointer + offset + 4, whole);
            }
        }

        return chunks;
    }

    public bool HasLand => _map != null;
    public bool HasStatics => _index != null && _statics != null;

    public override string Description => _map?.Path ?? _statics?.Path ?? "(none)";

    public override long LoadedStaticBytes => _loadedStaticBytes;

    /// <summary>The files for map file index <paramref name="fileIndex"/>, or null when none of them exist.</summary>
    public static MulMapSource Open(int fileIndex, int blockWidth, int blockHeight)
    {
        ReadOnlyMappedFile map = null;
        UOPEntry[] uopChunks = null;

        var mapPath = Core.FindDataFile($"map{fileIndex}.mul", false);
        if (mapPath != null)
        {
            map = ReadOnlyMappedFile.Open(mapPath);
        }
        else
        {
            mapPath = Core.FindDataFile($"map{fileIndex}LegacyMUL.uop", false);
            if (mapPath != null)
            {
                using (var stream = new FileStream(mapPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    uopChunks = BuildMapChunks(UOPFiles.ReadUOPIndexes(stream, ".dat", 0x14000, 5), mapPath);
                }

                map = ReadOnlyMappedFile.Open(mapPath);
            }
            else
            {
                logger.Warning("{File} was not found.", $"map{fileIndex}.mul");
            }
        }

        var indexPath = Core.FindDataFile($"staidx{fileIndex}.mul", false);
        if (indexPath == null)
        {
            logger.Warning("{File} was not found.", $"staidx{fileIndex}.mul");
        }

        var staticsPath = Core.FindDataFile($"statics{fileIndex}.mul", false);
        if (staticsPath == null)
        {
            logger.Warning("{File} was not found.", $"statics{fileIndex}.mul");
        }

        var index = indexPath != null ? ReadOnlyMappedFile.Open(indexPath) : null;
        var statics = staticsPath != null ? ReadOnlyMappedFile.Open(staticsPath) : null;

        if (map == null && (index == null || statics == null))
        {
            map?.Dispose();
            index?.Dispose();
            statics?.Dispose();
            return null;
        }

        return new MulMapSource(blockWidth, blockHeight, map, uopChunks, index, statics);
    }

    // A land block's first tile, or null when the files do not hold the block.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private LandTile* LandBlock(int bx, int by)
    {
        var block = bx * BlockHeight + by;
        var chunks = _landChunks;
        var chunk = block >> UopChunkShift;
        if ((uint)chunk < (uint)chunks.Length)
        {
            ref readonly var c = ref chunks[chunk];
            var inChunk = block & (UopBlocksPerChunk - 1);
            if (inChunk < c.Blocks)
            {
                return (LandTile*)(c.First + (long)inChunk * LandBlockSize);
            }
        }

        return null;
    }

    public override LandTile GetLandTile(int x, int y)
    {
        var block = LandBlock(x >> 3, y >> 3);
        return block == null ? default : block[((y & 7) << 3) + (x & 7)];
    }

    public override ReadOnlySpan<LandTile> GetLandBlock(int bx, int by)
    {
        var block = LandBlock(bx, by);
        return block == null ? InvalidLandBlock : new ReadOnlySpan<LandTile>(block, 64);
    }

    public override StaticTile[] GetStatics(int x, int y, out int start, out int end)
    {
        int bx = x >> 3, by = y >> 3;
        var region = Region(bx >> RegionShift, by >> RegionShift);
        return region.GetCell(LocalBlock(bx, by), x & 7, y & 7, out start, out end);
    }

    public override ReadOnlySpan<StaticTile> GetBlockStatics(int bx, int by) =>
        HasStatics ? BlockStatics(bx, by) : default;

    protected override void OnSeasonChanged()
    {
        for (var i = 0; i < _regions.Length; i++)
        {
            if (_regions[i] != null)
            {
                _staleRegions[i] = _regions[i];
                _regions[i] = null;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int LocalBlock(int bx, int by) => ((bx & (RegionBlocks - 1)) << RegionShift) | (by & (RegionBlocks - 1));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private StaticRegion Region(int rx, int ry) => _regions[rx * _regionsY + ry] ?? LoadRegion(rx, ry);

    private StaticRegion LoadRegion(int rx, int ry)
    {
        StaticRegion region;
        if (!HasStatics)
        {
            region = StaticRegion.Empty;
        }
        else
        {
            int x0 = rx << RegionShift, y0 = ry << RegionShift;
            int x1 = Math.Min(x0 + RegionBlocks, BlockWidth), y1 = Math.Min(y0 + RegionBlocks, BlockHeight);

            region = _staleRegions[rx * _regionsY + ry];
            if (region != null)
            {
                _staleRegions[rx * _regionsY + ry] = null;
                FillSeason(region, x0, y0, x1, y1);
                return _regions[rx * _regionsY + ry] = region;
            }

            var total = 0;
            for (var bx = x0; bx < x1; bx++)
            {
                for (var by = y0; by < y1; by++)
                {
                    total += BlockStatics(bx, by).Length;
                }
            }

            var builder = new StaticRegion.Builder(RegionBlocks * RegionBlocks, total);
            for (var bx = x0; bx < x0 + RegionBlocks; bx++)
            {
                for (var by = y0; by < y0 + RegionBlocks; by++)
                {
                    builder.Add(bx < x1 && by < y1 ? BlockStatics(bx, by) : default);
                }
            }

            region = builder.Build();
            _loadedStaticBytes += region.MemoryBytes;

            if (SeasonalStatics.ChangesBlocking(Season))
            {
                FillSeason(region, x0, y0, x1, y1);
            }
        }

        return _regions[rx * _regionsY + ry] = region;
    }

    private void FillSeason(StaticRegion region, int x0, int y0, int x1, int y1)
    {
        for (var bx = x0; bx < x1; bx++)
        {
            var shown = SeasonalStatics.GetBlocking(Season, bx << 3);
            for (var by = y0; by < y1; by++)
            {
                region.Refill(LocalBlock(bx, by), BlockStatics(bx, by), shown);
            }
        }
    }

    // A block's statics in the mapped statics file, as staidx locates them; empty when the entry is out of the file.
    private ReadOnlySpan<StaticTile> BlockStatics(int bx, int by)
    {
        var entry = ((long)bx * BlockHeight + by) * 12;
        if (entry + 12 > _index.Length)
        {
            return default;
        }

        var lookup = Unsafe.ReadUnaligned<int>(_index.Pointer + entry);
        var length = Unsafe.ReadUnaligned<int>(_index.Pointer + entry + 4);

        // A length that is not a multiple of 7 keeps its whole records only.
        var count = length / 7;
        if (lookup < 0 || count <= 0 || lookup + (long)count * 7 > _statics.Length)
        {
            return default;
        }

        return new ReadOnlySpan<StaticTile>(_statics.Pointer + lookup, count);
    }

    /// <summary>
    /// XxHash3 over the bytes of the map, staidx and statics files. The .mul format has no CRC of its own and map
    /// editors rewrite these files in place, so hashing the bytes is the only way to notice an edit.
    /// </summary>
    public override ulong Fingerprint
    {
        get
        {
            if (!_fingerprinted)
            {
                var hasher = HashUtility.CreateXxHash3();
                Append(hasher, _map);
                Append(hasher, _index);
                Append(hasher, _statics);
                _fingerprint = hasher.GetCurrentHashAsUInt64();
                _fingerprinted = true;
            }

            return _fingerprint;
        }
    }

    private static void Append(XxHash3 hasher, ReadOnlyMappedFile file)
    {
        if (file == null)
        {
            return;
        }

        const int chunk = 1 << 30;
        for (long at = 0; at < file.Length; at += chunk)
        {
            hasher.Append(file.Span(at, (int)Math.Min(chunk, file.Length - at)));
        }
    }

    /// <summary>
    /// Places a map UOP's chunks by the index in their name (<c>build/map#legacymul/########.dat</c>), as clients do.
    /// The first int32 of a chunk is its first block's header, not an order: EA's files store the block number
    /// there, but files from other tools can repeat it.
    /// </summary>
    internal static UOPEntry[] BuildMapChunks(Dictionary<int, UOPEntry> entries, string path = null)
    {
        var length = 0;
        foreach (var index in entries.Keys)
        {
            length = Math.Max(length, index + 1);
        }

        var chunks = new UOPEntry[length];
        foreach (var (index, entry) in entries)
        {
            if (entry.Compressed)
            {
                logger.Warning("Map chunk {Index} in {File} is compressed and will not load.", index, path);
                continue;
            }

            chunks[index] = entry;
        }

        if (entries.Count != length)
        {
            logger.Warning("{File} is missing {Count} map chunks; those blocks will not load.", path, length - entries.Count);
        }

        return chunks;
    }
}
