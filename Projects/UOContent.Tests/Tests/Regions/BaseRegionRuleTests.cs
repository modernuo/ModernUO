using Server;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Regions;

public class BaseRegionRuleTests
{
    private static readonly Rectangle3D Area = new(10, 10, Region.MinZ, 10, 10, Region.MaxZ - Region.MinZ);

    [Fact]
    public void Child_TakesItsParentsRules()
    {
        var dungeon = new DungeonRegion("Rule Dungeon", Map.Felucca, 50, Area);
        var chamber = new BaseRegion("Rule Chamber", Map.Felucca, dungeon, Area);
        var nook = new BaseRegion("Rule Nook", Map.Felucca, chamber, Area);

        Assert.False(chamber.YoungProtected);
        Assert.False(nook.YoungProtected);
        Assert.True(nook.MountsAllowed);
    }

    [Fact]
    public void YoungWarning_OnlyWhereProtectionEnds()
    {
        var town = new BaseRegion("Rule Town", Map.Felucca, 50, Area);
        var dungeon = new DungeonRegion("Rule Dungeon", Map.Felucca, town, Area);
        var chamber = new BaseRegion("Rule Chamber", Map.Felucca, dungeon, Area);

        Assert.False(town.WarnsYoung);
        Assert.True(dungeon.WarnsYoung);
        Assert.False(chamber.WarnsYoung);
    }
}
