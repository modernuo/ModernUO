using System;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Server.Tests.Regions;

[Collection("Sequential Server Tests")]
public class RegionFileDiscoveryTests : IDisposable
{
    private readonly string _dataDirectory;

    public RegionFileDiscoveryTests()
    {
        _dataDirectory = Path.Combine(Path.GetTempPath(), $"muo-regions-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dataDirectory);
    }

    public void Dispose() => Directory.Delete(_dataDirectory, true);

    private string Touch(string relativePath, string contents = "[]")
    {
        var path = Path.Combine(_dataDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
        return path;
    }

    [Fact]
    public void GetRegionFiles_PackOrderThenOrdinal()
    {
        var lower = Touch(Path.Combine("base", "regions", "b.json"));
        var upper = Touch(Path.Combine("base", "regions", "A.json"));
        Touch(Path.Combine("base", "regions", "notes.txt"));
        var extra = Touch(Path.Combine("extra", "regions", "a.json"));

        var files = RegionJsonSerializer.GetRegionFiles(_dataDirectory, ["base", "extra"]);

        Assert.Equal([upper, lower, extra], files);
    }

    [Fact]
    public void GetRegionFiles_UnselectedPackIgnored()
    {
        var shops = Touch(Path.Combine("base", "regions", "shops.json"));
        Touch(Path.Combine("extra", "regions", "a.json"));

        Assert.Equal([shops], RegionJsonSerializer.GetRegionFiles(_dataDirectory, ["base"]));
    }

    [Fact]
    public void GetRegionFiles_PackWithoutRegionsFolder_Skipped()
    {
        var shops = Touch(Path.Combine("base", "regions", "shops.json"));
        Touch(Path.Combine("empty", "pack.json"), "{}");

        Assert.Equal([shops], RegionJsonSerializer.GetRegionFiles(_dataDirectory, ["base", "empty"]));
    }

    [Fact]
    public void LoadRegionFile_MissingParent_ErrorNamesFileRegionAndParent()
    {
        var path = Touch(
            Path.Combine("base", "regions", "orphans.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Orphan Shop",
                "Parent": {"Name": "No Such Town", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              }
            ]
            """
        );

        var ex = Assert.Throws<JsonException>(() => RegionJsonSerializer.LoadRegionFile(path));

        Assert.Contains("orphans.json", ex.Message);
        Assert.Contains("No Such Town", ex.Message);
        Assert.Contains("Felucca", ex.Message);
        Assert.Null(Region.Find("Orphan Shop", Map.Felucca));
    }

    [Fact]
    public void LoadRegionFiles_ParentsInLaterFiles_RegisterChildrenUnderThem()
    {
        // Files load as a-shops.json, b-buildings.json, c-towns.json, regions.json: each child's parent comes later.
        Touch(Path.Combine("base", "regions", "regions.json"));
        Touch(
            Path.Combine("base", "regions", "a-shops.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Order Shop",
                "Parent": {"Name": "Order Building", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 12, "y1": 12, "x2": 14, "y2": 14}]
              }
            ]
            """
        );
        Touch(
            Path.Combine("base", "regions", "b-buildings.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Order Building",
                "Parent": {"Name": "Order Town", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 11, "y1": 11, "x2": 16, "y2": 16}]
              }
            ]
            """
        );
        Touch(
            Path.Combine("base", "regions", "c-towns.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Order Town",
                "Priority": 50,
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              }
            ]
            """
        );

        var count = RegionJsonSerializer.LoadRegionFiles(RegionJsonSerializer.GetRegionFiles(_dataDirectory, ["base"]));
        var town = Region.Find("Order Town", Map.Felucca);
        var building = Region.Find("Order Building", Map.Felucca);
        var shop = Region.Find("Order Shop", Map.Felucca);

        try
        {
            Assert.Equal(3, count);
            Assert.Same(building, shop.Parent);
            Assert.Same(town, building.Parent);
            Assert.Equal(0, town.ChildLevel);
            Assert.Equal(1, building.ChildLevel);
            Assert.Equal(2, shop.ChildLevel);
            Assert.Contains(shop, building.Children);
            Assert.Contains(building, town.Children);
        }
        finally
        {
            shop?.Unregister();
            building?.Unregister();
            town?.Unregister();
        }
    }

