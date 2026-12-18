using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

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
    private static readonly JsonDocumentOptions _options = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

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
        var result = new List<DoorFacetData>();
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
        var maps = new List<Map>();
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
        var scan = new List<Rectangle2D>();
        var exclude = new List<Rectangle2D>();
        var doors = new List<DoorOverride>();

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

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(path), _options);
        }
        catch (JsonException e)
        {
            throw new JsonException($"Failed to read {path}: {e.Message}", e);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException($"{path}: expected an object.");
            }

            try
            {
                return new DoorFacetData
                {
                    Facet = facet,
                    Maps = maps,
                    Scan = ReadRectangles(root, "scan", path),
                    Exclude = ReadRectangles(root, "exclude", path),
                    Doors = ReadDoors(root, path)
                };
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException)
            {
                // A value of the wrong JSON kind, such as a hex string where a number belongs.
                throw new JsonException($"{path}: {e.Message}", e);
            }
        }
    }

    private static Rectangle2D[] ReadRectangles(JsonElement root, string name, string path)
    {
        if (!root.TryGetProperty(name, out var list))
        {
            return [];
        }

        var rectangles = new Rectangle2D[list.GetArrayLength()];
        var i = 0;
        foreach (var element in list.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 4)
            {
                throw new JsonException($"{path}: {name}[{i}] must be [x1, y1, x2, y2].");
            }

            rectangles[i++] = new Rectangle2D(
                new Point2D(element[0].GetInt32(), element[1].GetInt32()),
                new Point2D(element[2].GetInt32(), element[3].GetInt32())
            );
        }

        return rectangles;
    }

    private static DoorOverride[] ReadDoors(JsonElement root, string path)
    {
        if (!root.TryGetProperty("doors", out var list))
        {
            return [];
        }

        var doors = new List<DoorOverride>();
        var index = 0;
        foreach (var record in list.EnumerateArray())
        {
            try
            {
                ReadDoor(record, path, index, doors);
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException)
            {
                throw new JsonException($"{path}: doors[{index}]: {e.Message}", e);
            }

            index++;
        }

        return doors.ToArray();
    }

    private static void ReadDoor(JsonElement record, string path, int index, List<DoorOverride> doors)
    {
        var typeName = record.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;
        var type = typeName == null ? null : AssemblyHandler.FindTypeByName(typeName);
        if (type == null || type.IsAbstract || !type.IsSubclassOf(typeof(BaseDoor)))
        {
            throw new JsonException($"{path}: doors[{index}] type '{typeName}' is not a door type.");
        }

        if (type.GetConstructor([typeof(DoorFacing)]) == null)
        {
            throw new JsonException($"{path}: doors[{index}] type '{typeName}' cannot be built from a facing.");
        }

        var facing = DoorFacing.WestCW;
        var hue = 0;
        if (record.TryGetProperty("props", out var props))
        {
            if (props.TryGetProperty("Facing", out var facingElement) &&
                (!Enum.TryParse(facingElement.GetString(), true, out facing) || !Enum.IsDefined(facing)))
            {
                throw new JsonException(
                    $"{path}: doors[{index}] Facing '{facingElement.GetString()}' is not a door facing."
                );
            }

            if (props.TryGetProperty("Hue", out var hueElement))
            {
                hue = hueElement.GetInt32();
            }
        }

        if (!record.TryGetProperty("at", out var at) || at.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException($"{path}: doors[{index}] has no 'at' list.");
        }

        foreach (var point in at.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() != 3)
            {
                throw new JsonException($"{path}: doors[{index}] 'at' entries must be [x, y, z].");
            }

            var location = new Point3D(point[0].GetInt32(), point[1].GetInt32(), point[2].GetInt32());
            doors.Add(new DoorOverride(type, facing, hue, location));
        }
    }
}
