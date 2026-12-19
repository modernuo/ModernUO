using System;
using System.Collections.Generic;

namespace Server.Items;

/// <summary>Static tiles at a location, as (item ID, Z).</summary>
public interface IStaticSource
{
    void GetStatics(int x, int y, List<(int Id, int Z)> into);
}

public sealed class MapStaticSource : IStaticSource
{
    private readonly Map _map;

    public MapStaticSource(Map map) => _map = map;

    public void GetStatics(int x, int y, List<(int Id, int Z)> into)
    {
        foreach (var tile in _map.Tiles.GetStaticTiles(x, y))
        {
            into.Add((tile.ID, tile.Z));
        }
    }
}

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

    /// <summary>
    /// The doors a map's door data places (see <see cref="DoorData.ForMap"/>): its override doors, then what the frame
    /// scan finds in its scan areas, minus scanned doors in an excluded area or at an override's spot. A double door
    /// with an excluded half is skipped whole; one with a half under an override keeps its other half as a single
    /// door.
    /// </summary>
    public static (List<PlannedDoor> Doors, List<SkippedDoor> Skipped) Plan(DoorFacetData data, IStaticSource statics)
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

        List<(int Id, int Z)> tiles = [];
        List<(int Id, int Z)> frames = [];
        var nextPairId = 1;

        for (var r = 0; r < data.Scan.Length; r++)
        {
            var area = data.Scan[r];
            for (var rx = 0; rx < area.Width; ++rx)
            {
                for (var ry = 0; ry < area.Height; ++ry)
                {
                    var vx = rx + area.X;
                    var vy = ry + area.Y;

                    tiles.Clear();
                    statics.GetStatics(vx, vy, tiles);

                    for (var t = 0; t < tiles.Count; t++)
                    {
                        var (id, z) = tiles[t];
                        int newZ;

                        if (DoorGenerator.IsWestFrame(id))
                        {
                            if (FindFrame(statics, frames, vx + 2, vy, z, east: true, out newZ))
                            {
                                AddScanned(data, doors, skipped, Scanned(vx + 1, vy, z, newZ, DoorFacing.WestCW, 0));
                            }
                            else if (FindFrame(statics, frames, vx + 3, vy, z, east: true, out newZ))
                            {
                                var pairId = nextPairId++;
                                AddScannedPair(
                                    data,
                                    doors,
                                    skipped,
                                    Scanned(vx + 1, vy, z, newZ, DoorFacing.WestCW, pairId),
                                    Scanned(vx + 2, vy, z, newZ, DoorFacing.EastCCW, pairId)
                                );
                            }
                        }
                        else if (DoorGenerator.IsNorthFrame(id))
                        {
                            if (FindFrame(statics, frames, vx, vy + 2, z, east: false, out newZ))
                            {
                                AddScanned(data, doors, skipped, Scanned(vx, vy + 1, z, newZ, DoorFacing.SouthCW, 0));
                            }
                            else if (FindFrame(statics, frames, vx, vy + 3, z, east: false, out newZ))
                            {
                                var pairId = nextPairId++;
                                AddScannedPair(
                                    data,
                                    doors,
                                    skipped,
                                    Scanned(vx, vy + 1, z, newZ, DoorFacing.NorthCCW, pairId),
                                    Scanned(vx, vy + 2, z, newZ, DoorFacing.SouthCW, pairId)
                                );
                            }
                        }
                    }
                }
            }
        }

        return (doors, skipped);
    }

    private static PlannedDoor Scanned(int x, int y, int z, int newZ, DoorFacing facing, int pairId) =>
        new(
            typeof(DarkWoodDoor),
            facing,
            0,
            new Point3D(x, y, Math.Min(z, newZ)),
            PlannedDoorSource.Scan,
            pairId,
            Math.Max(z, newZ)
        );

    private static bool FindFrame(
        IStaticSource statics, List<(int Id, int Z)> frames, int x, int y, int z, bool east, out int newZ
    )
    {
        frames.Clear();
        statics.GetStatics(x, y, frames);

        for (var i = 0; i < frames.Count; i++)
        {
            var (id, tileZ) = frames[i];
            if (!(east ? DoorGenerator.IsEastFrame(id) : DoorGenerator.IsSouthFrame(id)))
            {
                continue;
            }

            var delta = tileZ - z;
            if (delta is >= -1 and <= 1)
            {
                newZ = tileZ;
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
