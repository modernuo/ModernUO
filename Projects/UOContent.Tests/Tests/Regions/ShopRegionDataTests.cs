using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Regions;

[Collection("Sequential UOContent Tests")]
public class ShopRegionDataTests
{
    [Theory]
    [InlineData(Expansion.T2A)]
    [InlineData(Expansion.SE)]
    [InlineData(Expansion.ML)]
    [InlineData(Expansion.EJ)]
    public void RegionFiles_Load_EveryBuildingIsFoundAtItsOwnTiles(Expansion expansion)
    {
        var data = Path.Combine(Core.BaseDirectory, "Data");
        // Data/ is copied into the test output by the build; a missing file means nothing would be checked.
        foreach (var facet in (string[])["felucca", "trammel", "ilshenar", "malas", "tokuno", "termur"])
        {
            var file = Path.Combine(data, "Regions", $"shops-{facet}.json");
            Assert.True(File.Exists(file), $"{file} not found");
        }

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
            var shops = added.OfType<ShopRegion>().ToList();
            Assert.NotEmpty(shops);
            Assert.NotEmpty(added.OfType<GuildHallRegion>());

            var problems = new List<string>();
            foreach (var shop in shops)
            {
                if (shop.Kind == ShopKind.Unknown)
                {
                    problems.Add($"{shop.Name} ({shop.Map}) has no kind");
                }
            }

            foreach (var hall in added.OfType<GuildHallRegion>())
            {
                if (hall.Kind == GuildHallKind.Unknown)
                {
                    problems.Add($"{hall.Name} ({hall.Map}) has no kind");
                }
            }

            foreach (var building in added.OfType<BuildingRegion>())
            {
                foreach (var rect in building.Area)
                {
                    // Stacked buildings are bounded to their floor (z2 exclusive).
                    var p = new Point3D(rect.Start.X, rect.Start.Y, Math.Clamp(0, rect.Start.Z, rect.End.Z - 1));
                    // A shop inside a building, such as an abbey's inn, may hold the corner tile.
                    var found = Region.Find(p, building.Map)?.GetRegion<BuildingRegion>();
                    if (found != building && found?.IsChildOf(building) != true)
                    {
                        problems.Add($"{building.Name} ({building.Map}) at {p}: found {found?.Name ?? "no building"}");
                    }
                }

                // [go and the Go gump land here.
                var go = building.GoLocation;
                var atGo = go == Point3D.Zero ? null : Region.Find(go, building.Map)?.GetRegion<BuildingRegion>();
                if (atGo != building && atGo?.IsChildOf(building) != true)
                {
                    problems.Add($"{building.Name} ({building.Map}) GoLocation {go}: found {atGo?.Name ?? "no building"}");
                }
            }

            Assert.Empty(problems);

            var havenShops = shops.Where(s => s.Map == Map.Trammel && s.Parent?.Name is "Haven" or "New Haven").ToList();
            Assert.NotEmpty(havenShops);
            var expected = expansion >= Expansion.ML ? "New Haven" : "Haven";
            Assert.All(havenShops, s => Assert.Equal(expected, s.Parent.Name));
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
}
