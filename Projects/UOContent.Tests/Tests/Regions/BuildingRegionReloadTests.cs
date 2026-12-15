using System;
using System.IO;
using Server;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Regions;

[Collection("Sequential UOContent Tests")]
public class BuildingRegionReloadTests : IDisposable
{
    // Town 2200..2259 on Trammel, clear of the other region tests.
    private readonly BaseRegion _town;
    private readonly ShopRegion _old;
    private readonly string _folder;

    public BuildingRegionReloadTests()
    {
        _town = new BaseRegion("ReloadTests Town", Map.Trammel, 50, new Rectangle3D(2200, 2200, -128, 60, 60, 256));
        _town.Register();

        _old = new ShopRegion("ReloadTests Old Shop", Map.Trammel, _town, new Rectangle3D(2210, 2210, -128, 10, 10, 256));
        _old.Register();

        _folder = Path.Combine(Path.GetTempPath(), $"muo-reload-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Region.Find("ReloadTests New Shop", Map.Trammel)?.Unregister();
        Region.Find("ReloadTests Stray", Map.Trammel)?.Unregister();

        _old.Unregister();
        _town.Unregister();
        Directory.Delete(_folder, true);
    }

    private void WriteFile(string name, string json) => File.WriteAllText(Path.Combine(_folder, name), json);

    private const string NewShop =
        """
        {
          "$type": "ShopRegion",
          "Kind": "Bank",
          "Map": "Trammel",
          "Parent": {"Name": "ReloadTests Town", "Map": "Trammel"},
          "Name": "ReloadTests New Shop",
          "Priority": 50,
          "Area": [{"x1": 2230, "y1": 2230, "x2": 2240, "y2": 2240}]
        }
        """;

    [Fact]
    public void Reload_ReplacesBuildingRegions_AndKeepsTheirParents()
    {
        WriteFile("shops-test.json", $"[{NewShop}]");

        var result = BuildingRegionReload.Reload(_folder);

        Assert.False(_old.Registered);
        Assert.True(_town.Registered);
        var shop = Assert.IsType<ShopRegion>(ShopRegion.Find(new Point3D(2235, 2235, 0), Map.Trammel));
        Assert.Equal("ReloadTests New Shop", shop.Name);
        Assert.Same(_town, shop.Parent);
        Assert.Null(ShopRegion.Find(new Point3D(2215, 2215, 0), Map.Trammel));
        Assert.True(result.Unregistered >= 1);
        Assert.True(result.Loaded >= 1);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Reload_RegionThatIsNotABuilding_IsUnregisteredAndReported()
    {
        WriteFile(
            "shops-test.json",
            $$"""
            [
              {{NewShop}},
              {
                "$type": "BaseRegion",
                "Map": "Trammel",
                "Name": "ReloadTests Stray",
                "Priority": 50,
                "Area": [{"x1": 2250, "y1": 2250, "x2": 2255, "y2": 2255}]
              }
            ]
            """
        );

        var result = BuildingRegionReload.Reload(_folder);

        Assert.Contains("ReloadTests Stray", result.Rejected);
        Assert.Null(Region.Find("ReloadTests Stray", Map.Trammel));
        Assert.NotNull(ShopRegion.Find(new Point3D(2235, 2235, 0), Map.Trammel));
    }

    [Fact]
    public void Reload_BrokenFile_IsReportedAndTheRestLoad()
    {
        WriteFile("a-broken.json", "[{\"$type\": \"ShopRegion\",");
        WriteFile("b-shops.json", $"[{NewShop}]");

        var result = BuildingRegionReload.Reload(_folder);

        Assert.Single(result.Errors);
        Assert.Contains("a-broken.json", result.Errors[0]);
        Assert.NotNull(ShopRegion.Find(new Point3D(2235, 2235, 0), Map.Trammel));
    }

    [Fact]
    public void FindByName_UnnamedRegionAheadOfTheMatch_FindsItIgnoringCase()
    {
        var unnamed = new BaseRegion(null, Map.Trammel, 50, new Rectangle3D(2250, 2250, -128, 5, 5, 256));
        unnamed.Register();
        var named = new ShopRegion("ReloadTests New Shop", Map.Trammel, _town, new Rectangle3D(2230, 2230, -128, 5, 5, 256));
        named.Register();

        try
        {
            Assert.Same(named, Server.Commands.ShowRegionBoundsCommand.FindByName("reloadtests NEW shop", Map.Trammel));
            Assert.Null(Server.Commands.ShowRegionBoundsCommand.FindByName("ReloadTests Missing", Map.Trammel));
            Assert.Null(Server.Commands.ShowRegionBoundsCommand.FindByName("  ", Map.Trammel));
        }
        finally
        {
            unnamed.Unregister();
        }
    }
}
