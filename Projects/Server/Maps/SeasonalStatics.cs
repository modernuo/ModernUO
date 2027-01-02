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

namespace Server;

/// <summary>
/// The statics the EA client shows with another graphic in each season. It walks by that graphic and sends it when a
/// player targets the static, so the server's loaded statics have it too. The map files never change.
/// </summary>
public static class SeasonalStatics
{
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
        (0x0CCE, 0x0CCF), (0x0CD1, 0x0CD2), (0x0CD4, 0x0CD5), (0x0CDB, 0x0CDC), (0x0CDE, 0x0CDF),
        (0x0CE1, 0x0CE2), (0x0CE4, 0x0CE5), (0x0CE7, 0x0CE8), (0x0C84, 0x1B22), (0x0C8B, 0x0CC6),
        (0x0C8E, 0x0CC6)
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

    // The EA client swaps desolation only west of this
    private const int DesolationEndX = 6144;

    private static readonly ushort[] _springShown = Lookup(_spring);
    private static readonly ushort[] _fallShown = Fall(UOClient.ServerClientVersion);
    private static readonly ushort[] _desolationShown = Lookup(_desolation);

    internal static ushort[] Fall(ClientVersion version) =>
        Lookup(version >= ClientVersion.Version701140 ? _fall : [.._fall, .._fallBefore701140]);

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

    /// <summary>
    /// The graphic shown for each map graphic, or null where the season changes none. The EA client has no winter swaps.
    /// </summary>
    internal static ushort[] GetSwaps(int season, int x) => season switch
    {
        0 => _springShown,
        2 => _fallShown,
        4 when x < DesolationEndX => _desolationShown,
        _ => null
    };

    /// <summary>What <paramref name="swaps"/> (null: nothing) makes of a map graphic.</summary>
    internal static ushort Shown(ushort[] swaps, ushort mapId) =>
        swaps != null && mapId < swaps.Length ? swaps[mapId] : mapId;

    /// <summary>Whether this season changes any static.</summary>
    public static bool ChangesStatics(int season) => GetSwaps(season, 0) != null;
}
