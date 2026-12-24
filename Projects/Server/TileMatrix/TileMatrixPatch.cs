/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: TileMatrixPatch.cs                                              *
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

namespace Server;

public class TileMatrixPatch
{
    public static bool PatchLandEnabled { get; private set; }
    public static bool PatchStaticsEnabled { get; private set; }

    public int LandBlocks { get; }
    public int StaticBlocks { get; }

    /// <param name="matrix">The matrix the patches are written to.</param>
    /// <param name="index">The map file index the diff files are named for.</param>
    /// <param name="mulFiles">The map reads MUL/UOP files; a client pack has its diffs applied already.</param>
    public TileMatrixPatch(TileMatrix matrix, int index, bool mulFiles = true)
    {
        if (!mulFiles)
        {
            return;
        }

        if (PatchLandEnabled)
        {
            var mapDataPath = Core.FindDataFile($"mapdif{index}.mul", false);
            var mapIndexPath = Core.FindDataFile($"mapdifl{index}.mul", false);

            if (mapDataPath != null && mapIndexPath != null)
            {
                LandBlocks = PatchLand(matrix, mapDataPath, mapIndexPath);
            }
        }

        if (PatchStaticsEnabled)
        {
            var staDataPath = Core.FindDataFile($"stadif{index}.mul", false);
            var staIndexPath = Core.FindDataFile($"stadifl{index}.mul", false);
            var staLookupPath = Core.FindDataFile($"stadifi{index}.mul", false);

            if (staDataPath != null && staIndexPath != null && staLookupPath != null)
            {
                StaticBlocks = PatchStatics(matrix, staDataPath, staIndexPath, staLookupPath);
            }
        }
    }

    public static void Configure()
    {
        if (UOClient.ServerClientVersion != null)
        {
            PatchLandEnabled = ServerConfiguration.GetSetting(
                "maps.enableMapDiffPatches",
                UOClient.ServerClientVersion < ClientVersion.Version6000
            );

            // TODO: Should this be enabled for 6.0 through <7.0.9?
            PatchStaticsEnabled = ServerConfiguration.GetSetting(
                "maps.enableStaticsDiffPatches",
                UOClient.ServerClientVersion < ClientVersion.Version7090
            );
        }
    }

    // mapdifl: block ids (int32); mapdif: per block a 4-byte header and 64 land tiles.
    private static int PatchLand(TileMatrix matrix, string dataPath, string indexPath)
    {
        var index = File.ReadAllBytes(indexPath);
        var data = File.ReadAllBytes(dataPath);
        var count = Math.Min(index.Length / 4, data.Length / 196);

        for (var i = 0; i < count; i++)
        {
            var blockID = BinaryPrimitives.ReadInt32LittleEndian(index.AsSpan(i * 4));
            var x = Math.DivRem(blockID, matrix.BlockHeight, out var y);

            var tiles = new LandTile[64];
            MemoryMarshal.Cast<byte, LandTile>(data.AsSpan(i * 196 + 4, 192)).CopyTo(tiles);
            matrix.SetLandBlock(x, y, tiles);
        }

        return count;
    }

    // stadifl: block ids (int32); stadifi: per block lookup, length, extra (int32 each); stadif: the statics.
    private static int PatchStatics(TileMatrix matrix, string dataPath, string indexPath, string lookupPath)
    {
        var index = File.ReadAllBytes(indexPath);
        var lookups = File.ReadAllBytes(lookupPath);
        var data = File.ReadAllBytes(dataPath);
        var count = Math.Min(index.Length / 4, lookups.Length / 12);

        for (var i = 0; i < count; i++)
        {
            var blockID = BinaryPrimitives.ReadInt32LittleEndian(index.AsSpan(i * 4));
            var blockX = blockID / matrix.BlockHeight;
            var blockY = blockID % matrix.BlockHeight;

            var offset = BinaryPrimitives.ReadInt32LittleEndian(lookups.AsSpan(i * 12));
            var length = BinaryPrimitives.ReadInt32LittleEndian(lookups.AsSpan(i * 12 + 4));

            // A length that is not a multiple of 7 keeps its whole records only.
            var tileCount = length / 7;
            if (offset < 0 || tileCount <= 0 || offset + (long)tileCount * 7 > data.Length)
            {
                matrix.SetStaticBlock(blockX, blockY, matrix.EmptyStaticBlock);
                continue;
            }

            var statics = MemoryMarshal.Cast<byte, StaticTile>(data.AsSpan(offset, tileCount * 7));
            matrix.SetStaticBlock(blockX, blockY, StaticRegion.ToJagged(statics));
        }

        return count;
    }
}
