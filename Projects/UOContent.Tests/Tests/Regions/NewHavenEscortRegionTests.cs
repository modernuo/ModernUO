using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server;
using Server.Engines.MLQuests.Definitions;
using Server.Engines.MLQuests.Objectives;
using Xunit;

namespace UOContent.Tests.Regions;

[Collection("Sequential UOContent Tests")]
public class NewHavenEscortRegionTests
{
    [Fact]
    public void EveryNewHavenEscort_HasItsDestinationRegion()
    {
        var data = Path.Combine(Core.BaseDirectory, "Data");
        Assert.True(Directory.Exists(data), data);

        var before = new HashSet<Region>(Region.Regions, ReferenceEqualityComparer.Instance);
        var previous = Core.Expansion;
        Core.Expansion = Expansion.ML;
        var added = new List<Region>();

        try
        {
            foreach (var file in RegionJsonSerializer.GetRegionFiles(data))
            {
                RegionJsonSerializer.LoadRegionFile(file);
            }

            added = Region.Regions.Where(r => !before.Contains(r)).ToList();
            var names = added.Where(r => r.Map == Map.Trammel).Select(r => r.Name).ToHashSet();

            var escorts = typeof(NewHavenEscort).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(NewHavenEscort)) && !t.IsAbstract)
                .ToList();
            Assert.NotEmpty(escorts);

            var missing = new List<string>();
            foreach (var type in escorts)
            {
                var quest = (NewHavenEscort)Activator.CreateInstance(type)!;
                var area = quest.Objectives.OfType<EscortObjective>().Single().Destination;

                //TODO: Add a region for the New Haven farm
                if (area.RegionName != "the New Haven Farm" && !names.Contains(area.RegionName))
                {
                    missing.Add($"{type.Name}: {area.RegionName}");
                }
            }

            Assert.Empty(missing);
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
