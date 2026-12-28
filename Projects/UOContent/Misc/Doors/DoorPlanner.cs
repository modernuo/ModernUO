using System;
using System.Collections.Generic;

namespace Server.Items;

public enum PlannedDoorSource
{
    Scan,
    Override
}

public enum DoorSkipReason
{
    None,
    Excluded,
    Override
}

/// <summary>
/// A door to place. <see cref="Location"/> Z is the placement Z (the lower of the two frames for a scanned door);
/// <see cref="FrameZ"/> is the other frame's Z. Both halves of a scanned double door share a non-zero
/// <see cref="PairId"/>.
/// </summary>
public sealed record PlannedDoor(
    Type Type,
    DoorFacing Facing,
    int Hue,
    Point3D Location,
    PlannedDoorSource Source,
    int PairId,
    int FrameZ
);

public readonly struct SkippedDoor(PlannedDoor door, DoorSkipReason reason)
{
    public PlannedDoor Door { get; } = door;
    public DoorSkipReason Reason { get; } = reason;
}

public static class DoorPlanner
{
    /// <summary>Doors closer than this in Z at the same x, y are the same door spot.</summary>
    public const int SameSpotZ = 16;

    // Fewer override doors than this say nothing about whether the map is the stock one.
    private const int MinDoorsToMatch = 10;

    /// <summary>
    /// The doors a map's door data places (see <see cref="DoorData.ForMap"/>): its override doors, then what the frame
    /// scan finds in its scan areas, filtered by <see cref="Resolve"/>.
    /// </summary>
    public static (List<PlannedDoor> Doors, List<SkippedDoor> Skipped) Plan(DoorFacetData data, Map map) =>
        Resolve(data, Scan(map, data.Scan));

    /// <summary>
    /// The override doors, then <paramref name="scanned"/> minus doors in an excluded area or at an override's spot.
    /// A double door (adjacent entries sharing a non-zero <see cref="PlannedDoor.PairId"/>) with an excluded half is
    /// skipped whole; one with a half under an override keeps its other half as a single door.
    /// </summary>
    public static (List<PlannedDoor> Doors, List<SkippedDoor> Skipped) Resolve(
        DoorFacetData data, List<PlannedDoor> scanned
    )
    {
        List<PlannedDoor> doors = [];
        List<SkippedDoor> skipped = [];

        for (var i = 0; i < data.Doors.Length; i++)
        {
            var o = data.Doors[i];
            doors.Add(
                new PlannedDoor(o.Type, o.Facing, o.Hue, o.Location, PlannedDoorSource.Override, 0, o.Location.Z)
            );
        }

        for (var i = 0; i < scanned.Count; i++)
        {
            var door = scanned[i];
            if (door.PairId != 0 && i + 1 < scanned.Count && scanned[i + 1].PairId == door.PairId)
            {
                AddScannedPair(data, doors, skipped, door, scanned[++i]);
            }
            else
            {
                AddScanned(data, doors, skipped, door);
            }
        }

        return (doors, skipped);
    }

    /// <summary>
    /// False when the map is not the one the data was made for: fewer than half of its override doors stand next to a
    /// wall. Too few overrides to judge by count as a match.
    /// </summary>
    public static bool MatchesMap(DoorFacetData data, Map map)
    {
        var doors = data.Doors;
        if (doors.Length < MinDoorsToMatch)
        {
            return true;
        }

        var matched = 0;
        for (var i = 0; i < doors.Length; i++)
        {
            var p = doors[i].Location;
            if (HasWall(map, p.X - 1, p.Y, p.Z) || HasWall(map, p.X + 1, p.Y, p.Z) ||
                HasWall(map, p.X, p.Y - 1, p.Z) || HasWall(map, p.X, p.Y + 1, p.Z))
            {
                matched++;
            }
        }

        return matched * 2 >= doors.Length;
    }

