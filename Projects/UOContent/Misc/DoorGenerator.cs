using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Items;
using Server.Logging;
using Server.Network;

namespace Server;

public static class DoorGenerator
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(DoorGenerator));

    private static readonly int[] _southFrames =
    {
        0x0006,
        0x0008,
        0x000B,
        0x001A,
        0x001B,
        0x001F,
        0x0038,
        0x0057,
        0x0059,
        0x005B,
        0x005D,
        0x0080,
        0x0081,
        0x0082,
        0x0084,
        0x0090,
        0x0091,
        0x0094,
        0x0096,
        0x0099,
        0x00A6,
        0x00A7,
        0x00AA,
        0x00AE,
        0x00B0,
        0x00B3,
        0x00C7,
        0x00C9,
        0x00F8,
        0x00FA,
        0x00FD,
        0x00FE,
        0x0100,
        0x0103,
        0x0104,
        0x0106,
        0x0109,
        0x0127,
        0x0129,
        0x012B,
        0x012D,
        0x012F,
        0x0131,
        0x0132,
        0x0134,
        0x0135,
        0x0137,
        0x0139,
        0x013B,
        0x014C,
        0x014E,
        0x014F,
        0x0151,
        0x0153,
        0x0155,
        0x0157,
        0x0158,
        0x015A,
        0x015D,
        0x015E,
        0x015F,
        0x0162,
        0x01CF,
        0x01D1,
        0x01D4,
        0x01FF,
        0x0204,
        0x0206,
        0x0208,
        0x020A
    };

    private static readonly int[] _northFrames =
    {
        0x0006,
        0x0008,
        0x000D,
        0x001A,
        0x001B,
        0x0020,
        0x003A,
        0x0057,
        0x0059,
        0x005B,
        0x005D,
        0x0080,
        0x0081,
        0x0082,
        0x0084,
        0x0090,
        0x0091,
        0x0094,
        0x0096,
        0x0099,
        0x00A6,
        0x00A7,
        0x00AC,
        0x00AE,
        0x00B0,
        0x00C7,
        0x00C9,
        0x00F8,
        0x00FA,
        0x00FD,
        0x00FE,
        0x0100,
        0x0103,
        0x0104,
        0x0106,
        0x0109,
        0x0127,
        0x0129,
        0x012B,
        0x012D,
        0x012F,
        0x0131,
        0x0132,
        0x0134,
        0x0135,
        0x0137,
        0x0139,
        0x013B,
        0x014C,
        0x014E,
        0x014F,
        0x0151,
        0x0153,
        0x0155,
        0x0157,
        0x0158,
        0x015A,
        0x015D,
        0x015E,
        0x015F,
        0x0162,
        0x01CF,
        0x01D1,
        0x01D4,
        0x01FF,
        0x0201,
        0x0204,
        0x0208,
        0x020A
    };

    private static readonly int[] _eastFrames =
    {
        0x0007,
        0x000A,
        0x001A,
        0x001C,
        0x001E,
        0x0037,
        0x0058,
        0x0059,
        0x005C,
        0x005E,
        0x0080,
        0x0081,
        0x0082,
        0x0084,
        0x0090,
        0x0092,
        0x0095,
        0x0097,
        0x0098,
        0x00A6,
        0x00A8,
        0x00AB,
        0x00AE,
        0x00AF,
        0x00B2,
        0x00C7,
        0x00C8,
        0x00EA,
        0x00F8,
        0x00F9,
        0x00FC,
        0x00FE,
        0x00FF,
        0x0102,
        0x0104,
        0x0105,
        0x0108,
        0x0127,
        0x0128,
        0x012B,
        0x012C,
        0x012E,
        0x0130,
        0x0132,
        0x0133,
        0x0135,
        0x0136,
        0x0138,
        0x013A,
        0x014C,
        0x014D,
        0x014F,
        0x0150,
        0x0152,
        0x0154,
        0x0156,
        0x0158,
        0x0159,
        0x015C,
        0x015E,
        0x0160,
        0x0163,
        0x01CF,
        0x01D0,
        0x01D3,
        0x01FF,
        0x0203,
        0x0205,
        0x0207,
        0x0209
    };

    private static readonly int[] _westFrames =
    {
        0x0007,
        0x000C,
        0x001A,
        0x001C,
        0x0021,
        0x0039,
        0x0058,
        0x0059,
        0x005C,
        0x005E,
        0x0080,
        0x0081,
        0x0082,
        0x0084,
        0x0090,
        0x0092,
        0x0095,
        0x0097,
        0x0098,
        0x00A6,
        0x00A8,
        0x00AD,
        0x00AE,
        0x00AF,
        0x00B5,
        0x00C7,
        0x00C8,
        0x00EA,
        0x00F8,
        0x00F9,
        0x00FC,
        0x00FE,
        0x00FF,
        0x0102,
        0x0104,
        0x0105,
        0x0108,
        0x0127,
        0x0128,
        0x012C,
        0x012E,
        0x0130,
        0x0132,
        0x0133,
        0x0135,
        0x0136,
        0x0138,
        0x013A,
        0x014C,
        0x014D,
        0x014F,
        0x0150,
        0x0152,
        0x0154,
        0x0156,
        0x0158,
        0x0159,
        0x015C,
        0x015E,
        0x0160,
        0x0163,
        0x01CF,
        0x01D0,
        0x01D3,
        0x01FF,
        0x0200,
        0x0203,
        0x0207,
        0x0209
    };

    public static void Configure()
    {
        CommandSystem.Register("DoorGen", AccessLevel.Developer, DoorGen_OnCommand);
    }

    [Usage("DoorGen [report]")]
    [Description("Generates doors from the door scan and Data/Doors overrides.")]
    public static void DoorGen_OnCommand(CommandEventArgs e)
    {
        if (e.Length > 0 && e.GetString(0).InsensitiveEquals("report"))
        {
            Report(e.Mobile);
        }
        else
        {
            Generate();
        }
    }

    public static void Generate()
    {
        World.Broadcast(0x35, true, "Generating doors, please wait.");
        NetState.FlushAll();

        if (!TryLoad(null, out var files))
        {
            return;
        }

        for (var i = 0; i < Map.AllMaps.Count; i++)
        {
            var map = Map.AllMaps[i];
            if (!TryGetData(null, files, map, out var data))
            {
                continue;
            }

            var (doors, skipped) = DoorPlanner.Plan(data, map);
            var (placed, kept, replaced) = DoorPlacer.Place(doors, map);

            List<PlannedDoor> excluded = [];
            for (var s = 0; s < skipped.Count; s++)
            {
                if (skipped[s].Reason == DoorSkipReason.Excluded)
                {
                    excluded.Add(skipped[s].Door);
                }
            }

            var removed = DoorPlacer.Remove(excluded, map);

            World.Broadcast(
                0x35,
                true,
                $"{map}: {placed} placed, {kept} kept, {replaced} replaced, {removed} removed."
            );
        }

        World.Broadcast(0x35, true, "Door generation complete.");
    }

    public static void Report(Mobile from)
    {
        if (!TryLoad(from, out var files))
        {
            return;
        }

        List<(Map, List<PlannedDoor>, List<SkippedDoor>)> plans = [];
        int planned = 0, noRoom = 0, excluded = 0, overridden = 0;

        for (var i = 0; i < Map.AllMaps.Count; i++)
        {
            var map = Map.AllMaps[i];
            if (!TryGetData(from, files, map, out var data))
            {
                continue;
            }

            var (doors, skipped) = DoorPlanner.Plan(data, map);
            plans.Add((map, doors, skipped));

            for (var d = 0; d < doors.Count; d++)
            {
                if (DoorPlacer.HasRoom(doors[d], map))
                {
                    planned++;
                }
                else
                {
                    noRoom++;
                }
            }

            for (var s = 0; s < skipped.Count; s++)
            {
                if (skipped[s].Reason == DoorSkipReason.Excluded)
                {
                    excluded++;
                }
                else
                {
                    overridden++;
                }
            }
        }

        var path = DoorReport.Write(plans, Path.Join(Core.BaseDirectory, "Logs", "doorgen-report.txt"));
        from.SendMessage(
            $"Door report: {planned} doors would be placed, {noRoom} scanned doors have no room, " +
            $"{excluded} excluded, {overridden} replaced by overrides. See {path}."
        );
    }

    private static bool TryGetData(Mobile from, List<DoorFacetData> files, Map map, out DoorFacetData data)
    {
        data = DoorData.ForMap(files, map);
        if (data == null)
        {
            return false;
        }

        if (!DoorPlanner.MatchesMap(data, map))
        {
            Notify(from, $"{map}: skipped, its walls do not match the door data. Is it a custom map?");
            return false;
        }

        return true;
    }

    private static bool TryLoad(Mobile from, out List<DoorFacetData> files)
    {
        var directory = DoorData.DataDirectory;
        try
        {
            files = DoorData.LoadAll(directory);
        }
        catch (JsonException e)
        {
            logger.Error(e, "Failed to load door data");
            Notify(from, $"Door data failed to load: {e.Message}");
            files = null;
            return false;
        }

        if (files.Count == 0)
        {
            Notify(from, $"No door data in {directory}.");
            return false;
        }

        return true;
    }

    private static void Notify(Mobile from, string message)
    {
        if (from != null)
        {
            from.SendMessage(message);
        }
        else
        {
            World.Broadcast(0x35, true, message);
        }
    }

    public static bool IsFrame(int id, int[] list)
    {
        if (id > list[^1])
        {
            return false;
        }

        for (var i = 0; i < list.Length; ++i)
        {
            var delta = id - list[i];

            if (delta < 0)
            {
                return false;
            }

            if (delta == 0)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsNorthFrame(int id) => IsFrame(id, _northFrames);

    public static bool IsSouthFrame(int id) => IsFrame(id, _southFrames);

    public static bool IsWestFrame(int id) => IsFrame(id, _westFrames);

    public static bool IsEastFrame(int id) => IsFrame(id, _eastFrames);
}
