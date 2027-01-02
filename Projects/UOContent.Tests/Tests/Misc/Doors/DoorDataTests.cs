using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Items;
using Xunit;

namespace UOContent.Tests.Doors;

[Collection("Sequential UOContent Tests")]
public class DoorDataTests : IDisposable
{
    private readonly string _dir;

    public DoorDataTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"muo-doors-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private string Write(string name, string json)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void Load_FullFile_ParsesAllLists()
    {
        var path = Write(
            "britannia.json",
            """
            {
              "maps": ["Trammel", "Felucca"],
              "scan": [{ "x1": 250, "y1": 750, "x2": 775, "y2": 1330 }],
              "exclude": [{ "x1": 1343, "y1": 1743, "x2": 1345, "y2": 1744 }],
              "doors": [
                {
                  "type": "MetalDoor",
                  "props": { "Facing": "EastCCW", "Hue": 1109 },
                  "at": [[1412, 1621, 30], [1439, 1692, 0]]
                }
              ]
            }
            """
        );

        var data = DoorData.Load(path);

        Assert.Equal([Map.Trammel, Map.Felucca], data.Maps);
        Assert.Equal([new Rectangle2D(new Point2D(250, 750), new Point2D(775, 1330))], data.Scan);
        Assert.Equal([new Rectangle2D(new Point2D(1343, 1743), new Point2D(1345, 1744))], data.Exclude);
        Assert.Equal(2, data.Doors.Length);
        Assert.Equal(
            new DoorOverride(typeof(MetalDoor), DoorFacing.EastCCW, 1109, new Point3D(1412, 1621, 30)),
            data.Doors[0]
        );
        Assert.Equal(new Point3D(1439, 1692, 0), data.Doors[1].Location);
    }

