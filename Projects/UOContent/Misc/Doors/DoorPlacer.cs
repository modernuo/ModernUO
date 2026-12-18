using System;
using System.Collections.Generic;
using Server.Logging;

namespace Server.Items;

/// <summary>
/// Places planned doors so a re-run changes nothing: a door already standing at a spot (same x, y, within
/// <see cref="DoorPlanner.SameSpotZ"/> in Z, compared closed) is kept when it is the same type and facing, and replaced
/// otherwise. A spot keeps one door; any other door on it is removed.
/// </summary>
public static class DoorPlacer
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(DoorPlacer));

    // Closed item ID per door type and facing: BaseDoor does not keep its facing, but each facing has its own
    // closed ID.
    private static readonly Dictionary<(Type, DoorFacing), int> _closedIds = [];

    private enum Outcome
    {
        None,
        Placed,
        Kept,
        Replaced
    }

    public static (int Placed, int Kept, int Replaced) Place(IReadOnlyList<PlannedDoor> doors, Map map)
    {
        int placed = 0, kept = 0, replaced = 0;
        var existing = new List<BaseDoor>();

        void Count(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Placed:
                    {
                        placed++;
                        break;
                    }
                case Outcome.Kept:
                    {
                        kept++;
                        break;
                    }
                case Outcome.Replaced:
                    {
                        replaced++;
                        break;
                    }
            }
        }

        for (var i = 0; i < doors.Count; i++)
        {
            var planned = doors[i];

            if (planned.PairId != 0 && i + 1 < doors.Count && doors[i + 1].PairId == planned.PairId)
            {
                var second = doors[++i];
                var (a, aOutcome) = Resolve(planned, map, existing);
                var (b, bOutcome) = Resolve(second, map, existing);

                if (a == null || b == null)
                {
                    // A double door is placed whole or not at all.
                    if (aOutcome is Outcome.Placed or Outcome.Replaced)
                    {
                        a.Delete();
                    }
                    else
                    {
                        Count(aOutcome);
                    }

                    if (bOutcome is Outcome.Placed or Outcome.Replaced)
                    {
                        b.Delete();
                    }
                    else
                    {
                        Count(bOutcome);
                    }

                    continue;
                }

                Count(aOutcome);
                Count(bOutcome);
                a.Link = b;
                b.Link = a;
                continue;
            }

            var (door, outcome) = Resolve(planned, map, existing);
            Count(outcome);

            if (door != null && planned.Source == PlannedDoorSource.Override && door.Link == null)
            {
                LinkToNeighbor(door, map);
            }
        }

        return (placed, kept, replaced);
    }

    private static (BaseDoor Door, Outcome Outcome) Resolve(PlannedDoor planned, Map map, List<BaseDoor> existing)
    {
        var location = planned.Location;
        var closedId = ClosedIdFor(planned.Type, planned.Facing);

        existing.Clear();
        // An open door stands one tile off its closed spot.
        foreach (var door in map.GetItemsInRange<BaseDoor>(location, 1))
        {
            if (IsAtSpot(door, location))
            {
                existing.Add(door);
            }
        }

        BaseDoor match = null;
        for (var i = 0; i < existing.Count; i++)
        {
            var door = existing[i];
            if (door.GetType() == planned.Type && door.ClosedId == closedId)
            {
                match = door;
                break;
            }
        }

        if (match != null)
        {
            // One door per spot: worlds where DoorGen and Decorate both ran have two doors on some tiles.
            for (var i = 0; i < existing.Count; i++)
            {
                if (existing[i] != match)
                {
                    existing[i].Delete();
                }
            }

            if (planned.Hue != 0)
            {
                match.Hue = planned.Hue;
            }

            return (match, Outcome.Kept);
        }

        var replacing = existing.Count > 0;
        for (var i = 0; i < existing.Count; i++)
        {
            existing[i].Delete();
        }

        if (planned.Source == PlannedDoorSource.Scan)
        {
            if (!map.CanFit(location.X, location.Y, location.Z, 16, false, false))
            {
                return (null, Outcome.None);
            }

            if (planned.FrameZ != location.Z)
            {
                logger.Warning(
                    "Door at {X}, {Y} ({Map}) has mismatched Z levels: {Z} != {NewZ}",
                    location.X,
                    location.Y,
                    map,
                    planned.FrameZ,
                    location.Z
                );
            }
        }

        var newDoor = planned.Type.CreateInstance<BaseDoor>(planned.Facing);
        if (planned.Hue != 0)
        {
            newDoor.Hue = planned.Hue;
        }

        newDoor.MoveToWorld(location, map);
        return (newDoor, replacing ? Outcome.Replaced : Outcome.Placed);
    }

    private static bool IsAtSpot(BaseDoor door, Point3D location)
    {
        var p = door.Open
            ? new Point3D(door.X - door.Offset.X, door.Y - door.Offset.Y, door.Z - door.Offset.Z)
            : door.Location;
        return p.X == location.X && p.Y == location.Y && Math.Abs(p.Z - location.Z) < DoorPlanner.SameSpotZ;
    }

    private static void LinkToNeighbor(BaseDoor door, Map map)
    {
        var type = door.GetType();
        foreach (var other in map.GetItemsInRange<BaseDoor>(door.Location, 1))
        {
            if (other != door && other.Link == null && other.Z == door.Z && other.GetType() == type)
            {
                door.Link = other;
                other.Link = door;
                return;
            }
        }
    }

    private static int ClosedIdFor(Type type, DoorFacing facing)
    {
        if (!_closedIds.TryGetValue((type, facing), out var closedId))
        {
            var probe = type.CreateInstance<BaseDoor>(facing);
            closedId = probe.ClosedId;
            probe.Delete();
            _closedIds[(type, facing)] = closedId;
        }

        return closedId;
    }
}
