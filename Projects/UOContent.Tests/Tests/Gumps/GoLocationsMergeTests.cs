using System.Linq;
using Server;
using Server.Gumps;
using Xunit;

namespace UOContent.Tests.Gumps;

[Collection("Sequential UOContent Tests")]
public class GoLocationsMergeTests
{
    [Fact]
    public void GetLocations_EveryMap_LoadsFromContentPacks()
    {
        foreach (var map in (Map[])[Map.Felucca, Map.Trammel, Map.Ilshenar, Map.Malas, Map.Tokuno, Map.TerMur])
        {
            var tree = GoLocations.GetLocations(map);

            Assert.NotNull(tree.Root);
            Assert.NotEmpty(tree.Root.Categories);
        }
    }

    private static GoLocation Loc(string name) => new() { Name = name };

    private static GoCategory Cat(string name, GoCategory[] categories = null, GoLocation[] locations = null) =>
        new() { Name = name, Categories = categories, Locations = locations };

    [Fact]
    public void Merge_NullInto_ReturnsFrom()
    {
        var from = Cat("Felucca");

        Assert.Same(from, GoLocations.Merge(null, from));
    }

    [Fact]
    public void Merge_SameCategoryPath_AppendsLocations()
    {
        var into = Cat("Felucca", [Cat("Towns", [Cat("Britain", locations: [Loc("A")])])]);
        var from = Cat("Felucca", [Cat("Towns", [Cat("Britain", locations: [Loc("B")])])]);

        var merged = GoLocations.Merge(into, from);

        Assert.Same(into, merged);
        var towns = Assert.Single(merged.Categories);
        var britain = Assert.Single(towns.Categories);
        Assert.Equal(["A", "B"], britain.Locations.Select(l => l.Name));
    }

    [Fact]
    public void Merge_NullCategories_SkippedWithoutPartialMerge()
    {
        var into = Cat("Felucca", [null, Cat("Towns")], [Loc("A")]);
        var from = Cat("Felucca", [null, Cat("Towns", locations: [Loc("T")]), Cat("Dungeons")], [Loc("B")]);

        var merged = GoLocations.Merge(into, from);

        Assert.Equal(["A", "B"], merged.Locations.Select(l => l.Name));
        Assert.Equal([null, "Towns", "Dungeons"], merged.Categories.Select(c => c?.Name));
        Assert.Equal(["T"], merged.Categories[1].Locations.Select(l => l.Name));
    }

    [Fact]
    public void BuildTree_NullLocationEntry_ReturnsEmptyTree()
    {
        var tree = GoLocations.BuildTree(Cat("Felucca", locations: [null]), Map.Felucca);

        Assert.Null(tree.Root);
    }

    [Fact]
    public void Merge_NewCategory_Appended()
    {
        var into = Cat("Felucca", [Cat("Towns")]);
        var from = Cat("Felucca", [Cat("Dungeons")]);

        var merged = GoLocations.Merge(into, from);

        Assert.Equal(["Towns", "Dungeons"], merged.Categories.Select(c => c.Name));
    }

    [Fact]
    public void Merge_NullArrays_TreatedAsEmpty()
    {
        var into = Cat("Felucca");
        var from = Cat("Felucca", [Cat("Towns")], [Loc("A")]);

        var merged = GoLocations.Merge(into, from);

        Assert.Equal(["Towns"], merged.Categories.Select(c => c.Name));
        Assert.Equal(["A"], merged.Locations.Select(l => l.Name));
    }
}
