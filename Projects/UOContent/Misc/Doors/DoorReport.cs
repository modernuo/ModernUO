using System.Collections.Generic;
using System.IO;

namespace Server.Items;

/// <summary>
/// Writes what <c>[DoorGen</c> would do, one line per door: <c>map x y z type facing source reason</c>. Reasons:
/// <c>place</c>, <c>no-room</c> (a scanned door that does not fit), <c>excluded</c> and <c>override</c> (a scanned door skipped), and <c>redundant-override</c> (an
/// override identical to the scanned door it replaces, which can be deleted).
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
                var redundant = door.Source == PlannedDoorSource.Override && door.Hue == 0 && Matches(door, skipped);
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

    private static bool Matches(PlannedDoor door, List<SkippedDoor> skipped)
    {
        for (var i = 0; i < skipped.Count; i++)
        {
            var s = skipped[i];
            if (s.Reason == DoorSkipReason.Override && s.Door.Type == door.Type && s.Door.Facing == door.Facing &&
                s.Door.Location == door.Location)
            {
                return true;
            }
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
