/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: SeasonalLand.cs                                                *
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

namespace Server;

/// <summary>
/// Land as winter shows it, which decides what blocks and what can be gathered. The EA client works it out from the
/// eight tiles around with <see cref="SeasonalStatics.NewArt"/>; ClassicUO's own winter swaps tile by tile. Heights never
/// change. Burnt changes land too, but none that blocks, so the server leaves that to the client.
/// </summary>
public static class SeasonalLand
{
    private const ushort OutsideMap = 0x8001;

    // Inclusive. Land that counts as snow next to a tile.
    private static readonly (ushort First, ushort Last)[] _snow =
    [
        (0x0003, 0x0006), (0x0009, 0x0013), (0x0015, 0x0015), (0x0079, 0x00A7), (0x00C4, 0x00DB),
        (0x00EC, 0x00FB), (0x014C, 0x014F), (0x015D, 0x0174), (0x0324, 0x032F), (0x037B, 0x037E),
        (0x06AF, 0x06BE), (0x3DC0, 0x3DE8), (0x3DED, 0x3DF1)
    ];

    // Inclusive. Land winter knows. Any other tile stays, and the snow beside it gets an edge.
    private static readonly (ushort First, ushort Last)[] _known =
    [
        (0x0000, 0x0006), (0x0009, 0x0015), (0x001A, 0x003E), (0x0071, 0x00A6), (0x00A8, 0x00DB),
        (0x00EC, 0x00FB), (0x0136, 0x0137), (0x014C, 0x0174), (0x01A4, 0x01A7), (0x01B1, 0x01B2),
        (0x0231, 0x0243), (0x027E, 0x0281), (0x0324, 0x032F), (0x0367, 0x037E), (0x03CB, 0x03CE),
        (0x03E9, 0x03EC), (0x03F6, 0x0556), (0x0579, 0x058C), (0x0637, 0x063A), (0x06A1, 0x06A4),
        (0x06AF, 0x06C2), (0x06DE, 0x06E1), (0x0709, 0x0720), (0x07AE, 0x07B1), (0x3DC0, 0x3DE8),
        (0x3DED, 0x3DF1), (0x3FF4, 0x3FFB)
    ];

    // Inclusive. Tiles that turn into one run of snow tiles, whatever is around them.
    private static readonly (ushort First, ushort Last, ushort Shown)[] _fixed =
    [
        (0x001C, 0x003E, 0x386B), (0x00EC, 0x00ED, 0x0116), (0x00EE, 0x00EF, 0x0114), (0x00F0, 0x00F0, 0x0131),
        (0x00F1, 0x00F3, 0x012E), (0x00F4, 0x00F7, 0x0110), (0x0231, 0x023C, 0x010C), (0x0709, 0x0720, 0x0745)
    ];

    // Tiles whose snow has another edge than grass has: dark rock and dirt
    private static readonly (ushort First, ushort Last)[] _rock =
    [
        (0x0071, 0x007C), (0x0084, 0x00A6), (0x014C, 0x0174), (0x027E, 0x0281), (0x0324, 0x032F),
        (0x0367, 0x037A), (0x03E9, 0x03EC), (0x03F6, 0x0405), (0x0547, 0x0556), (0x0637, 0x063A),
        (0x07AE, 0x07B1), (0x3FF4, 0x3FFB)
    ];

    private static readonly (ushort First, ushort Last)[] _dirt =
    [
        (0x00F8, 0x00FB), (0x023D, 0x0243)
    ];

    // Which of the nine tiles around an unknown one (by its place) can still be snow
    private static readonly int[] _sides = [0x1E4, 0x1C0, 0x1C9, 0x124, 0x000, 0x049, 0x127, 0x007, 0x04F];

    private static readonly ushort[] _edges =
    [
        0x0000, 0x010C, 0x010D, 0x010E, 0x010F, 0x0114, 0x0115, 0x0116,
        0x0117, 0x011A, 0x05BF, 0x05C0, 0x05C1, 0x05C2, 0x05C3, 0x05C4,
        0x05C5, 0x05C6, 0x05C7, 0x05C8, 0x05C9, 0x05CA
    ];

    private const int GrassEdge = 0x05BF; // the first of 12
    private static readonly ushort[] _rockEdges = [0x0388, 0x0387, 0x0386, 0x0385, 0x038D, 0x038E, 0x038F, 0x0390, 0x0389, 0x038A, 0x038B, 0x038C];
    private static readonly ushort[] _dirtEdges = [0x0116, 0x0115, 0x0117, 0x0114, 0x0112, 0x0110, 0x0113, 0x0111, 0x0130, 0x012E, 0x0131, 0x012F];

