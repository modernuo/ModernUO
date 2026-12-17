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

            // Several banks, healers or inns get a menu; a lone one, and libraries, join the town's own list.
            Assert.Equal(["East Britain Bank", "The First Bank of Britain"], Menu(britain, "Banks").Select(l => l.Name));
            Assert.Equal(3, Menu(britain, "Inns").Length);
            Assert.Contains(britain.Locations, l => l.Name == "Britain Public Library");
            Assert.DoesNotContain(Shops(britain), l => l.Name == "Britain Public Library");

            var jhelom = towns.Categories.Single(c => c.Name == "Jhelom");
            Assert.Contains(jhelom.Locations, l => l.Name == "Jhelom Bank and Jeweler");
            Assert.Contains(jhelom.Locations, l => l.Name == "The Morning Star Inn");
            Assert.Contains(jhelom.Locations, l => l.Name == "Jhelom Healer");
            Assert.DoesNotContain(jhelom.Categories, c => c.Name is "Banks" or "Healers" or "Inns");

            var yew = towns.Categories.Single(c => c.Name == "Yew");
            Assert.Equal(["Deep Forest Healing", "Healer of Yew"], Menu(yew, "Healers").Select(l => l.Name));

            // Old Magincia's shops are loaded only before ML, and its bank then replaces the menu's own "Bank" entry.
            var magincia = towns.Categories.Single(c => c.Name == "Magincia");
            var hasOldShop = Menu(magincia, "Shops").Any(l => l.Name == "Magincia's Magicka");
            Assert.Equal(expansion < Expansion.ML, hasOldShop);
            Assert.Equal(expansion < Expansion.ML, magincia.Locations.Any(l => l.Name == "Bank of New Magincia"));
            Assert.Equal(expansion >= Expansion.ML, magincia.Locations.Any(l => l.Name == "Bank"));

            // An area outside "Towns" keeps its own menu: a camp's shops join it under "Camps".
            var ilshenar = JsonConfig.Deserialize<GoCategory>(Path.Combine(data, "Locations", "ilshenar.json"));
            GoLocations.AddBuildings(ilshenar, Map.Ilshenar);
            var camp = ilshenar.Categories.Single(c => c.Name == "Camps").Categories.Single(c => c.Name == "Gypsy Camp 1");
            Assert.Contains(camp.Locations, l => l.Name == "Gypsy Camp 1 Healer");
            Assert.DoesNotContain(ilshenar.Categories.Single(c => c.Name == "Towns").Categories, c => c.Name.StartsWith("Gypsy"));

            // Haven before ML and New Haven from ML on both join their island's menu.
            var trammel = JsonConfig.Deserialize<GoCategory>(Path.Combine(data, "Locations", "trammel.json"));
            GoLocations.AddBuildings(trammel, Map.Trammel);
            var trammelTowns = trammel.Categories.Single(c => c.Name == "Towns");
            Assert.NotEmpty(Shops(trammelTowns.Categories.Single(c => c.Name == "Haven Island")));
            Assert.DoesNotContain(trammelTowns.Categories, c => c.Name is "Haven" or "New Haven");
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

    private static GoLocation[] Shops(GoCategory town) => Menu(town, "Shops");

    private static GoLocation[] Menu(GoCategory town, string name) =>
        Array.Find(town.Categories ?? [], c => c.Name == name)?.Locations ?? [];
}
