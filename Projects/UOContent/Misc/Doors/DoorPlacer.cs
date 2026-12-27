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

    // Tiledata height of the DarkWoodDoor the scan places.
    private const int DoorHeight = 20;

    private enum Outcome
    {
        None,
        Placed,
        Kept,
        Replaced
    }

    public static (int Placed, int Kept, int Replaced) Place(IReadOnlyList<PlannedDoor> doors, Map map)
    {
        // UOContent skips locals init, so stackalloc memory starts dirty.
        Span<int> counts = stackalloc int[4];
        counts.Clear();

        // Each planned door first claims the door already standing exactly where it belongs, so no other planned door
        // at a nearby Z deletes it.
        var claims = new BaseDoor[doors.Count];
        HashSet<BaseDoor> claimed = [];
        for (var i = 0; i < doors.Count; i++)
        {
            var match = FindExact(doors[i], map, claimed);
            if (match != null)
            {
                claims[i] = match;
                claimed.Add(match);
            }
        }

        List<BaseDoor> existing = [];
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
                        a.Delete();
                    }
                    else
                    {
                        counts[(int)aOutcome]++;
                    }

                    if (bOutcome is Outcome.Placed or Outcome.Replaced)
                    {
                        b.Delete();
                    }
                    else
                    {
                        counts[(int)bOutcome]++;
                    }

                    continue;
                }

                counts[(int)aOutcome]++;
                counts[(int)bOutcome]++;

                // A kept door that staff linked to some other door keeps that link.
                if ((!IsLinked(a) || a.Link == b) && (!IsLinked(b) || b.Link == a))
                {
                    a.Link = b;
                    b.Link = a;
                }

                continue;
            }

            var (door, outcome) = Resolve(planned, claims[i], map, existing, claimed);
            counts[(int)outcome]++;

            if (door != null && planned.Source == PlannedDoorSource.Override && !IsLinked(door))
            {
                LinkToNeighbor(door, map);
            }
        }

        return (counts[(int)Outcome.Placed], counts[(int)Outcome.Kept], counts[(int)Outcome.Replaced]);
    }

    /// <summary>
    /// True when a planned door has a place in the world: an override always does; a scanned door needs a door already
    /// at its spot or room for one.
    /// </summary>
    public static bool HasRoom(PlannedDoor planned, Map map)
    {
        var location = planned.Location;
        if (planned.Source == PlannedDoorSource.Override)
        {
            return true;
        }

        foreach (var door in map.GetItemsInRange<BaseDoor>(location, 1))
        {
            if (IsAtSpot(door, location))
            {
                return true;
            }
        }

        return map.CanFit(location.X, location.Y, location.Z, 16, false, false);
    }

    /// <summary>
    /// Deletes the scanned doors standing exactly where <paramref name="doors"/> say: a <c>DarkWoodDoor</c> of that
    /// facing at that spot, however many are stacked there. Any other door there is left alone. Returns how many were
    /// deleted.
    /// </summary>
    public static int Remove(IReadOnlyList<PlannedDoor> doors, Map map)
    {
        var removed = 0;
        HashSet<BaseDoor> none = [];
        for (var i = 0; i < doors.Count; i++)
        {
            while (FindExact(doors[i], map, none) is { } door)
            {
                door.Delete();
                removed++;
            }
        }

        return removed;
    }

    private static BaseDoor FindExact(PlannedDoor planned, Map map, HashSet<BaseDoor> claimed)
    {
        var closedId = DoorGraphics.GetOrDefault(planned.Type, planned.Facing).ClosedId;
        BaseDoor match = null;
        foreach (var door in map.GetItemsInRange<BaseDoor>(planned.Location, 1))
        {
            if (claimed.Contains(door))
            {
                if (planned.Source == PlannedDoorSource.Scan && Blocks(door, planned.Location))
                {
                    return null;
                }

                continue;
            }

            if (match == null && door.GetType() == planned.Type && door.ClosedId == closedId &&
                door.ClosedLocation == planned.Location)
            {
                match = door;
            }
        }

        return match;
    }

    private static (BaseDoor Door, Outcome Outcome) Resolve(
        PlannedDoor planned, BaseDoor claim, Map map, List<BaseDoor> existing, HashSet<BaseDoor> claimed
    )
    {
        var location = planned.Location;
        var scanned = planned.Source == PlannedDoorSource.Scan;

        // An open door stands one tile off its closed spot.
        existing.Clear();
        var blocked = false;
        foreach (var door in map.GetItemsInRange<BaseDoor>(location, 1))
        {
            if (door == claim)
            {
                continue;
            }

            if (claimed.Contains(door))
            {
                blocked |= scanned && Blocks(door, location);
                continue;
            }

            if (!IsAtSpot(door, location))
            {
                continue;
            }

            // The scan places DarkWoodDoors and never removes another kind of door, as it never could before.
            if (scanned && door.GetType() != typeof(DarkWoodDoor))
            {
                blocked = true;
                continue;
            }

            existing.Add(door);
        }

        // One door per spot: worlds where DoorGen and Decorate both ran have two doors on some tiles.
        for (var i = 0; i < existing.Count; i++)
        {
            existing[i].Delete();
        }

        if (claim != null)
        {
            if (planned.Hue != 0)
            {
                claim.Hue = planned.Hue;
            }

            return (claim, Outcome.Kept);
        }

        if (blocked)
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

    private static bool IsLinked(BaseDoor door) => door.Link is { Deleted: false };

    private static bool IsAtSpot(BaseDoor door, Point3D location)
    {
        var p = door.ClosedLocation;
        return p.X == location.X && p.Y == location.Y && Math.Abs(p.Z - location.Z) < DoorPlanner.SameSpotZ;
    }

    /// <summary>
    /// True when a scanned door at <paramref name="location"/> would overlap <paramref name="door"/> closed. The scan
    /// finds many doorways more than once, and <c>CanFit</c> does not see a door standing open off its spot.
    /// </summary>
    private static bool Blocks(BaseDoor door, Point3D location)
    {
        var p = door.ClosedLocation;
        return p.X == location.X && p.Y == location.Y && p.Z + DoorHeight > location.Z &&
               location.Z + DoorPlanner.SameSpotZ > p.Z;
    }

    private static void LinkToNeighbor(BaseDoor door, Map map)
    {
        var type = door.GetType();
        var location = door.ClosedLocation;

        // Two tiles, because an open neighbor stands one tile off its closed spot.
        foreach (var other in map.GetItemsInRange<BaseDoor>(location, 2))
        {
            if (other == door || IsLinked(other) || other.GetType() != type)
            {
                continue;
            }

            var p = other.ClosedLocation;
            if (p.Z == location.Z && Math.Abs(p.X - location.X) <= 1 && Math.Abs(p.Y - location.Y) <= 1)
            {
                door.Link = other;
                other.Link = door;
                return;
            }
        }
    }
}
