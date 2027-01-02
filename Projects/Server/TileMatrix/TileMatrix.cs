/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: TileMatrix.cs                                                   *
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
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Server.Logging;

namespace Server;

/// <summary>
/// A map's land and statics: its data files (<see cref="MapSource"/>, shared by every map on the same files) plus
/// per-block overrides (diff patches, injected test terrain), which win over the files.
/// </summary>
public class TileMatrix
{
    public const int SectorShift = 3;

    private static readonly ILogger logger = LogFactory.GetLogger(typeof(TileMatrix));

    private MapSource _source;
    private readonly string _files;
    private readonly Func<MapSource> _open;

    // The same source when it is MUL/UOP, so the hot lookups call the sealed type directly.
    private MulMapSource _mul;

    // The blocks the source covers, clamped to the map; 0 without a source.
    private readonly int _sourceBlocksX;
    private readonly int _sourceBlocksY;
    private readonly Map _map;
    private readonly StaticTile[][][] _emptyStaticBlock;

    // Overrides, keyed by block (x * BlockHeight + y), with a bit per block so a lookup without one costs a bit test.
    private Dictionary<int, LandTile[]> _landOverrides;
    private Dictionary<int, StaticOverride> _staticOverrides;
    // Blocks that are not simply the source's: overrides, and where the season changes land, blocks it changes or that nothing
    // read yet
    private ulong[] _landIndirect;

    // By block, the ones the season changes. Null where it changes no land.
    private LandTile[][] _seasonalLand;
    private ulong[] _staticOverridden;

    private sealed class StaticOverride(StaticTile[][][] tiles)
    {
        public readonly StaticTile[][][] Tiles = tiles;

        // The cells as the season shows them, made when read. From tells whether the slot in Tiles was written since.
        public (StaticTile[] From, StaticTile[] Shown)[] Seasonal;
    }

    public TileMatrixPatch Patch { get; }
    public int BlockWidth { get; }
    public int BlockHeight { get; }

    /// <summary>
    /// A stable hash of the map, staidx and statics files' bytes, for caches keyed on map data. Computed on first use;
    /// 0 without files.
    /// </summary>
    public ulong MapFilesFingerprint => _source?.Fingerprint ?? 0;

    /// <summary>Where the map data comes from (log and diagnostics), or null for a map without files.</summary>
    public string SourceDescription => _source?.Description;

    /// <summary>Bytes of statics loaded from the files so far; shared with every map on the same files.</summary>
    public long LoadedStaticBytes => _source?.LoadedStaticBytes ?? 0;

    public static bool Pre6000ClientSupport { get; private set; }

    /// <summary>
    /// The shard serves pre-6.0.0 Britannia world data (old Haven map, regions, decorations,
    /// spawns). A shard can pair old map data with a modern client (players ship the old
    /// .mul files themselves) or modern map data with a pre-6.0.0 client — this is
    /// independently configurable and defaults to <see cref="Pre6000ClientSupport"/> so that
    /// stock pre-6.0.0 shards need only the client-era setting.
    /// </summary>
    public static bool Pre6000MapData { get; private set; }

    public static void Configure()
    {
        // Set to true to support < 6.0.0 clients where map0.mul is both Felucca & Trammel
        var isPre6000Trammel = UOClient.ServerClientVersion != null && UOClient.ServerClientVersion < ClientVersion.Version6000;
        Pre6000ClientSupport = ServerConfiguration.GetSetting("maps.enablePre6000Trammel", isPre6000Trammel);
        Pre6000MapData = ServerConfiguration.GetSetting("maps.enablePre6000MapData", Pre6000ClientSupport);
    }

    public TileMatrix(Map owner, int fileIndex, int mapID, int width, int height)
    {
        BlockWidth = width >> SectorShift;
        BlockHeight = height >> SectorShift;
        _map = owner;

        _emptyStaticBlock = new StaticTile[8][][];
        for (var i = 0; i < 8; ++i)
        {
            _emptyStaticBlock[i] = new StaticTile[8][];
            for (var j = 0; j < 8; ++j)
            {
                _emptyStaticBlock[i][j] = [];
            }
        }

        if (fileIndex != 0x7F)
        {
            var mapFileIndex = Pre6000ClientSupport && mapID == 1 ? 0 : fileIndex;
            _files = $"mul:{mapFileIndex}:{BlockWidth}x{BlockHeight}";
            _open = () => MulMapSource.Open(mapFileIndex, BlockWidth, BlockHeight);
            _source = MapSource.Acquire(_files, owner.Season, _open);
            _mul = _source as MulMapSource;
            if (_source != null)
            {
                _sourceBlocksX = Math.Min(_source.BlockWidth, BlockWidth);
                _sourceBlocksY = Math.Min(_source.BlockHeight, BlockHeight);
            }
        }

        MarkSeasonalLand();

        Patch = new TileMatrixPatch(this, fileIndex);
    }

