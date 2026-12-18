using System;
using System.Collections.Generic;
using Server.Logging;

namespace Server.Items;

/// <summary>
/// Places planned doors so a re-run changes nothing: a door already standing at a spot (same x, y, within
/// <see cref="DoorPlanner.SameSpotZ"/> in Z, compared closed) is kept when it is the same type and facing, and replaced
/// otherwise; a scanned door never replaces a door of another type. A spot keeps one door; any other door on it is
/// removed.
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

        // Each planned door first claims the door already standing exactly where it belongs, so no other planned door
        // at a nearby Z deletes it.
        var claims = new BaseDoor[doors.Count];
        var claimed = new HashSet<BaseDoor>();
        for (var i = 0; i < doors.Count; i++)
        {
            var match = FindExact(doors[i], map, claimed);
            if (match != null)
            {
                claims[i] = match;
                claimed.Add(match);
            }
        }

        var existing = new List<BaseDoor>();
        for (var i = 0; i < doors.Count; i++)
        {
            var planned = doors[i];

            if (planned.PairId != 0 && i + 1 < doors.Count && doors[i + 1].PairId == planned.PairId)
            {
                var (a, aOutcome) = Resolve(planned, claims[i], map, existing, claimed);
                var (b, bOutcome) = Resolve(doors[i + 1], claims[i + 1], map, existing, claimed);
                i++;

                if (a == null || b == null)
                {
                    // A double door is placed whole or not at all.
                    if (aOutcome is Outcome.Placed or Outcome.Replaced)
                    {
                        Delete(a);
                    }
                    else
                    {
                        Count(aOutcome);
                    }

                    if (bOutcome is Outcome.Placed or Outcome.Replaced)
                    {
                        Delete(b);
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

            var (door, outcome) = Resolve(planned, claims[i], map, existing, claimed);
            Count(outcome);

            if (door != null && planned.Source == PlannedDoorSource.Override && !IsLinked(door))
            {
                LinkToNeighbor(door, map);
            }
        }

        return (placed, kept, replaced);
    }

    /// <summary>
    /// Deletes the scanned doors standing exactly where <paramref name="doors"/> say: a <c>DarkWoodDoor</c> of that
    /// facing at that spot. Any other door there is left alone. Returns how many were deleted.
    /// </summary>
    public static int Remove(IReadOnlyList<PlannedDoor> doors, Map map)
    {
        var removed = 0;
        var none = new HashSet<BaseDoor>();
        for (var i = 0; i < doors.Count; i++)
        {
            var door = FindExact(doors[i], map, none);
            if (door != null)
            {
                Delete(door);
                removed++;
            }
        }

        return removed;
    }

    private static BaseDoor FindExact(PlannedDoor planned, Map map, HashSet<BaseDoor> claimed)
    {
        var closedId = ClosedIdFor(planned.Type, planned.Facing);
        foreach (var door in map.GetItemsInRange<BaseDoor>(planned.Location, 1))
        {
            if (door.GetType() == planned.Type && door.ClosedId == closedId &&
                ClosedLocation(door) == planned.Location && !claimed.Contains(door))
            {
                return door;
            }
        }

        return null;
    }

    private static (BaseDoor Door, Outcome Outcome) Resolve(
        PlannedDoor planned, BaseDoor claim, Map map, List<BaseDoor> existing, HashSet<BaseDoor> claimed
    )
    {
        var location = planned.Location;
        var scanned = planned.Source == PlannedDoorSource.Scan;

        // An open door stands one tile off its closed spot.
        existing.Clear();
        var foreign = false;
        foreach (var door in map.GetItemsInRange<BaseDoor>(location, 1))
        {
            if (door == claim || claimed.Contains(door) || !IsAtSpot(door, location))
            {
                continue;
            }

            // The scan places DarkWoodDoors and never removes another kind of door, as it never could before.
            if (scanned && door.GetType() != typeof(DarkWoodDoor))
            {
                foreign = true;
                continue;
            }

            existing.Add(door);
        }

        // One door per spot: worlds where DoorGen and Decorate both ran have two doors on some tiles.
        for (var i = 0; i < existing.Count; i++)
        {
            Delete(existing[i]);
        }

        if (claim != null)
        {
            if (planned.Hue != 0)
            {
                claim.Hue = planned.Hue;
            }

            return (claim, Outcome.Kept);
        }

        if (foreign)
        {
            return (null, Outcome.None);
        }

        if (scanned)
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
        claimed.Add(newDoor);
        return (newDoor, existing.Count > 0 ? Outcome.Replaced : Outcome.Placed);
    }

    // BaseDoor.OnDelete clears only its own link; the partner would keep pointing at the deleted door.
    private static void Delete(BaseDoor door)
    {
        if (door.Link?.Link == door)
        {
            door.Link.Link = null;
        }

        door.Delete();
    }

    private static bool IsLinked(BaseDoor door) => door.Link is { Deleted: false };

    private static Point3D ClosedLocation(BaseDoor door) =>
        door.Open
            ? new Point3D(door.X - door.Offset.X, door.Y - door.Offset.Y, door.Z - door.Offset.Z)
            : door.Location;

    private static bool IsAtSpot(BaseDoor door, Point3D location)
    {
        var p = ClosedLocation(door);
        return p.X == location.X && p.Y == location.Y && Math.Abs(p.Z - location.Z) < DoorPlanner.SameSpotZ;
    }

    private static void LinkToNeighbor(BaseDoor door, Map map)
    {
        var type = door.GetType();
        foreach (var other in map.GetItemsInRange<BaseDoor>(door.Location, 1))
        {
            if (other != door && !IsLinked(other) && other.Z == door.Z && other.GetType() == type)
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