    [Fact]
    public void Load_NoProps_FacingWestCWHueZero()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "doors": [{ "type": "DarkWoodDoor", "at": [[1, 2, 3]] }] }""");

        var door = Assert.Single(DoorData.Load(path).Doors);

        Assert.Equal(DoorFacing.WestCW, door.Facing);
        Assert.Equal(0, door.Hue);
    }

    [Fact]
    public void Load_OnlyMaps_AllListsEmpty()
    {
        var data = DoorData.Load(Write("ilshenar.json", """{ "maps": ["Ilshenar"] }"""));

        Assert.Empty(data.Scan);
        Assert.Empty(data.Exclude);
        Assert.Empty(data.Doors);
        Assert.Equal([Map.Ilshenar], data.Maps);
    }

    [Fact]
    public void Load_UnknownType_ThrowsWithPathAndIndex()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "doors": [{ "type": "NoSuchDoor", "at": [[1, 2, 3]] }] }""");

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));

        Assert.Contains("malas.json", ex.Message);
        Assert.Contains("doors[0]", ex.Message);
    }

    [Fact]
    public void Load_NonDoorType_Throws()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "doors": [{ "type": "Static", "at": [[1, 2, 3]] }] }""");

        Assert.Throws<JsonException>(() => DoorData.Load(path));
    }

    [Fact]
    public void Load_UnknownFacing_Throws()
    {
        var path = Write(
            "malas.json",
            """{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "props": { "Facing": "Sideways" }, "at": [[1, 2, 3]] }] }"""
        );

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains("malas.json", ex.Message);
        Assert.Contains("doors[0].props.Facing", ex.Message);
    }

    [Fact]
    public void Load_HexStringHue_ThrowsWithPathAndIndex()
    {
        var path = Write(
            "malas.json",
            """{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "props": { "Hue": "0x481" }, "at": [[1, 2, 3]] }] }"""
        );

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains(path, ex.Message);
        Assert.Contains("doors[0]", ex.Message);
    }

    [Theory]
    [InlineData("""{ "maps": ["Malas"], "doors": [null] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [[1, 2, "3"]] }] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [[1, 2]] }] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [[1, 2, 3, 4]] }] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [null] }] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [[99999, 2, 3]] }] }""")]
    [InlineData("""{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "at": [[1, -2, 3]] }] }""")]
    public void Load_BadRecordOrPoint_ThrowsWithPathAndIndex(string json)
    {
        var path = Write("malas.json", json);

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains(path, ex.Message);
        Assert.Contains("doors[0]", ex.Message);
    }

    [Fact]
    public void Load_ScanNotAList_ThrowsWithPath()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "scan": {} }""");

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains(path, ex.Message);
    }

    [Fact]
    public void Load_TypeWithoutDoorGraphics_Throws()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "doors": [{ "type": "PortcullisNS", "at": [[1, 2, 3]] }] }""");

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains("PortcullisNS", ex.Message);
    }

    [Fact]
    public void Load_FacingWithoutGraphics_Throws()
    {
        // No facing given means WestCW, which this door has no graphics for.
        var path = Write("malas.json", """{ "maps": ["Malas"], "doors": [{ "type": "SunDoor", "at": [[1, 2, 3]] }] }""");

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains("SunDoor", ex.Message);
        Assert.Contains("WestCW", ex.Message);
    }

    [Fact]
    public void Load_UndefinedNumericFacing_Throws()
    {
        var path = Write(
            "malas.json",
            """{ "maps": ["Malas"], "doors": [{ "type": "MetalDoor", "props": { "Facing": "99" }, "at": [[1, 2, 3]] }] }"""
        );

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains("99", ex.Message);
    }

    [Fact]
    public void Load_BadRectangle_Throws()
    {
        var path = Write("malas.json", """{ "maps": ["Malas"], "scan": [[1, 2, 3]] }""");

        Assert.Throws<JsonException>(() => DoorData.Load(path));
    }

    [Fact]
    public void Load_MalformedJson_ThrowsWithPath()
    {
        var ex = Assert.Throws<JsonException>(() => DoorData.Load(Write("malas.json", "{")));

        Assert.Contains("malas.json", ex.Message);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "maps": [] }""")]
    [InlineData("""{ "maps": "Malas" }""")]
    [InlineData("""{ "maps": [null] }""")]
    [InlineData("""{ "maps": ["Moon"] }""")]
    [InlineData("""{ "maps": ["Internal"] }""")]
    public void Load_MissingOrUnknownMaps_ThrowsWithPath(string json)
    {
        var path = Write("malas.json", json);

        var ex = Assert.Throws<JsonException>(() => DoorData.Load(path));
        Assert.Contains(path, ex.Message);
        Assert.Contains("maps", ex.Message);
    }

    [Fact]
    public void LoadAll_MissingDirectory_ReturnsEmpty() =>
        Assert.Empty(DoorData.LoadAll(Path.Combine(_dir, "nope")));

    [Fact]
    public void LoadAll_OrdinalByFileName()
    {
        Write("b.json", """{ "maps": ["Malas"] }""");
        Write("a.json", """{ "maps": ["Trammel"] }""");

        Assert.Equal([Map.Trammel, Map.Malas], DoorData.LoadAll(_dir).Select(d => d.Maps[0]));
    }

    private static DoorFacetData FacetFile(
        Map[] maps, Rectangle2D[] scan, Rectangle2D[] exclude, params Point3D[] doors
    ) =>
        new()
        {
            Maps = maps,
            Scan = scan,
            Exclude = exclude,
            Doors = Array.ConvertAll(doors, p => new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, p))
        };

    [Fact]
    public void ForMap_MergesEveryFileForTheMap()
    {
        var area = new Rectangle2D(new Point2D(0, 0), new Point2D(10, 10));
        var spot = new Rectangle2D(new Point2D(5, 5), new Point2D(6, 6));
        List<DoorFacetData> files =
        [
            FacetFile([Map.Trammel, Map.Felucca], [area], [], new Point3D(1, 1, 0)),
            FacetFile([Map.Felucca], [], [], new Point3D(2, 2, 0)),
            FacetFile([Map.Trammel], [], [spot], new Point3D(3, 3, 0))
        ];

        var trammel = DoorData.ForMap(files, Map.Trammel);
        var felucca = DoorData.ForMap(files, Map.Felucca);

        Assert.Equal([area], trammel.Scan);
        Assert.Equal([spot], trammel.Exclude);
        Assert.Equal([new Point3D(1, 1, 0), new Point3D(3, 3, 0)], trammel.Doors.Select(d => d.Location));
        Assert.Equal([Map.Trammel], trammel.Maps);
        Assert.Equal([new Point3D(1, 1, 0), new Point3D(2, 2, 0)], felucca.Doors.Select(d => d.Location));
        Assert.Empty(felucca.Exclude);
        Assert.Null(DoorData.ForMap(files, Map.Malas));
    }
}