    [Fact]
    public void LoadRegionFiles_ParentCycle_ThrowsAndRegistersNothing()
    {
        var path = Touch(
            Path.Combine("base", "regions", "regions.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Cycle Settled",
                "Priority": 50,
                "Area": [{"x1": 30, "y1": 30, "x2": 32, "y2": 32}]
              },
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Cycle A",
                "Parent": {"Name": "Cycle B", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              },
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Cycle B",
                "Parent": {"Name": "Cycle A", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 12, "y1": 12, "x2": 14, "y2": 14}]
              }
            ]
            """
        );

        var ex = Assert.Throws<JsonException>(() => RegionJsonSerializer.LoadRegionFile(path));

        Assert.Contains("own ancestor", ex.Message);
        Assert.Null(Region.Find("Cycle Settled", Map.Felucca));
        Assert.Null(Region.Find("Cycle A", Map.Felucca));
        Assert.Null(Region.Find("Cycle B", Map.Felucca));
    }

    [Fact]
    public void LoadRegionFiles_MissingParent_RegistersNothingFromAnyFile()
    {
        Touch(
            Path.Combine("base", "regions", "regions.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Untouched Town",
                "Priority": 50,
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              }
            ]
            """
        );
        Touch(
            Path.Combine("base", "regions", "shops.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Stray Shop",
                "Parent": {"Name": "Missing Town", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 12, "y1": 12, "x2": 14, "y2": 14}]
              }
            ]
            """
        );

        Assert.Throws<JsonException>(
            () => RegionJsonSerializer.LoadRegionFiles(RegionJsonSerializer.GetRegionFiles(_dataDirectory, ["base"]))
        );

        Assert.Null(Region.Find("Untouched Town", Map.Felucca));
        Assert.Null(Region.Find("Stray Shop", Map.Felucca));
    }

    [Fact]
    public void LoadRegionFile_OutOfEraChildOfOutOfEraParent_IsSkipped()
    {
        // A region and its parent both outside the expansion: neither registers, and that is not an error.
        var path = Touch(
            Path.Combine("base", "regions", "regions.json"),
            """
            [
              {
                "$type": "Region",
                "MaxExpansion": "None",
                "Map": "Felucca",
                "Name": "Gone Town",
                "Priority": 50,
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              },
              {
                "$type": "Region",
                "MaxExpansion": "None",
                "Map": "Felucca",
                "Name": "Gone Shop",
                "Parent": {"Name": "Gone Town", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 12, "y1": 12, "x2": 14, "y2": 14}]
              }
            ]
            """
        );

        Assert.Equal(0, RegionJsonSerializer.LoadRegionFile(path));
        Assert.Null(Region.Find("Gone Shop", Map.Felucca));
    }

    [Fact]
    public void LoadRegionFile_ChildWithoutMusic_PlaysItsParentsMusic()
    {
        var path = Touch(
            Path.Combine("base", "regions", "regions.json"),
            """
            [
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Music Town",
                "Priority": 50,
                "Music": "Britain1",
                "Area": [{"x1": 10, "y1": 10, "x2": 20, "y2": 20}]
              },
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Quiet Building",
                "Parent": {"Name": "Music Town", "Map": "Felucca"},
                "Priority": 50,
                "Area": [{"x1": 12, "y1": 12, "x2": 14, "y2": 14}]
              },
              {
                "$type": "Region",
                "Map": "Felucca",
                "Name": "Own Music Building",
                "Parent": {"Name": "Music Town", "Map": "Felucca"},
                "Priority": 50,
                "Music": "Tavern01",
                "Area": [{"x1": 16, "y1": 16, "x2": 18, "y2": 18}]
              }
            ]
            """
        );

        RegionJsonSerializer.LoadRegionFile(path);
        var town = Region.Find("Music Town", Map.Felucca);
        var quiet = Region.Find("Quiet Building", Map.Felucca);
        var own = Region.Find("Own Music Building", Map.Felucca);

        try
        {
            Assert.Equal(MusicName.Britain1, quiet.Music);
            Assert.Equal(MusicName.Tavern01, own.Music);
        }
        finally
        {
            quiet.Unregister();
            own.Unregister();
            town.Unregister();
        }
    }
}
