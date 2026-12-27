/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: PackMapSource.cs                                                *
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
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Server.Buffers;
using Server.Logging;

namespace Server.ClientPacks;

/// <summary>
/// A client pack facet (<c>map/&lt;facet&gt;/r_&lt;rx&gt;_&lt;ry&gt;.bin</c>). A region is decoded on first use into
/// server tiles (3-byte land, 7-byte statics indexed by cell). An overlay facet (pack revision 1.7) holds only the
/// blocks that differ from its base facet and reads the rest from the base's regions, so Trammel costs little more
/// than its differences once Felucca is loaded.
/// </summary>
internal sealed class PackMapSource : MapSource
{
    private const ushort Inherit = 0xFFFF;
    private const ushort Absent = 0xFFFE;
    private const int LandCellSize = 4;
    private const int StaticCellSize = 8;
    private const int RecordHead = 64 * LandCellSize + 4;
    private const int RegionHeaderSize = 12;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(PackMapSource));

    private readonly PackFacet _facet;
    private readonly PackMapSource _base;
    private readonly PackRegion[] _regions;
    private ulong _fingerprint;
    private bool _fingerprinted;
    private long _loadedStaticBytes;

    private PackMapSource(PackFacet facet, PackMapSource baseSource) : base(facet.BlocksX, facet.BlocksY)
    {
        _facet = facet;
        _base = baseSource;
        _regions = new PackRegion[facet.RegionsX * facet.RegionsY];
    }

    public override string Description => $"{ClientPack.Root}/{_facet.Directory}";

    public override long LoadedStaticBytes => _loadedStaticBytes;

    public static PackMapSource Open(PackFacet facet)
    {
        if (facet.RegionBlocks != RegionBlocks)
        {
            logger.Error(
                "Client pack facet {Facet} uses {Blocks}-block regions; this server reads {Expected}-block regions",
                facet.Index,
                facet.RegionBlocks,
                RegionBlocks
            );
            return null;
        }

        PackMapSource baseSource = null;
        if (facet.Base >= 0)
        {
            if (!ClientPack.TryGetFacet(facet.Base, out var baseFacet))
            {
                return null;
            }

            baseSource = GetOrCreate(Key(baseFacet), () => Open(baseFacet)) as PackMapSource;
            if (baseSource == null)
            {
                return null;
            }
        }

        return new PackMapSource(facet, baseSource);
    }

    /// <summary>The pack's source for map file <paramref name="fileIndex"/>, or null when the pack has no usable facet for it.</summary>
    public static MapSource TryOpen(int fileIndex, int blockWidth, int blockHeight)
    {
        if (!ClientPack.TryGetFacet(fileIndex, out var facet))
        {
            return null;
        }

        // A larger pack facet is fine (a pre-6000 map reads the west of a later Felucca); a smaller one is not.
        if (facet.BlocksX < blockWidth || facet.BlocksY < blockHeight)
        {
            logger.Warning(
                "Client pack facet {Facet} is {PackWidth}x{PackHeight} blocks, smaller than the {Width}x{Height} map; using the map files",
                fileIndex,
                facet.BlocksX,
                facet.BlocksY,
                blockWidth,
                blockHeight
            );
            return null;
        }

        return GetOrCreate(Key(facet), () => Open(facet));
    }

    public static string Key(PackFacet facet) => $"pack:{ClientPack.Root}:{facet.Index}";

    private sealed class PackRegion
    {
        // Per local block (bx << 6 | by): its own block number, Inherit (the base's same block) or Absent.
        public ushort[] Blocks;
        public LandTile[] Land;
        public StaticRegion Statics;
        public PackRegion Base;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int LocalBlock(int bx, int by) => ((bx & (RegionBlocks - 1)) << RegionShift) | (by & (RegionBlocks - 1));

    // The region holding block (bx, by)'s data, and its own block number there; -1 when the block is absent.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PackRegion Resolve(int bx, int by, out int own)
    {
        var rx = bx >> RegionShift;
        var ry = by >> RegionShift;
        var region = _regions[ry * _facet.RegionsX + rx] ?? LoadRegion(rx, ry);
        var local = LocalBlock(bx, by);
        own = region.Blocks[local];
        if (own == Inherit)
        {
            region = region.Base;
            own = region.Blocks[local];
        }

        if (own == Absent)
        {
            own = -1;
        }

        return region;
    }

    public override LandTile GetLandTile(int x, int y)
    {
        var region = Resolve(x >> 3, y >> 3, out var own);
        return own < 0 ? default : region.Land[(own << 6) + ((y & 7) << 3) + (x & 7)];
    }

    public override ReadOnlySpan<LandTile> GetLandBlock(int bx, int by)
    {
        var region = Resolve(bx, by, out var own);
        return own < 0 ? MulMapSource.InvalidLandBlock : region.Land.AsSpan(own << 6, 64);
    }

    public override StaticTile[] GetStatics(int x, int y, out int start, out int end)
    {
        var region = Resolve(x >> 3, y >> 3, out var own);
        if (own < 0)
        {
            start = end = 0;
            return [];
        }

        return region.Statics.GetCell(own, x & 7, y & 7, out start, out end);
    }

    public override ReadOnlySpan<StaticTile> GetBlockStatics(int bx, int by)
    {
        var region = Resolve(bx, by, out var own);
        return own < 0 ? default : region.Statics.GetBlock(own);
    }

    private PackRegion LoadRegion(int rx, int ry)
    {
        var slot = ry * _facet.RegionsX + rx;

        PackRegion region;
        if (_base != null && _facet.IsInherited(rx, ry))
        {
            region = _base._regions[slot] ?? _base.LoadRegion(rx, ry);
        }
        else
        {
            region = Read(rx, ry);
        }

        return _regions[slot] = region;
    }

    private PackRegion Read(int rx, int ry)
    {
        var relative = _facet.RegionPath(rx, ry);
        var path = ClientPack.GetFile(relative);
        if (path == null)
        {
            // An overlay region that is not inherited must have a file: missing means a corrupt pack, not empty land.
            throw new InvalidDataException($"Client pack is missing {relative}; convert the pack again");
        }

        var file = File.ReadAllBytes(path);
        var logical = PackFormat.RentLogical(file, PackFormat.MagicRegion, path, out var length);
        try
        {
            return Parse(logical.AsSpan(0, length), rx, ry, path);
        }
        finally
        {
            STArrayPool<byte>.Shared.Return(logical);
        }
    }

    private PackRegion Parse(ReadOnlySpan<byte> logical, int rx, int ry, string path)
    {
        if (logical.Length < PackFormat.HeaderSize + RegionHeaderSize)
        {
            throw new InvalidDataException($"{path}: too short for a region");
        }

        var header = logical.Slice(PackFormat.HeaderSize, RegionHeaderSize);
        var headerRx = MemoryMarshal.Read<ushort>(header[2..]);
        var headerRy = MemoryMarshal.Read<ushort>(header[4..]);
        int blocksW = MemoryMarshal.Read<ushort>(header[6..]);
        int blocksH = MemoryMarshal.Read<ushort>(header[8..]);

        var expectedW = Math.Min(RegionBlocks, BlockWidth - (rx << RegionShift));
        var expectedH = Math.Min(RegionBlocks, BlockHeight - (ry << RegionShift));
        if (headerRx != rx || headerRy != ry || blocksW != expectedW || blocksH != expectedH)
        {
            throw new InvalidDataException($"{path}: region header {headerRx},{headerRy} {blocksW}x{blocksH} does not match its place");
        }

        var tableAt = PackFormat.HeaderSize + RegionHeaderSize;
        var n = blocksW * blocksH;
        if (logical.Length < tableAt + n * 4)
        {
            throw new InvalidDataException($"{path}: block table runs past the end of the file");
        }

        var offsets = MemoryMarshal.Cast<byte, uint>(logical.Slice(tableAt, n * 4));

        var region = new PackRegion { Blocks = new ushort[RegionBlocks * RegionBlocks] };
        region.Blocks.AsSpan().Fill(Absent);

        // Own blocks are numbered in local order, so the static builder sees them in order.
        var own = 0;
        var statics = 0;
        for (var lx = 0; lx < blocksW; lx++)
        {
            for (var ly = 0; ly < blocksH; ly++)
            {
                var offset = offsets[ly * blocksW + lx];
                if (offset == Inherit32)
                {
                    if (_base == null)
                    {
                        throw new InvalidDataException($"{path}: inherit marker in a facet without a base; convert the pack again");
                    }

                    region.Blocks[(lx << RegionShift) | ly] = Inherit;
                    continue;
                }

                if (offset != 0)
                {
                    statics += RecordStatics(logical, offset, path).Length / StaticCellSize;
                }

                region.Blocks[(lx << RegionShift) | ly] = (ushort)own++;
            }
        }

        if (_base != null)
        {
            region.Base = _base._regions[ry * _facet.RegionsX + rx] ?? _base.LoadRegion(rx, ry);
        }

        region.Land = new LandTile[own << 6];
        var builder = new StaticRegion.Builder(own, statics);
        var scratch = STArrayPool<StaticTile>.Shared.Rent(512);
        try
        {
            own = 0;
            for (var lx = 0; lx < blocksW; lx++)
            {
                for (var ly = 0; ly < blocksH; ly++)
                {
                    var offset = offsets[ly * blocksW + lx];
                    if (offset == Inherit32)
                    {
                        continue;
                    }

                    if (offset == 0)
                    {
                        builder.Add(default);
                        own++;
                        continue;
                    }

                    var land = MemoryMarshal.Cast<byte, uint>(logical.Slice((int)offset, 64 * LandCellSize));
                    var dest = region.Land.AsSpan(own << 6, 64);
                    for (var i = 0; i < 64; i++)
                    {
                        var cell = land[i];
                        dest[i] = new LandTile((short)(cell & 0xFFFF), (sbyte)(cell >> 16));
                    }

                    var cells = RecordStatics(logical, offset, path);
                    var count = cells.Length / StaticCellSize;
                    if (scratch.Length < count)
                    {
                        STArrayPool<StaticTile>.Shared.Return(scratch);
                        scratch = STArrayPool<StaticTile>.Shared.Rent(count);
                    }

                    for (var i = 0; i < count; i++)
                    {
                        var c = cells.Slice(i * StaticCellSize, StaticCellSize);
                        scratch[i] = new StaticTile(
                            MemoryMarshal.Read<ushort>(c),
                            c[2],
                            c[3],
                            (sbyte)c[4],
                            MemoryMarshal.Read<short>(c[6..])
                        );
                    }

                    builder.Add(scratch.AsSpan(0, count));
                    own++;
                }
            }
        }
        finally
        {
            STArrayPool<StaticTile>.Shared.Return(scratch);
        }

        region.Statics = builder.Build();
        _loadedStaticBytes += region.Statics.MemoryBytes;
        return region;
    }

    private const uint Inherit32 = 0xFFFFFFFF;

    // A block record: 64 land cells, u16 static count, u16 pad, the statics. Returns the statics' bytes.
    private static ReadOnlySpan<byte> RecordStatics(ReadOnlySpan<byte> logical, uint offset, string path)
    {
        if (offset > (uint)(logical.Length - RecordHead))
        {
            throw new InvalidDataException($"{path}: block record outside the file");
        }

        var count = MemoryMarshal.Read<ushort>(logical[((int)offset + RecordHead - 4)..]);
        var at = (int)offset + RecordHead;
        if (count * StaticCellSize > logical.Length - at)
        {
            throw new InvalidDataException($"{path}: block record outside the file");
        }

        return logical.Slice(at, count * StaticCellSize);
    }

    /// <summary>
    /// A hash of the manifest SHA-256 of every file of the facet (and its base), so no file is read to compute it.
    /// </summary>
    public override ulong Fingerprint
    {
        get
        {
            if (!_fingerprinted)
            {
                var hasher = HashUtility.CreateXxHash3();
                AppendHashes(hasher, _facet.Directory);
                if (_base != null)
                {
                    AppendHashes(hasher, _base._facet.Directory);
                }

                _fingerprint = hasher.GetCurrentHashAsUInt64();
                _fingerprinted = true;
            }

            return _fingerprint;
        }
    }

    private static void AppendHashes(System.IO.Hashing.XxHash3 hasher, string directory)
    {
        var prefix = $"{directory.Replace('\\', '/')}/";
        foreach (var (path, hash) in ClientPack.GetFileHashes(prefix))
        {
            hasher.Append(Encoding.UTF8.GetBytes(path));
            hasher.Append(Encoding.UTF8.GetBytes(hash));
        }
    }
}
