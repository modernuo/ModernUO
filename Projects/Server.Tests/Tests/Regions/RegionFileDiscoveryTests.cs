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
    public void GetRegionFiles_RegionsJsonFirstThenFolderOrdinal()
    {
        var root = Touch("regions.json");
        var lower = Touch(Path.Combine("Regions", "b.json"));
        var upper = Touch(Path.Combine("Regions", "A.json"));
        Touch(Path.Combine("Regions", "notes.txt"));

        var files = RegionJsonSerializer.GetRegionFiles(_dataDirectory);

        Assert.Equal([root, upper, lower], files);
    }

    [Fact]
    public void GetRegionFiles_NoFolder_ReturnsOnlyRegionsJson()
    {
        var root = Touch("regions.json");

        Assert.Equal([root], RegionJsonSerializer.GetRegionFiles(_dataDirectory));
    }

    [Fact]
    public void GetRegionFiles_NoRegionsJson_ReturnsFolderFiles()
    {
        var shops = Touch(Path.Combine("Regions", "shops.json"));

        Assert.Equal([shops], RegionJsonSerializer.GetRegionFiles(_dataDirectory));
    }

    [Fact]
    public void LoadRegionFile_MissingParent_ErrorNamesFileRegionAndParent()
    {
        var path = Touch(
            Path.Combine("Regions", "orphans.json"),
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
    public void LoadRegionFile_OutOfEraChildOfOutOfEraParent_IsSkipped()
    {
        // A region and its parent both outside the expansion: neither registers, and that is not an error.
        var path = Touch(
            "regions.json",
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
            "regions.json",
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
