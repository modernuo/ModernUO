using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Server;
using Xunit;

namespace UOContent.Tests.Packs;

[Collection("Sequential UOContent Tests")]
public class BasePackTests
{
    internal static (int Count, string Hash) Fingerprint(Expansion expansion, IEnumerable<string> files)
    {
        var before = new HashSet<Region>(Region.Regions, ReferenceEqualityComparer.Instance);
        var previous = Core.Expansion;
        Core.Expansion = expansion;
        var added = new List<Region>();

        try
        {
            RegionJsonSerializer.LoadRegionFiles(files);
            added = Region.Regions.Where(r => !before.Contains(r)).ToList();
            var lines = added
                .Select(r => $"{r.Name}|{r.Map}|{r.Priority}|{r.Area.Length}|{r.Parent?.Name}")
                .Order(StringComparer.Ordinal);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines)));
            return (added.Count, Convert.ToHexString(hash)[..16]);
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

    // Regions every stock shard loads per expansion; a change here changes the world of every shard.
    [Theory]
    [InlineData(Expansion.None, 1037, "5694C96ACD323C59")]
    [InlineData(Expansion.T2A, 1037, "5694C96ACD323C59")]
    [InlineData(Expansion.SE, 1037, "5694C96ACD323C59")]
    [InlineData(Expansion.ML, 1005, "4938C5FB50C8D981")]
    [InlineData(Expansion.SA, 993, "0974DD7660730FA9")]
    [InlineData(Expansion.EJ, 1005, "54856F12A7BD1ED4")]
    public void BasePack_EveryExpansion_LoadsSameRegionsAsBefore(Expansion expansion, int count, string hash)
    {
        var files = ContentPacks.GetFiles(ContentPacks.RootDirectory, ["base"], "regions", "*.json");

        Assert.Equal((count, hash), Fingerprint(expansion, files));
    }

    [Fact]
    public void Packs_AllPackJsonParse()
    {
        var packs = ContentPacks.Discover(ContentPacks.RootDirectory);

        Assert.Contains(packs, p => p.Name == "base");
        Assert.All(
            packs,
            p => Assert.True(
                p.MinExpansion == null || p.MaxExpansion == null || p.MinExpansion <= p.MaxExpansion,
                p.Name
            )
        );
    }
}
