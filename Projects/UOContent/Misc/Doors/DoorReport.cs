using System;
using System.Collections.Generic;
using System.IO;

namespace Server.Items;

/// <summary>
/// Writes what <c>[DoorGen</c> would do, one line per door: <c>map x y z type facing source reason</c>. Reasons:
/// <c>place</c>, <c>no-room</c> (a scanned door that does not fit), <c>excluded</c> and <c>override</c> (a scanned door
/// skipped), and <c>redundant-override</c> (the scan would place the same door without it).
/// </summary>
public static class DoorReport
{
    public static string Write(
        IEnumerable<(Map Map, List<PlannedDoor> Doors, List<SkippedDoor> Skipped)> plans, string path
    )
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var writer = new StreamWriter(path);

        foreach (var (map, doors, skipped) in plans)
        {
            for (var i = 0; i < doors.Count; i++)
            {
                var door = doors[i];
                var redundant = door.Source == PlannedDoorSource.Override && door.Hue == 0 &&
                                IsRedundant(door, skipped, map);
                var reason = redundant ? "redundant-override" : DoorPlacer.HasRoom(door, map) ? "place" : "no-room";
                WriteLine(writer, map, door, reason);
            }

            for (var i = 0; i < skipped.Count; i++)
            {
                var skip = skipped[i];
                WriteLine(writer, map, skip.Door, skip.Reason == DoorSkipReason.Excluded ? "excluded" : "override");
            }
        }

        return path;
    }

    private static bool IsRedundant(PlannedDoor door, List<SkippedDoor> skipped, Map map)
    {
        var l = door.Location;
        for (var i = 0; i < skipped.Count; i++)
        {
            var s = skipped[i];
            var p = s.Door.Location;
            if (s.Reason != DoorSkipReason.Override || p.X != l.X || p.Y != l.Y ||
                Math.Abs(p.Z - l.Z) >= DoorPlanner.SameSpotZ || !map.CanFit(p.X, p.Y, p.Z, 16, false, false))
            {
                continue;
            }

            // The scan can find a doorway more than once, with different doors; the first that fits is the one placed.
            return s.Door.Type == door.Type && s.Door.Facing == door.Facing && p == l;
        }

        return false;
    }

    private static void WriteLine(StreamWriter writer, Map map, PlannedDoor door, string reason)
    {
        var source = door.Source == PlannedDoorSource.Scan ? "scan" : "override";
        var l = door.Location;
        writer.Write($"{map} {l.X} {l.Y} {l.Z} {door.Type.Name} {door.Facing} {source} {reason}\n");
    }
}
