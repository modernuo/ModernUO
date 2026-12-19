/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: MapSource.cs                                                    *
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

namespace Server;

/// <summary>
/// The land and statics of one facet's data files (MUL/UOP or a client pack). Read-only and shared by every map that
/// uses the same files. Statics load a region (64x64 blocks) at a time on first use and stay loaded.
/// </summary>
internal abstract class MapSource
{
    public const int RegionShift = 6;
    public const int RegionBlocks = 1 << RegionShift;

    private static readonly Dictionary<string, MapSource> _sources = new(StringComparer.OrdinalIgnoreCase);

    protected MapSource(int blockWidth, int blockHeight)
    {
        BlockWidth = blockWidth;
        BlockHeight = blockHeight;
    }

    /// <summary>Blocks the files hold; a map may be larger (the rest reads as empty) or smaller.</summary>
    public int BlockWidth { get; }

    public int BlockHeight { get; }

    public abstract string Description { get; }

    /// <summary>A stable hash of the files the data comes from, for caches keyed on map data. Computed on first use.</summary>
    public abstract ulong Fingerprint { get; }

    /// <summary>Cell (<paramref name="x"/>, <paramref name="y"/>), inside the source's blocks.</summary>
    public abstract LandTile GetLandTile(int x, int y);

    /// <summary>The 64 land tiles of a block inside the source, row-major (y * 8 + x).</summary>
    public abstract ReadOnlySpan<LandTile> GetLandBlock(int bx, int by);

    /// <summary>The statics of cell (<paramref name="x"/>, <paramref name="y"/>): tiles[start..end).</summary>
    public abstract StaticTile[] GetStatics(int x, int y, out int start, out int end);

    /// <summary>Every static of a block inside the source, sorted by cell.</summary>
    public abstract ReadOnlySpan<StaticTile> GetBlockStatics(int bx, int by);

    /// <summary>Bytes of statics loaded so far (diagnostics).</summary>
    public abstract long LoadedStaticBytes { get; }

    /// <summary>The source registered under <paramref name="key"/>, made by <paramref name="create"/> on first use.</summary>
    public static MapSource GetOrCreate(string key, Func<MapSource> create)
    {
        if (!_sources.TryGetValue(key, out var source))
        {
            source = create();
            if (source != null)
            {
                _sources[key] = source;
            }
        }

        return source;
    }
}