    // By the nine snow bits: 'A' + an index into _edges. The second is for tiles beside mountain (0x021F-0x0243).
    private const string Shapes =
        "AONNQNNNMMTTTTTTJJJJJJJJJJJJJJJJLVVVLVVVJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "RMTTJTTTMMTTTTTTJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "KUJJSJJJUUJJJJJJJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "KUJJSJJJUUJJJJJJJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "PJVVLVVVUUJJJJJJJJJJJJJJJJJJJJJJLVVVLVVVJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "KUJJSJJJUUJJJJJJJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "KUJJSJJJUUJJJJJJJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "KUJJSJJJUUJJJJJJJJJJJJJJJJJJJJJJSJJJSJJJJJJJJJJJJJJJJJJJJJJJJJJJ";

    private const string MountainShapes =
        "AOFFQFFFIIBBBBBBJJJJJJJJJJJJJJJJGCCCGCCCJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "RIBBJBBBIIBBBBBBJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "HEJJDJJJEEJJJJJJJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "HEJJDJJJEEJJJJJJJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "PJCCGCCCEEJJJJJJJJJJJJJJJJJJJJJJGCCCGCCCJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "HEJJDJJJEEJJJJJJJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "HEJJDJJJEEJJJJJJJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ" +
        "HEJJDJJJEEJJJJJJJJJJJJJJJJJJJJJJDJJJDJJJJJJJJJJJJJJJJJJJJJJJJJJJ";

