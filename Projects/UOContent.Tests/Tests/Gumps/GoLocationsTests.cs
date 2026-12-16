using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Gumps;
using Server.Json;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Gumps;

[Collection("Sequential UOContent Tests")]
public class GoLocationsTests
{
    [Theory]
    [InlineData(Expansion.SE)]
    [InlineData(Expansion.ML)]
    public void AddBuildings_ListsLoadedBuildingsUnderTheirTown(Expansion expansion)
    {
        var data = Path.Combine(Core.BaseDirectory, "Data");
        var before = new HashSet<Region>(Region.Regions, ReferenceEqualityComparer.Instance);
        var previous = Core.Expansion;
        Core.Expansion = expansion;
        var added = new List<Region>();

        try
        {
            foreach (var file in RegionJsonSerializer.GetRegionFiles(data))
            {
                RegionJsonSerializer.LoadRegionFile(file);
            }

            added = Region.Regions.Where(r => !before.Contains(r)).ToList();

            var root = JsonConfig.Deserialize<GoCategory>(Path.Combine(data, "Locations", "felucca.json"));
            GoLocations.AddBuildings(root, Map.Felucca);

            var towns = root.Categories.Single(c => c.Name == "Towns");

            // The menu spells it "Serpents Hold"; the region is "Serpent's Hold". No second town is added.
            var serpentsHold = towns.Categories.Single(c => c.Name == "Serpents Hold");
            Assert.DoesNotContain(towns.Categories, c => c.Name == "Serpent's Hold");
            Assert.Contains(Shops(serpentsHold), l => l.Name == "Plenty O' Dough");

            var britain = towns.Categories.Single(c => c.Name == "Britain");
            Assert.Contains(britain.Categories.Single(c => c.Name == "Guild Halls").Locations, l => l.Name == "The Miners' Guild");
            Assert.Contains(britain.Locations, l => l.Name == "Sage Advice");

            var shops = Shops(britain).Select(l => l.Name).ToList();
            Assert.Equal(shops.Order(StringComparer.OrdinalIgnoreCase), shops);
            Assert.All(Shops(britain), l => Assert.NotEqual(Point3D.Zero, l.Location));

            // Old Magincia's shops are loaded only before ML.
            var magincia = towns.Categories.Single(c => c.Name == "Magincia");
            var hasOldShop = (magincia.Categories ?? []).Any(c => c.Name == "Shops" && c.Locations.Any(l => l.Name == "The Stag and Lion"));
            Assert.Equal(expansion < Expansion.ML, hasOldShop);
        }
        finally
        {
            for (var i = added.Count - 1; i >= 0; i--)
            {
                added[i].Unregister();
            }

            Core.Expansion = previous;
        }
    }

    private static GoLocation[] Shops(GoCategory town) => town.Categories.Single(c => c.Name == "Shops").Locations;
}
