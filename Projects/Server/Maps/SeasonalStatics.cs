/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: SeasonalStatics.cs                                             *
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
using Server.Logging;

namespace Server;

/// <summary>
/// The statics the EA client shows with another graphic in each season. It walks by that graphic and sends it when a
/// player targets the static, so the server's loaded statics have it too. The map files never change.
/// </summary>
/// <remarks>
/// EA's lists: one from 4.0.11c to 7.0.103; 7.0.114 drops some fall swaps, adds <see cref="Burnt"/>, and has other lists
/// for spring, fall and winter that <see cref="CharacterListFlags.NewSeasonArt"/> turns on.
/// </remarks>
public static class SeasonalStatics
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(SeasonalStatics));

    public const int Winter = 3;
    public const int Desolation = 4;

    /// <summary>Desolation with burnt trees. EA has no name for it; clients before 7.0.114 take it for spring.</summary>
    public const int Burnt = 5;

    private static readonly (ushort Map, ushort Shown)[] _spring =
    [
        (0x0CA7, 0x0C84), (0x0CAC, 0x0C46), (0x0CAD, 0x0C48), (0x0CAE, 0x0C4A), (0x0CAF, 0x0C4E),
        (0x0CB0, 0x0C4D), (0x0CB5, 0x0C4A), (0x0CB6, 0x0D2B), (0x0D0C, 0x0D29), (0x0D0D, 0x0D2B),
        (0x0D0E, 0x0CBE), (0x0D0F, 0x0CBF), (0x0D10, 0x0CC0), (0x0D11, 0x0C87), (0x0D12, 0x0C38),
        (0x0D13, 0x0D2F), (0x0D14, 0x0D2B)
    ];

    private static readonly (ushort Map, ushort Shown)[] _fall =
    [
        (0x0C8C, 0x0CC6), (0x0C8D, 0x0CC6), (0x0C9E, 0x0D3F), (0x0CA7, 0x0C48), (0x0CAC, 0x1B1F),
        (0x0CAD, 0x1B20), (0x0CAE, 0x1B21), (0x0CAF, 0x0D0D), (0x0CB0, 0x1B22), (0x0CB5, 0x0D10),
        (0x0CB6, 0x0D2B), (0x0CC7, 0x0C4E), (0x0CE9, 0x0D3F), (0x0CEA, 0x0D40), (0x0D95, 0x0D97),
        (0x0D99, 0x0D9B)
    ];

    // Leaves and flowers that only clients before 7.0.114 swap in fall, with the newer season art on or off
    private static readonly (ushort Map, ushort Shown)[] _fallBefore701140 =
    [
        (0x0C84, 0x1B22), (0x0C8B, 0x0CC6), (0x0C8E, 0x0CC6), (0x0CCE, 0x0CCF), (0x0CD1, 0x0CD2),
        (0x0CD4, 0x0CD5), (0x0CDB, 0x0CDC), (0x0CDE, 0x0CDF), (0x0CE1, 0x0CE2), (0x0CE4, 0x0CE5),
        (0x0CE7, 0x0CE8)
    ];

    private static readonly (ushort Map, ushort Shown)[] _desolation =
    [
        (0x0C37, 0x1BAE), (0x0C38, 0x1BAE), (0x0C45, 0x1B9C), (0x0C46, 0x1B9D), (0x0C47, 0x1BAE),
        (0x0C48, 0x1B9C), (0x0C49, 0x1B9D), (0x0C4A, 0x1BAE), (0x0C4B, 0x1BAE), (0x0C4C, 0x1B16),
        (0x0C4D, 0x1BAE), (0x0C4E, 0x1B9C), (0x0C84, 0x1B84), (0x0C85, 0x1B9C), (0x0C8B, 0x1B84),
        (0x0C8C, 0x1BAE), (0x0C8D, 0x1BAE), (0x0C8E, 0x1B8D), (0x0C93, 0x1BAE), (0x0C94, 0x1BAE),
        (0x0C98, 0x1BAE), (0x0C99, 0x1B8D), (0x0C9E, 0x1182), (0x0C9F, 0x1BAE), (0x0CA0, 0x1BAE),
        (0x0CA1, 0x1BAE), (0x0CA2, 0x1BAE), (0x0CA3, 0x1BAE), (0x0CA4, 0x1BAE), (0x0CA7, 0x1B9C),
        (0x0CAC, 0x1B8D), (0x0CAD, 0x1AE1), (0x0CAE, 0x1B9C), (0x0CAF, 0x1B9C), (0x0CB0, 0x1BAE),
        (0x0CB1, 0x1BAE), (0x0CB2, 0x1BAE), (0x0CB3, 0x1BAE), (0x0CB4, 0x1BAE), (0x0CB5, 0x1B9C),
        (0x0CB6, 0x1B9D), (0x0CB7, 0x1BAE), (0x0CB8, 0x1CEA), (0x0CB9, 0x1B8D), (0x0CBA, 0x1B8D),
        (0x0CBB, 0x1B8D), (0x0CBC, 0x1B8D), (0x0CBD, 0x1B8D), (0x0CBE, 0x1B8D), (0x0CC5, 0x1BAE),
        (0x0CC7, 0x1B0D), (0x0CE9, 0x0ED7), (0x0CEA, 0x0D3F), (0x0D0C, 0x1BAE), (0x0D0D, 0x1BAE),
        (0x0D0E, 0x1BAE), (0x0D0F, 0x1B1C), (0x0D10, 0x1BAE), (0x0D11, 0x122B), (0x0D12, 0x1BAE),
        (0x0D13, 0x1BAE), (0x0D14, 0x122B), (0x0D15, 0x1B9C), (0x0D16, 0x1B8D), (0x0D17, 0x122B),
        (0x0D18, 0x1BAE), (0x0D19, 0x1BAE), (0x0D29, 0x1B9C), (0x0D2B, 0x1B15), (0x0D2D, 0x1BAE),
        (0x0D2F, 0x1BAE), (0x1B7E, 0x1E34)
    ];

    private static readonly (ushort Map, ushort Shown)[] _burntTrees =
    [
        (0x0C9E, 0xA70A), (0x0CCD, 0xA70B), (0x0CD0, 0xA70C), (0x0CD3, 0xA70D), (0x0CD6, 0xA708),
        (0x0CD8, 0xA709), (0x0CDA, 0xA70E), (0x0CDD, 0xA70F), (0x0CE0, 0xA710), (0x0CE3, 0xA711),
        (0x0CE6, 0xA712), (0x0CF8, 0xA713), (0x0CFB, 0xA714), (0x0CFE, 0xA715), (0x0D01, 0xA716)
    ];

    private static readonly (ushort Map, ushort Shown)[] _newSpring =
    [
        (0x0C84, 0xA681), (0x0C86, 0xA67F), (0x0C8B, 0xA680), (0x0C9E, 0xA676), (0x0CA7, 0x0C84),
        (0x0CAC, 0x0C46), (0x0CAD, 0x0C48), (0x0CAE, 0x0C4A), (0x0CAF, 0x0C4E), (0x0CB0, 0x0C4D),
        (0x0CB5, 0x0C4A), (0x0CB6, 0x0D2B), (0x0CC1, 0xA682), (0x0CCE, 0xA677), (0x0CCF, 0xA677),
        (0x0CD1, 0xA678), (0x0CD2, 0xA678), (0x0CD4, 0xA679), (0x0CD5, 0xA679), (0x0CDB, 0xA67A),
        (0x0CDC, 0xA67A), (0x0CDE, 0xA67B), (0x0CDF, 0xA67B), (0x0CE1, 0xA67C), (0x0CE2, 0xA67C),
        (0x0CE4, 0xA67D), (0x0CE5, 0xA67D), (0x0CE7, 0xA67E), (0x0CE8, 0xA67E), (0x0D0C, 0x0D29),
        (0x0D0D, 0x0D2B), (0x0D0E, 0x0CBE), (0x0D0F, 0x0CBF), (0x0D10, 0x0CC0), (0x0D11, 0x0C87),
        (0x0D12, 0x0C38), (0x0D13, 0x0D2F), (0x0D14, 0x0D2B)
    ];

    private static readonly (ushort Map, ushort Shown)[] _newFall =
    [
        (0x0C84, 0xA667), (0x0C86, 0xA665), (0x0C8B, 0xA666), (0x0C8C, 0x0CC6), (0x0C8D, 0x0CC6),
        (0x0C8E, 0xA665), (0x0C9E, 0xA65C), (0x0CA7, 0x0C48), (0x0CAC, 0x1B1F), (0x0CAD, 0x1B20),
        (0x0CAE, 0x1B21), (0x0CAF, 0x0D0D), (0x0CB0, 0x1B22), (0x0CB5, 0x0D10), (0x0CB6, 0x0D2B),
        (0x0CC1, 0xA668), (0x0CC7, 0x0C4E), (0x0CCE, 0xA65D), (0x0CCF, 0xA65D), (0x0CD1, 0xA65E),
        (0x0CD2, 0xA65E), (0x0CD4, 0xA65F), (0x0CD5, 0xA65F), (0x0CDB, 0xA660), (0x0CDC, 0xA660),
        (0x0CDE, 0xA661), (0x0CDF, 0xA661), (0x0CE1, 0xA662), (0x0CE2, 0xA662), (0x0CE4, 0xA663),
        (0x0CE5, 0xA663), (0x0CE7, 0xA664), (0x0CE8, 0xA664), (0x0CE9, 0x0D3F), (0x0CEA, 0x0D40),
        (0x0D95, 0x0D97), (0x0D99, 0x0D9B)
    ];

    private static readonly (ushort Map, ushort Shown)[] _newWinter =
    [
        (0x0C45, 0x0001), (0x0C46, 0x0001), (0x0C47, 0x0001), (0x0C48, 0x0001), (0x0C49, 0x0001),
        (0x0C4A, 0x0001), (0x0C4B, 0x0001), (0x0C4C, 0x0001), (0x0C4D, 0x0001), (0x0C4E, 0x0001),
        (0x0C83, 0x0001), (0x0C84, 0x177B), (0x0C85, 0x0001), (0x0C86, 0x0001), (0x0C87, 0x0001),
        (0x0C88, 0x0001), (0x0C89, 0x0001), (0x0C8A, 0x0001), (0x0C8B, 0x177B), (0x0C8C, 0x0001),
        (0x0C8D, 0x0001), (0x0C8E, 0x0001), (0x0C8F, 0xA600), (0x0C90, 0xA601), (0x0C91, 0xA6FC),
        (0x0C92, 0xA6FD), (0x0C97, 0xA672), (0x0C98, 0xA672), (0x0C99, 0xA674), (0x0C9A, 0xA674),
        (0x0C9B, 0xA672), (0x0C9C, 0xA672), (0x0C9D, 0xA674), (0x0C9E, 0xA669), (0x0C9F, 0xA672),
        (0x0CA0, 0xA674), (0x0CA1, 0xA674), (0x0CA2, 0xA672), (0x0CA3, 0xA672), (0x0CA4, 0xA674),
        (0x0CA5, 0xA674), (0x0CA6, 0xA672), (0x0CA7, 0xA672), (0x0CA8, 0x0CAB), (0x0CA9, 0xA674),
        (0x0CAA, 0x0CAB), (0x0CAC, 0x0001), (0x0CAD, 0x0001), (0x0CAE, 0x0001), (0x0CAF, 0x0001),
        (0x0CB0, 0x0001), (0x0CB1, 0x0001), (0x0CB2, 0x0001), (0x0CB3, 0x0001), (0x0CB4, 0x0001),
        (0x0CB5, 0x0001), (0x0CB6, 0x0001), (0x0CB7, 0x1B9E), (0x0CB8, 0x1B9E), (0x0CB9, 0x0001),
        (0x0CBA, 0x0001), (0x0CC1, 0xA675), (0x0CC5, 0x0001), (0x0CC6, 0x0001), (0x0CC7, 0x0001),
        (0x0CCE, 0xA66A), (0x0CCF, 0xA66A), (0x0CD1, 0xA66B), (0x0CD2, 0xA66B), (0x0CD4, 0xA66C),
        (0x0CD5, 0xA66C), (0x0CD7, 0xA604), (0x0CD9, 0xA605), (0x0CDB, 0xA66D), (0x0CDC, 0xA66D),
        (0x0CDE, 0xA66E), (0x0CDF, 0xA66E), (0x0CE1, 0xA66F), (0x0CE2, 0xA66F), (0x0CE4, 0xA670),
        (0x0CE5, 0xA670), (0x0CE7, 0xA671), (0x0CE8, 0xA671), (0x0CE9, 0x1777), (0x0CEA, 0x1778),
        (0x0CF9, 0xA6FE), (0x0CFA, 0xA6FE), (0x0CFC, 0xA6FF), (0x0CFD, 0xA6FF), (0x0CFF, 0xA6F1),
        (0x0D00, 0xA6F1), (0x0D02, 0xA6F2), (0x0D03, 0xA6F2), (0x0D0C, 0x0001), (0x0D0D, 0x0001),
        (0x0D0E, 0x0001), (0x0D0F, 0x0001), (0x0D10, 0x0001), (0x0D11, 0x0001), (0x0D12, 0x0001),
        (0x0D13, 0x0001), (0x0D14, 0x0001), (0x0D15, 0x0001), (0x0D16, 0x0001), (0x0D17, 0x0001),
        (0x0D18, 0x0001), (0x0D19, 0x0001), (0x0D29, 0x0001), (0x0D2B, 0x0001), (0x0D2D, 0x0001),
        (0x0D2F, 0x0001), (0x0DB8, 0xA602), (0x0DB9, 0xA603), (0x12B5, 0xA6F3), (0x12B6, 0xA6F4),
        (0x12B7, 0xA6F5), (0x12B8, 0xA6F6), (0x12B9, 0xA6F7), (0x12BA, 0xA6F8), (0x12BB, 0xA6F9),
        (0x12BC, 0xA6FA), (0x12BD, 0xA6FB)
    ];

    // ClassicUO's own, without the three that would block or let through what ClassicUO itself does not: the sapling,
    // the small palm and the fallen branch
    private static readonly (ushort Map, ushort Shown)[] _classicUOWinter =
    [
        (0x0C37, 0x1B1F), (0x0C38, 0x1B1F), (0x0C45, 0x1B9C), (0x0C46, 0x1B9D), (0x0C47, 0x1B1F),
        (0x0C48, 0x1B9C), (0x0C49, 0x1B9D), (0x0C4A, 0x1B1F), (0x0C4B, 0x1B1F), (0x0C4D, 0x1B1F),
        (0x0C4E, 0x1B9C), (0x0C84, 0x1B84), (0x0C85, 0x1B9C), (0x0C87, 0x17CD), (0x0C89, 0x17CD),
        (0x0C8B, 0x1B84), (0x0C8C, 0x1B1F), (0x0C8D, 0x1B22), (0x0C8E, 0x1B8D), (0x0C93, 0x1B22),
        (0x0C94, 0x1B22), (0x0C98, 0x1B22), (0x0C9E, 0x0CCA), (0x0C9F, 0x1B22), (0x0CA0, 0x1B22),
        (0x0CA1, 0x1B22), (0x0CA2, 0x1B22), (0x0CA3, 0x1BAE), (0x0CA4, 0x1BAE), (0x0CA7, 0x0CC6),
        (0x0CAD, 0x0D33), (0x0CAE, 0x0D33), (0x0CAF, 0x17CD), (0x0CB0, 0x17CD), (0x0CB1, 0x17CD),
        (0x0CB2, 0x17CD), (0x0CB3, 0x17CD), (0x0CB4, 0x17CD), (0x0CB5, 0x0D33), (0x0CB6, 0x17CD),
        (0x0CB7, 0x17CD), (0x0CBF, 0x1B9C), (0x0CC5, 0x17CD), (0x0CC7, 0x1B20), (0x0D0C, 0x17CD),
        (0x0D0D, 0x1BAE), (0x0D0E, 0x1BAE), (0x0D10, 0x1BAE), (0x0D12, 0x1BAE), (0x0D13, 0x1BAE),
        (0x0D15, 0x1B9C), (0x0D16, 0x17CD), (0x0D17, 0x17CD), (0x0D18, 0x1BAE), (0x0D19, 0x1BAE),
        (0x0D29, 0x1B9C), (0x0D2B, 0x1B9C), (0x0D2D, 0x1BAE), (0x0D2F, 0x1B1F), (0x0D32, 0x17CD),
        (0x0D33, 0x17CD), (0x33A1, 0x17CD), (0x33A2, 0x17CD), (0x33A3, 0x17CD), (0x33A4, 0x17CD),
        (0x33A6, 0x17CD), (0x33AB, 0x17CD)
    ];

    // Areas that keep the map's graphics with the newer art, on every map. Inclusive. Burnt ignores them.
    private static readonly (int X1, int Y1, int X2, int Y2)[] _unchangedAreas =
    [
        (3460, 1020, 3840, 1440), (2570, 1920, 3000, 2368), (3514, 1990, 3826, 2314), (1026, 2798, 3172, 4062),
        (1310, 2736, 1484, 2800), (5120, 0, 7170, 4092), (900, 2560, 3170, 4092), (4223, 796, 4817, 1632)
    ];

    // The EA client swaps desolation only west of this
    private const int DesolationEndX = 6144;

    private static readonly ushort[][] _shown = new ushort[Burnt + 1][];

    /// <summary>The server asks for the newer season art, and its files have it.</summary>
    public static bool NewArt { get; private set; }

    /// <summary>Winter as ClassicUO shows it. EA's has no swaps without the newer art.</summary>
    public static bool ClassicUOWinter { get; private set; }

    static SeasonalStatics() => Use(UOClient.ServerClientVersion, false, false);

    // Before anything reads a map
    [CallPriority(1)]
    public static void Configure()
    {
        var expansion = ExpansionInfo.CoreExpansion;
        var newArt = (expansion.CharacterListFlags & CharacterListFlags.NewSeasonArt) != 0;

        if (newArt && !SupportsNewArt(UOClient.ServerClientVersion))
        {
            logger.Warning("NewSeasonArt is turned off: it needs the files of client 7.0.114.0 or newer.");
            expansion.CharacterListFlags &= ~CharacterListFlags.NewSeasonArt;
            newArt = false;
        }

        Use(UOClient.ServerClientVersion, newArt, ServerConfiguration.GetSetting("maps.classicUOWinter", false));
    }

    // The last graphics that were added, which 7.0.103 has no tiledata for
    internal static bool SupportsNewArt(ClientVersion version) =>
        (version == null || version >= ClientVersion.Version701140) &&
        !string.IsNullOrEmpty(TileData.ItemTable[0xA6F1].Name) && !string.IsNullOrEmpty(TileData.ItemTable[0xA708].Name);

    internal static void Use(ClientVersion version, bool newArt, bool classicUOWinter)
    {
        var is701140 = version >= ClientVersion.Version701140;

        NewArt = newArt;
        ClassicUOWinter = classicUOWinter && !newArt;
        _shown[0] = Lookup(newArt ? _newSpring : _spring);
        _shown[2] = newArt ? Lookup(_newFall) : Fall(version);
        _shown[Winter] = newArt ? Lookup(_newWinter) : ClassicUOWinter ? Lookup(_classicUOWinter) : null;
        _shown[Desolation] = Lookup(_desolation);
        _shown[Burnt] = is701140 || newArt ? Lookup([.._desolation, .._burntTrees]) : null;
    }

    internal static ushort[] Fall(ClientVersion version) =>
        Lookup(version >= ClientVersion.Version701140 ? _fall : [.._fall, .._fallBefore701140]);

    // A later pair replaces an earlier one
    private static ushort[] Lookup((ushort Map, ushort Shown)[] swaps)
    {
        var last = 0;
        foreach (var (map, _) in swaps)
        {
            last = Math.Max(last, map);
        }

        var lookup = new ushort[last + 1];
        for (var i = 0; i < lookup.Length; i++)
        {
            lookup[i] = (ushort)i;
        }

        foreach (var (map, shown) in swaps)
        {
            lookup[map] = shown;
        }

        return lookup;
    }

    /// <summary>The season a client of <paramref name="version"/> knows in place of <paramref name="season"/>.</summary>
    public static int ForClient(int season, ClientVersion version) =>
        season == Burnt && version < ClientVersion.Version701140 ? Desolation : season;

    /// <summary>The graphic shown for each map graphic, or null where the season changes none.</summary>
    internal static ushort[] GetSwaps(int season, int x)
    {
        if (season == Burnt && _shown[Burnt] == null)
        {
            season = Desolation;
        }

        return season is < 0 or > Burnt || season == Desolation && x >= DesolationEndX ? null : _shown[season];
    }

    /// <summary>What <paramref name="swaps"/> (null: nothing) makes of the map graphic at a tile.</summary>
    internal static ushort Shown(ushort[] swaps, ushort mapId, int season, int x, int y)
    {
        if (swaps == null || mapId >= swaps.Length || swaps[mapId] == mapId)
        {
            return mapId;
        }

        return IsUnchangedArea(season, x, y) ? mapId : swaps[mapId];
    }

    internal static bool IsUnchangedArea(int season, int x, int y)
    {
        if (NewArt && season != Burnt)
        {
            foreach (var (x1, y1, x2, y2) in _unchangedAreas)
            {
                if (x >= x1 && x <= x2 && y >= y1 && y <= y2)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether this season changes any static.</summary>
    public static bool ChangesStatics(int season) => GetSwaps(season, 0) != null;

    /// <summary>Tells apart what two servers, or one before and after a setting changed, show in a season.</summary>
    public static int Fingerprint(int season) =>
        !ChangesStatics(season) ? 0 : season + 1 | (NewArt ? 0x10 : 0) | (ClassicUOWinter ? 0x20 : 0);
}
