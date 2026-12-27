using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Server.Json;

namespace Server.Items;

/// <summary>A door placed from data instead of the frame scan. <see cref="Hue"/> 0 leaves the door's own hue.</summary>
public sealed record DoorOverride(Type Type, DoorFacing Facing, int Hue, Point3D Location);

/// <summary>
/// One <c>Data/Doors/&lt;facet&gt;.json</c> file: where the frame scan runs, where it places nothing, and the doors
/// placed from data.
/// </summary>
public sealed class DoorFacetData
{
    public string Facet { get; init; }

    public Map[] Maps { get; init; }

    public Rectangle2D[] Scan { get; init; }

    public Rectangle2D[] Exclude { get; init; }

    public DoorOverride[] Doors { get; init; }
}

public static class DoorData
{
    public static string DataDirectory => Path.Join(Core.BaseDirectory, "Data", "Doors");

    /// <summary>The maps a facet file applies to. <c>britannia</c> is both Britannia facets, Trammel first.</summary>
    public static Map[] MapsFor(string facet) =>
        facet switch
        {
            "britannia" => [Map.Trammel, Map.Felucca],
            "felucca"   => [Map.Felucca],
            "trammel"   => [Map.Trammel],
            "ilshenar"  => [Map.Ilshenar],
            "malas"     => [Map.Malas],
            "tokuno"    => [Map.Tokuno],
            "termur"    => [Map.TerMur],
            _           => throw new ArgumentException($"Unknown door facet '{facet}'.", nameof(facet))
        };

    /// <summary>
    /// Every <c>*.json</c> in <paramref name="directory"/>, by ordinal file name; empty when it does not exist.
    /// </summary>
    public static List<DoorFacetData> LoadAll(string directory)
    {
        List<DoorFacetData> result = [];
        if (!Directory.Exists(directory))
        {
            return result;
        }

        var files = Directory.GetFiles(directory, "*.json");
        Array.Sort(files, StringComparer.Ordinal);
        for (var i = 0; i < files.Length; i++)
        {
            result.Add(Load(files[i]));
        }

        return result;
    }

    /// <summary>The maps <paramref name="files"/> apply to, in order of first appearance.</summary>
    public static List<Map> MapsIn(List<DoorFacetData> files)
    {
        List<Map> maps = [];
        for (var i = 0; i < files.Count; i++)
        {
            var fileMaps = files[i].Maps;
            for (var m = 0; m < fileMaps.Length; m++)
            {
                if (!maps.Contains(fileMaps[m]))
                {
                    maps.Add(fileMaps[m]);
                }
            }
        }

        return maps;
    }

    /// <summary>
    /// Everything <paramref name="files"/> say about one map, as a single file: an override or exclusion in
    /// <c>trammel.json</c> must also apply to the doors the <c>britannia.json</c> scan finds on Trammel.
    /// </summary>
    public static DoorFacetData ForMap(List<DoorFacetData> files, Map map)
    {
        List<Rectangle2D> scan = [];
        List<Rectangle2D> exclude = [];
        List<DoorOverride> doors = [];

        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            if (Array.IndexOf(file.Maps, map) < 0)
            {
                continue;
            }

            scan.AddRange(file.Scan);
            exclude.AddRange(file.Exclude);
            doors.AddRange(file.Doors);
        }

        return new DoorFacetData
        {
            Facet = map.Name,
            Maps = [map],
            Scan = scan.ToArray(),
            Exclude = exclude.ToArray(),
            Doors = doors.ToArray()
        };
    }

    public static DoorFacetData Load(string path)
    {
        var facet = Path.GetFileNameWithoutExtension(path);

        Map[] maps;
        try
        {
            maps = MapsFor(facet);
        }
        catch (ArgumentException e)
        {
            throw new JsonException($"{path}: {e.Message}");
        }

        DoorFile file;
        try
        {
            file = JsonConfig.Deserialize<DoorFile>(path);
        }
        catch (JsonException e)
        {
            // The message carries the JSON path, e.g. $.doors[3].props.Hue.
            throw new JsonException($"{path}: {e.Message}", e);
        }

        var records = file?.Doors ?? [];
        List<DoorOverride> doors = [];
        for (var i = 0; i < records.Length; i++)
        {
            var record = records[i];
            if (record == null)
            {
                throw new JsonException($"{path}: doors[{i}] is null.");
            }

            var type = record.Type;
            if (type == null || type.IsAbstract || !type.IsSubclassOf(typeof(BaseDoor)))
            {
                throw new JsonException($"{path}: doors[{i}] type is not a door type.");
            }

            if (DoorGraphics.GetAll(type).IsEmpty)
            {
                throw new JsonException($"{path}: doors[{i}] type '{type.Name}' has no entry in DoorGraphics.");
            }

            var facing = record.Props?.Facing ?? DoorFacing.WestCW;
            if (!Enum.IsDefined(facing))
            {
                throw new JsonException($"{path}: doors[{i}] Facing '{(int)facing}' is not a door facing.");
            }

            if (!DoorGraphics.TryGet(type, facing, out _))
            {
                throw new JsonException($"{path}: doors[{i}] type '{type.Name}' has no graphics for Facing '{facing}'.");
            }

            if (record.At == null)
            {
                throw new JsonException($"{path}: doors[{i}] has no 'at' list.");
            }

            for (var j = 0; j < record.At.Length; j++)
            {
                var at = record.At[j];
                if (at is not { Length: 3 })
                {
                    throw new JsonException($"{path}: doors[{i}].at[{j}] is not an [x, y, z] point.");
                }

                for (var m = 0; m < maps.Length; m++)
                {
                    if (at[0] < 0 || at[1] < 0 || at[0] >= maps[m].Width || at[1] >= maps[m].Height)
                    {
                        throw new JsonException($"{path}: doors[{i}].at[{j}] is outside {maps[m]}.");
                    }
                }

                doors.Add(new DoorOverride(type, facing, record.Props?.Hue ?? 0, new Point3D(at[0], at[1], at[2])));
            }
        }

        return new DoorFacetData
        {
            Facet = facet,
            Maps = maps,
            Scan = file?.Scan ?? [],
            Exclude = file?.Exclude ?? [],
            Doors = doors.ToArray()
        };
    }

    private sealed record DoorFile(
        [property: JsonPropertyName("scan")] Rectangle2D[] Scan,
        [property: JsonPropertyName("exclude")] Rectangle2D[] Exclude,
        [property: JsonPropertyName("doors")] DoorRecord[] Doors
    );

    private sealed record DoorRecord(
        [property: JsonPropertyName("type")] Type Type,
        [property: JsonPropertyName("props")] DoorProps Props,
        [property: JsonPropertyName("at")] int[][] At
    );

    private sealed record DoorProps(DoorFacing Facing = DoorFacing.WestCW, int Hue = 0);
}