    private static bool HasWall(Map map, int x, int y, int z)
    {
        foreach (var tile in map.Tiles.GetStaticTiles(x, y))
        {
            if (Math.Abs(tile.Z - z) <= 2 && TileData.ItemTable[tile.ID & TileData.MaxItemValue].Wall)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The doors between wall frames: those a <see cref="DoorFramePattern"/> names first, so they win the spot, then a
    /// <c>DarkWoodDoor</c> in every other opening.
    /// </summary>
    private static List<PlannedDoor> Scan(Map map, Rectangle2D[] areas)
    {
        List<PlannedDoor> matched = [];
        List<PlannedDoor> plain = [];
        var nextPairId = 1;

        for (var r = 0; r < areas.Length; r++)
        {
            var area = areas[r];
            for (var rx = 0; rx < area.Width; ++rx)
            {
                for (var ry = 0; ry < area.Height; ++ry)
                {
                    var vx = rx + area.X;
                    var vy = ry + area.Y;

                    foreach (var tile in map.Tiles.GetStaticTiles(vx, vy))
                    {
                        var isWest = DoorGenerator.IsWestFrame(tile.ID);
                        var isNorth = !isWest && DoorGenerator.IsNorthFrame(tile.ID);
                        ScanOpening(map, vx, vy, tile, true, isWest, matched, plain, ref nextPairId);
                        ScanOpening(map, vx, vy, tile, false, isNorth, matched, plain, ref nextPairId);
                    }
                }
            }
        }

        matched.AddRange(plain);
        return matched;
    }

    /// <summary>Adds the door between <paramref name="tile"/> and the nearest wall that frames one with it.</summary>
    private static void ScanOpening(
        Map map, int x, int y, StaticTile tile, bool eastWest, bool isFrame,
        List<PlannedDoor> matched, List<PlannedDoor> plain, ref int nextPairId
    )
    {
        for (var width = 2; width <= 3; width++)
        {
            var toX = eastWest ? x + width : x;
            var toY = eastWest ? y : y + width;

            if (FindPattern(map, toX, toY, tile, eastWest, width, out var newZ) is { } pattern)
            {
                AddOpening(
                    matched, pattern.Type, pattern.Facing, pattern.SecondFacing, x, y, tile.Z, newZ, eastWest,
                    ref nextPairId
                );
                return;
            }

            if (isFrame && FindFrame(map, toX, toY, tile.Z, eastWest, out newZ))
            {
                var (first, second) = (eastWest, width) switch
                {
                    (true, 2)  => (DoorFacing.WestCW, (DoorFacing?)null),
                    (true, _)  => (DoorFacing.WestCW, DoorFacing.EastCCW),
                    (false, 2) => (DoorFacing.SouthCW, null),
                    (false, _) => (DoorFacing.NorthCCW, DoorFacing.SouthCW)
                };

                AddOpening(
                    plain, typeof(DarkWoodDoor), first, second, x, y, tile.Z, newZ, eastWest, ref nextPairId
                );
                return;
            }
        }
    }

    private static void AddOpening(
        List<PlannedDoor> doors, Type type, DoorFacing facing, DoorFacing? secondFacing, int x, int y, int z, int newZ,
        bool eastWest, ref int nextPairId
    )
    {
        var pairId = secondFacing == null ? 0 : nextPairId++;
        var (dx, dy) = eastWest ? (1, 0) : (0, 1);

        doors.Add(Scanned(type, x + dx, y + dy, z, newZ, facing, pairId));
        if (secondFacing is { } second)
        {
            doors.Add(Scanned(type, x + dx * 2, y + dy * 2, z, newZ, second, pairId));
        }
    }

    private static PlannedDoor Scanned(Type type, int x, int y, int z, int newZ, DoorFacing facing, int pairId) =>
        new(
            type,
            facing,
            0,
            new Point3D(x, y, Math.Min(z, newZ)),
            PlannedDoorSource.Scan,
            pairId,
            Math.Max(z, newZ)
        );

    private static DoorFramePattern FindPattern(
        Map map, int x, int y, StaticTile from, bool eastWest, int width, out int newZ
    )
    {
        var patterns = DoorFramePattern.All;
        for (var i = 0; i < patterns.Length; i++)
        {
            var pattern = patterns[i];
            if (pattern.From != from.ID || pattern.EastWest != eastWest || pattern.Width != width)
            {
                continue;
            }

            foreach (var tile in map.Tiles.GetStaticTiles(x, y))
            {
                if (tile.ID == pattern.To && Math.Abs(tile.Z - from.Z) <= 1)
                {
                    newZ = tile.Z;
                    return pattern;
                }
            }
        }

        newZ = -1;
        return null;
    }

    private static bool FindFrame(Map map, int x, int y, int z, bool east, out int newZ)
    {
        foreach (var tile in map.Tiles.GetStaticTiles(x, y))
        {
            if (!(east ? DoorGenerator.IsEastFrame(tile.ID) : DoorGenerator.IsSouthFrame(tile.ID)))
            {
                continue;
            }

            var delta = tile.Z - z;
            if (delta is >= -1 and <= 1)
            {
                newZ = tile.Z;
                return true;
            }
        }

        newZ = -1;
        return false;
    }

    private static void AddScanned(
        DoorFacetData data, List<PlannedDoor> doors, List<SkippedDoor> skipped, PlannedDoor door
    )
    {
        var reason = SkipReason(data, door);
        if (reason == DoorSkipReason.None)
        {
            doors.Add(door);
        }
        else
        {
            skipped.Add(new SkippedDoor(door, reason));
        }
    }

    private static void AddScannedPair(
        DoorFacetData data, List<PlannedDoor> doors, List<SkippedDoor> skipped, PlannedDoor first, PlannedDoor second
    )
    {
        var firstReason = SkipReason(data, first);
        var secondReason = SkipReason(data, second);

        if (firstReason == DoorSkipReason.None && secondReason == DoorSkipReason.None)
        {
            doors.Add(first);
            doors.Add(second);
            return;
        }

        // An override on one half replaces only that half: the data names a different door there, while the scan's
        // other half matches what the world has always had.
        if (firstReason == DoorSkipReason.Override && secondReason == DoorSkipReason.None)
        {
            skipped.Add(new SkippedDoor(first, firstReason));
            doors.Add(second with { PairId = 0 });
            return;
        }

        if (secondReason == DoorSkipReason.Override && firstReason == DoorSkipReason.None)
        {
            doors.Add(first with { PairId = 0 });
            skipped.Add(new SkippedDoor(second, secondReason));
            return;
        }

        skipped.Add(new SkippedDoor(first, firstReason != DoorSkipReason.None ? firstReason : secondReason));
        skipped.Add(new SkippedDoor(second, secondReason != DoorSkipReason.None ? secondReason : firstReason));
    }

    private static DoorSkipReason SkipReason(DoorFacetData data, PlannedDoor door)
    {
        var location = door.Location;

        for (var i = 0; i < data.Doors.Length; i++)
        {
            var o = data.Doors[i].Location;
            if (o.X == location.X && o.Y == location.Y && Math.Abs(o.Z - location.Z) < SameSpotZ)
            {
                return DoorSkipReason.Override;
            }
        }

        for (var i = 0; i < data.Exclude.Length; i++)
        {
            if (data.Exclude[i].Contains(new Point2D(location.X, location.Y)))
            {
                return DoorSkipReason.Excluded;
            }
        }

        return DoorSkipReason.None;
    }
}