    /// <summary>The map's season changed, and with it the graphics that <see cref="GetStaticTiles"/> returns.</summary>
    internal void OnSeasonChanged()
    {
        if (_staticOverrides != null)
        {
            foreach (var block in _staticOverrides.Values)
            {
                block.Seasonal = null;
            }
        }

        MarkSeasonalLand();

        if (_source != null)
        {
            _source = MapSource.ChangeSeason(_source, _files, _map.Season, _open);
            _mul = _source as MulMapSource;
        }
    }

    public StaticTile[][][] EmptyStaticBlock => _emptyStaticBlock;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool InBounds(int bx, int by) => (uint)bx < (uint)BlockWidth && (uint)by < (uint)BlockHeight;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSet(ulong[] bits, int block) => bits != null && (bits[block >> 6] & (1UL << block)) != 0;

    private void Mark(ref ulong[] bits, int block, bool set)
    {
        if (set)
        {
            bits ??= new ulong[(BlockWidth * BlockHeight + 63) >> 6];
            bits[block >> 6] |= 1UL << block;
        }
        else if (bits != null)
        {
            bits[block >> 6] &= ~(1UL << block);
        }
    }

    /// <summary>
    /// Replaces a block's statics with <paramref name="value"/> ([x][y] cell arrays), held by reference: later writes
    /// into its cell slots show. Null puts back the block from the files.
    /// </summary>
    public void SetStaticBlock(int x, int y, StaticTile[][][] value)
    {
        if (!InBounds(x, y))
        {
            return;
        }

        var block = x * BlockHeight + y;
        if (value == null)
        {
            _staticOverrides?.Remove(block);
        }
        else
        {
            (_staticOverrides ??= [])[block] = new StaticOverride(value);
        }

        Mark(ref _staticOverridden, block, value != null);
    }

    /// <summary>
    /// A block's statics as [x][y] cell arrays, with their own graphics. Allocates a new block unless it is an override; for tools and tests,
    /// not for hot paths (use <see cref="GetStaticTiles"/>).
    /// </summary>
    public StaticTile[][][] GetStaticBlock(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return _emptyStaticBlock;
        }

        var block = x * BlockHeight + y;
        if (IsSet(_staticOverridden, block))
        {
            return _staticOverrides[block].Tiles;
        }

        if (_source == null || x >= _source.BlockWidth || y >= _source.BlockHeight)
        {
            return _emptyStaticBlock;
        }