    // Inclusive runs of ClassicUO's winter land
    private static readonly (ushort First, ushort Last, ushort Shown)[] _classicUO =
    [
        (0x0003, 0x0006, 0x011A), (0x0009, 0x000C, 0x011A), (0x000D, 0x0010, 0x011A), (0x0011, 0x0014, 0x011A),
        (0x0015, 0x0015, 0x011A), (0x001A, 0x001A, 0x017B), (0x001B, 0x001B, 0x017A), (0x001C, 0x001C, 0x0179),
        (0x001D, 0x002B, 0x017C), (0x002C, 0x002D, 0x0183), (0x002E, 0x002E, 0x017F), (0x002F, 0x002F, 0x017C),
        (0x0030, 0x0030, 0x017F), (0x0031, 0x0032, 0x017A), (0x0079, 0x0079, 0x038E), (0x007A, 0x007A, 0x038D),
        (0x007B, 0x007B, 0x0390), (0x007C, 0x007C, 0x038F), (0x007D, 0x007D, 0x038A), (0x007E, 0x007E, 0x0389),
        (0x0082, 0x0082, 0x038C), (0x0083, 0x0083, 0x038B), (0x0085, 0x0085, 0x0388), (0x0086, 0x0086, 0x0388),
        (0x0087, 0x0087, 0x0387), (0x0088, 0x0088, 0x0387), (0x0089, 0x0089, 0x0386), (0x008A, 0x008A, 0x0386),
        (0x008B, 0x008B, 0x0385), (0x008C, 0x008C, 0x0385), (0x008D, 0x008D, 0x017B), (0x008E, 0x008E, 0x0182),
        (0x008F, 0x008F, 0x0181), (0x0090, 0x0090, 0x0189), (0x0091, 0x0091, 0x017A), (0x0092, 0x0092, 0x0183),
        (0x0093, 0x0094, 0x0187), (0x0095, 0x0095, 0x0179), (0x0096, 0x0096, 0x017B), (0x0097, 0x0097, 0x017F),
        (0x0098, 0x0098, 0x017C), (0x0099, 0x009A, 0x0183), (0x009B, 0x009B, 0x0189), (0x009C, 0x009C, 0x0187),
        (0x009D, 0x009D, 0x0183), (0x009E, 0x009E, 0x0181), (0x009F, 0x009F, 0x0181), (0x00A0, 0x00A0, 0x0185),
        (0x00A1, 0x00A1, 0x017B), (0x00A2, 0x00A2, 0x0180), (0x00A3, 0x00A3, 0x017C), (0x00A4, 0x00A4, 0x017B),
        (0x00A5, 0x00A5, 0x017A), (0x00A6, 0x00A6, 0x017A), (0x00A7, 0x00A7, 0x018A), (0x00C4, 0x00C7, 0x011A),
        (0x00C8, 0x00CB, 0x011A), (0x00CC, 0x00CF, 0x011A), (0x00D0, 0x00D3, 0x011A), (0x00D4, 0x00D7, 0x011A),
        (0x00D8, 0x00DB, 0x011A), (0x00EC, 0x00ED, 0x0116), (0x00EE, 0x00EF, 0x0114), (0x00F0, 0x00F0, 0x0131),
        (0x00F1, 0x00F3, 0x012E), (0x00F4, 0x00F7, 0x0110), (0x00F8, 0x00FB, 0x011A), (0x014C, 0x014C, 0x03A4),
        (0x014D, 0x014F, 0x03A1), (0x015D, 0x015D, 0x03A9), (0x015E, 0x015E, 0x03AC), (0x015F, 0x0160, 0x03AA),
        (0x0161, 0x0161, 0x038C), (0x0162, 0x0162, 0x038B), (0x0163, 0x0164, 0x0389), (0x0165, 0x0165, 0x0388),
        (0x0166, 0x0166, 0x0387), (0x0167, 0x0167, 0x0386), (0x0168, 0x0168, 0x0385), (0x0169, 0x0169, 0x0390),
        (0x016A, 0x016A, 0x038F), (0x016B, 0x016C, 0x038D), (0x016D, 0x016D, 0x0394), (0x016E, 0x016E, 0x0393),
        (0x016F, 0x0170, 0x0391), (0x0171, 0x0171, 0x0394), (0x0172, 0x0172, 0x0393), (0x0173, 0x0173, 0x0392),
        (0x0174, 0x0174, 0x0391), (0x0231, 0x023C, 0x010C), (0x023D, 0x0243, 0x0745), (0x02E5, 0x02E5, 0x017B),
        (0x02E6, 0x02E6, 0x0181), (0x02E7, 0x02E7, 0x0185), (0x02E8, 0x02E8, 0x0189), (0x02E9, 0x02E9, 0x017A),
        (0x02EA, 0x02EA, 0x0180), (0x02EB, 0x02EB, 0x0184), (0x02EC, 0x02EC, 0x0188), (0x02ED, 0x02ED, 0x0179),
        (0x02EE, 0x02EE, 0x0181), (0x02EF, 0x02EF, 0x017F), (0x02F0, 0x02F0, 0x017C), (0x02F1, 0x02F1, 0x0187),
        (0x02F2, 0x02F2, 0x0184), (0x02F3, 0x02F3, 0x0181), (0x02F4, 0x02F4, 0x0180), (0x02F5, 0x02F5, 0x0187),
        (0x02F6, 0x02F6, 0x017B), (0x02F7, 0x02F7, 0x0189), (0x02F8, 0x02F8, 0x017F), (0x02F9, 0x02F9, 0x0181),
        (0x02FA, 0x02FA, 0x0187), (0x02FB, 0x02FB, 0x0187), (0x02FC, 0x02FC, 0x017B), (0x02FD, 0x02FD, 0x0180),
        (0x02FE, 0x02FE, 0x0180), (0x02FF, 0x02FF, 0x017B), (0x0324, 0x0324, 0x03A3), (0x0325, 0x0325, 0x03A1),
        (0x0326, 0x0326, 0x039E), (0x0327, 0x0327, 0x039D), (0x0328, 0x0328, 0x03A4), (0x0329, 0x0329, 0x03A2),
        (0x032A, 0x032A, 0x03A0), (0x032B, 0x032B, 0x039F), (0x032C, 0x032D, 0x0397), (0x032E, 0x032E, 0x0395),
        (0x032F, 0x032F, 0x0399), (0x0367, 0x037E, 0x0395), (0x0547, 0x054F, 0x0395), (0x0550, 0x0551, 0x039F),
        (0x0552, 0x0552, 0x03A2), (0x0553, 0x0556, 0x03A5), (0x05F1, 0x05F4, 0x011A), (0x05F9, 0x05FC, 0x011A),
        (0x05FD, 0x0600, 0x011A), (0x0601, 0x0604, 0x011A), (0x06A1, 0x06A4, 0x011A), (0x06AF, 0x06B2, 0x011A),
        (0x06B3, 0x06B6, 0x011A), (0x06B7, 0x06BA, 0x011A), (0x06BB, 0x06BE, 0x011A), (0x06BF, 0x06C2, 0x011A),
        (0x06CD, 0x06DD, 0x074C), (0x06DE, 0x06E1, 0x011A)
    ];

    [Flags]
    private enum Kind : byte
    {
        None = 0,
        Known = 1,
        Snow = 2,
        Changes = 4,
        Rock = 8,
        Dirt = 16
    }

    private static readonly Kind[] _kinds = BuildKinds();
    private static readonly ushort[] _fixedShown = Lookup(_fixed);
    private static ushort[] _classicUOShown;

    private static Kind[] BuildKinds()
    {
        var kinds = new Kind[TileData.LandTable.Length];
        Add(_known, Kind.Known | Kind.Changes);
        Add(_snow, Kind.Snow);
        Add(_rock, Kind.Rock);
        Add(_dirt, Kind.Dirt);

        for (var id = 0; id < kinds.Length; id++)
        {
            if (id is <= 2 or >= 0x406 and <= 0x546)
            {
                kinds[id] &= ~Kind.Changes;
            }

            // Unknown land never counts as snow
            if ((kinds[id] & Kind.Known) == 0)
            {
                kinds[id] = Kind.None;
            }
        }

        return kinds;

        void Add((ushort First, ushort Last)[] runs, Kind kind)
        {
            foreach (var (first, last) in runs)
            {
                for (int id = first; id <= last; id++)
                {
                    kinds[id] |= kind;
                }
            }
        }
    }