        var statics = _source.GetBlockStatics(x, y);
        return statics.IsEmpty ? _emptyStaticBlock : StaticRegion.ToJagged(statics);
    }

    /// <summary>The statics of cell (<paramref name="x"/>, <paramref name="y"/>): tiles[start..end).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal StaticTile[] GetStaticCell(int x, int y, out int start, out int end)
    {
        int bx = x >> SectorShift, by = y >> SectorShift;
        if ((uint)bx < (uint)_sourceBlocksX && (uint)by < (uint)_sourceBlocksY && !IsSet(_staticOverridden, bx * BlockHeight + by))
        {
            return _mul != null ? _mul.GetStatics(x, y, out start, out end) : _source.GetStatics(x, y, out start, out end);
        }

        if (InBounds(bx, by))
        {
            if (IsSet(_staticOverridden, bx * BlockHeight + by))
            {
                var cell = ShowSeason(_staticOverrides[bx * BlockHeight + by], x, y);
                start = 0;
                end = cell.Length;
                return cell;
            }

            if (_source != null && bx < _source.BlockWidth && by < _source.BlockHeight)
            {
                return _source.GetStatics(x, y, out start, out end);
            }
        }

        start = end = 0;
        return [];
    }

    private StaticTile[] ShowSeason(StaticOverride block, int x, int y)
    {
        var cell = block.Tiles[x & 7][y & 7];
        var swaps = cell.Length == 0 ? null : SeasonalStatics.GetSwaps(_map.Season, x);
        if (swaps == null)
        {
            return cell;
        }

        ref var seasonal = ref (block.Seasonal ??= new (StaticTile[], StaticTile[])[64])[((x & 7) << 3) | (y & 7)];
        if (seasonal.From != cell)
        {
            var shown = (StaticTile[])cell.Clone();
            for (var i = 0; i < shown.Length; i++)
            {
                shown[i].m_ID = SeasonalStatics.Shown(swaps, shown[i].m_ID, _map.Season, x, y);
            }

            seasonal = (cell, shown);
        }

        return seasonal.Shown;
    }

    /// <summary>
    /// Statics with their own graphic, whatever the season shows. Slower than <see cref="GetStaticTiles"/>.
    /// </summary>
    public Map.MapStaticTileEnumerable GetMapStaticTiles(int x, int y) => new(_map, new Point2D(x, y), includeMultis: false);

    /// <summary>
    /// Statics with their own graphic, whatever the season shows, and the tiles of multis. For rules whose answer must not
    /// change with the season, such as where a house may stand. Slower than <see cref="GetStaticAndMultiTiles"/>.
    /// </summary>
    public Map.MapStaticTileEnumerable GetMapStaticAndMultiTiles(int x, int y) => new(_map, new Point2D(x, y));

    /// <summary>
    /// The cell's statics with their own graphic. When <paramref name="wholeBlock"/> is set they are those of its whole block,
    /// and the caller picks the cell's.
    /// </summary>
    internal ReadOnlySpan<StaticTile> GetMapStatics(int x, int y, out bool wholeBlock)
    {
        int bx = x >> SectorShift, by = y >> SectorShift;
        wholeBlock = false;
        if (!InBounds(bx, by))
        {
            return [];
        }

        if (IsSet(_staticOverridden, bx * BlockHeight + by))
        {
            return _staticOverrides[bx * BlockHeight + by].Tiles[x & 7][y & 7];
        }

        if (_source == null || bx >= _source.BlockWidth || by >= _source.BlockHeight)
        {
            return [];
        }

        wholeBlock = true;
        return _source.GetBlockStatics(bx, by);
    }

    /// <summary>
    /// Statics with the graphic the map's season shows, which decides what blocks. For the map's own graphics use
    /// <see cref="GetMapStaticTiles"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Map.StaticTileEnumerable GetStaticTiles(int x, int y) => new(_map, new Point2D(x, y), includeMultis: false);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Map.StaticTileEnumerable GetStaticAndMultiTiles(int x, int y) => new(_map, new Point2D(x, y));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Map.StaticTileEnumerable GetMultiTiles(int x, int y) => new(_map, new Point2D(x, y), false);

    /// <summary>
    /// Replaces a block's land with <paramref name="value"/> (64 tiles, y * 8 + x), held by reference: later writes
    /// into it show, except in a winter that changes land: set the block again there. Null puts back the block from the files.
    /// </summary>
    public void SetLandBlock(int x, int y, LandTile[] value)
    {
        if (!InBounds(x, y))
        {
            return;
        }

        var block = x * BlockHeight + y;
        if (value == null)
        {
            _landOverrides?.Remove(block);
        }
        else
        {
            (_landOverrides ??= [])[block] = value;
        }

        Mark(ref _landIndirect, block, value != null);

        // Snow depends on the tiles around it
        if (_seasonalLand != null)
        {
            for (var bx = Math.Max(x - 1, 0); bx <= Math.Min(x + 1, BlockWidth - 1); bx++)
            {
                for (var by = Math.Max(y - 1, 0); by <= Math.Min(y + 1, BlockHeight - 1); by++)
                {
                    _seasonalLand[bx * BlockHeight + by] = null;
                    Mark(ref _landIndirect, bx * BlockHeight + by, true);
                }
            }
        }
    }

    // Every block is worked out when it is first read, so a season change has no pause
    private void MarkSeasonalLand()
    {
        _seasonalLand = null;
        _landIndirect = null;

        if (SeasonalLand.Changes(_map.Season))
        {
            _seasonalLand = new LandTile[BlockWidth * BlockHeight][];
            _landIndirect = new ulong[(BlockWidth * BlockHeight + 63) >> 6];
            Array.Fill(_landIndirect, ulong.MaxValue);
        }
        else if (_landOverrides != null)
        {
            foreach (var block in _landOverrides.Keys)
            {
                Mark(ref _landIndirect, block, true);
            }
        }
    }

    private ReadOnlySpan<LandTile> GetIndirectLandBlock(int bx, int by)
    {
        if (_seasonalLand == null)
        {
            return GetMapLandBlock(bx, by);
        }

        var block = bx * BlockHeight + by;
        var shown = _seasonalLand[block] ??= SeasonalLand.Show(this, bx, by);
        if (shown != null)
        {
            return shown;
        }

        if (_landOverrides == null || !_landOverrides.ContainsKey(block))
        {
            Mark(ref _landIndirect, block, false);
        }

        return GetMapLandBlock(bx, by);
    }

    /// <summary>A block's 64 land tiles (y * 8 + x) as the season shows them; all zero outside the map or the files.</summary>
    public ReadOnlySpan<LandTile> GetLandBlock(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return MulMapSource.InvalidLandBlock;
        }

        return IsSet(_landIndirect, x * BlockHeight + y) ? GetIndirectLandBlock(x, y) : GetMapLandBlock(x, y);
    }

    /// <summary>A block inside the map with its own land, whatever the season shows.</summary>
    internal ReadOnlySpan<LandTile> GetMapLandBlock(int x, int y)
    {
        if (_landOverrides != null && _landOverrides.TryGetValue(x * BlockHeight + y, out var block))
        {
            return block;
        }

        if (_source == null || x >= _source.BlockWidth || y >= _source.BlockHeight)
        {
            return MulMapSource.InvalidLandBlock;
        }

        return _source.GetLandBlock(x, y);
    }

    public LandTile GetLandTile(int x, int y)
    {
        int bx = x >> SectorShift, by = y >> SectorShift;
        if ((uint)bx < (uint)_sourceBlocksX && (uint)by < (uint)_sourceBlocksY && !IsSet(_landIndirect, bx * BlockHeight + by))
        {
            return _mul != null ? _mul.GetLandTile(x, y) : _source.GetLandTile(x, y);
        }

        if (!InBounds(bx, by))
        {
            return default;
        }

        var index = ((y & 0x7) << 3) + (x & 0x7);
        var seasonal = _seasonalLand?[bx * BlockHeight + by];
        return seasonal != null ? seasonal[index] : GetLandBlock(bx, by)[index];
    }

    /// <summary>The land tile with its own graphic, whatever the season shows.</summary>
    public LandTile GetMapLandTile(int x, int y)
    {
        int bx = x >> SectorShift, by = y >> SectorShift;

        return InBounds(bx, by) ? GetMapLandBlock(bx, by)[((y & 0x7) << 3) + (x & 0x7)] : default;
    }

    public static void Force()
    {
        if (AssemblyHandler.Assemblies?.Length > 0)
        {
            return;
        }

        throw new Exception("No assemblies were loaded, therefore we cannot load TileMatrix.");
    }

    internal static UOPEntry[] BuildMapChunks(Dictionary<int, UOPEntry> entries, string path = null) =>
        MulMapSource.BuildMapChunks(entries, path);

    // The files are shared with every map on them and stay mapped for the life of the process.
    public void Dispose()
    {
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct LandTile
{
    internal short m_ID;
    internal sbyte m_Z;

    public int ID => m_ID;

    public int Z { get => m_Z; set => m_Z = (sbyte)value; }

    public int Height => 0;

    public bool Ignored => m_ID is 2 or 0x1DB or >= 0x1AE and <= 0x1B5;

    public LandTile(short id, sbyte z)
    {
        m_ID = id;
        m_Z = z;
    }

    public void Set(short id, sbyte z)
    {
        m_ID = id;
        m_Z = z;
    }
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct StaticTile
{
    internal ushort m_ID;
    internal byte m_X;
    internal byte m_Y;
    internal sbyte m_Z;
    internal short m_Hue;

    public int ID => m_ID;

    public int X { get => m_X; set => m_X = (byte)value; }

    public int Y { get => m_Y; set => m_Y = (byte)value; }

    public int Z { get => m_Z; set => m_Z = (sbyte)value; }

    public int Hue { get => m_Hue; set => m_Hue = (short)value; }

    public int Height => TileData.ItemTable[m_ID & TileData.MaxItemValue].Height;

    public StaticTile(ushort id, sbyte z)
    {
        m_ID = id;
        m_Z = z;

        m_X = 0;
        m_Y = 0;
        m_Hue = 0;
    }

    public StaticTile(ushort id, byte x, byte y, sbyte z, short hue)
    {
        m_ID = id;
        m_X = x;
        m_Y = y;
        m_Z = z;
        m_Hue = hue;
    }

    public void Set(ushort id, sbyte z)
    {
        m_ID = id;
        m_Z = z;
    }

    public void Set(ushort id, byte x, byte y, sbyte z, short hue)
    {
        m_ID = id;
        m_X = x;
        m_Y = y;
        m_Z = z;
        m_Hue = hue;
    }
}