    private static ushort[] Lookup((ushort First, ushort Last, ushort Shown)[] runs)
    {
        var shown = new ushort[TileData.LandTable.Length];
        foreach (var (first, last, to) in runs)
        {
            for (int id = first; id <= last; id++)
            {
                shown[id] = (ushort)(to + id - first);
            }
        }

        return shown;
    }

    public static bool Changes(int season) =>
        season == SeasonalStatics.Winter && (SeasonalStatics.NewArt || SeasonalStatics.ClassicUOWinter);

    /// <summary>Block (<paramref name="bx"/>, <paramref name="by"/>) as winter shows it, or null if that changes nothing.</summary>
    internal static LandTile[] Show(TileMatrix tiles, int bx, int by)
    {
        var block = tiles.GetMapLandBlock(bx, by);

        return SeasonalStatics.NewArt ? ShowSnow(tiles, block, bx, by) : ShowClassicUO(block);
    }

    private static LandTile[] ShowClassicUO(ReadOnlySpan<LandTile> block)
    {
        _classicUOShown ??= Lookup(_classicUO);

        LandTile[] result = null;
        for (var i = 0; i < block.Length; i++)
        {
            var id = (ushort)block[i].m_ID;
            if (id < _classicUOShown.Length && _classicUOShown[id] != 0)
            {
                result ??= block.ToArray();
                result[i].m_ID = (short)_classicUOShown[id];
            }
        }

        return result;
    }

    private static LandTile[] ShowSnow(TileMatrix tiles, ReadOnlySpan<LandTile> block, int bx, int by)
    {
        var changes = false;
        for (var i = 0; i < block.Length && !changes; i++)
        {
            changes = (KindOf((ushort)block[i].m_ID) & Kind.Changes) != 0;
        }

        if (!changes)
        {
            return null;
        }

        // The block and a border of one tile, in rows of 10
        Span<ushort> ids = stackalloc ushort[100];
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var inside = tiles.InBounds(bx + dx, by + dy);
                var from = inside ? tiles.GetMapLandBlock(bx + dx, by + dy) : default;
                for (var y = dy < 0 ? 7 : 0; y < (dy > 0 ? 1 : 8); y++)
                {
                    for (var x = dx < 0 ? 7 : 0; x < (dx > 0 ? 1 : 8); x++)
                    {
                        ids[(y + dy * 8 + 1) * 10 + x + dx * 8 + 1] = inside ? (ushort)from[y * 8 + x].m_ID : OutsideMap;
                    }
                }
            }
        }

        LandTile[] result = null;
        for (var i = 0; i < block.Length; i++)
        {
            int x = i & 7, y = i >> 3;
            var id = (ushort)block[i].m_ID;
            var shown = Snow(ids, (y + 1) * 10 + x + 1);
            if (shown != id && !SeasonalStatics.IsUnchangedArea(SeasonalStatics.Winter, bx * 8 + x, by * 8 + y))
            {
                result ??= block.ToArray();
                result[i].m_ID = (short)shown;
            }
        }

        return result;
    }

    private static Kind KindOf(ushort id) => id < _kinds.Length ? _kinds[id] : Kind.None;

    private static ushort Snow(ReadOnlySpan<ushort> ids, int at)
    {
        var id = ids[at];
        var kind = KindOf(id);
        if ((kind & Kind.Changes) == 0)
        {
            return id;
        }

        var snow = 0;
        var sides = 0x1FF;
        var unknown = false;
        var mountain = false;
        for (var i = 0; i < 9; i++)
        {
            var near = ids[at + (i / 3 - 1) * 10 + i % 3 - 1];
            var nearKind = KindOf(near);
            if ((nearKind & Kind.Snow) != 0)
            {
                snow |= 1 << i;
            }
            else if ((nearKind & Kind.Known) == 0)
            {
                sides &= _sides[i];
                mountain |= !unknown && near is >= 0x21F and <= 0x243;
                unknown = true;
            }
        }

        if (snow == 0)
        {
            return id;
        }

        if (_fixedShown[id] != 0)
        {
            return _fixedShown[id];
        }

        var shown = _edges[(mountain ? MountainShapes : Shapes)[snow & sides] - 'A'];
        if (shown == 0)
        {
            return id;
        }

        var edge = shown - GrassEdge;
        if (edge is >= 0 and < 12)
        {
            if ((kind & Kind.Rock) != 0)
            {
                return _rockEdges[edge];
            }

            if ((kind & Kind.Dirt) != 0)
            {
                return _dirtEdges[edge];
            }
        }

        return shown;
    }
}
