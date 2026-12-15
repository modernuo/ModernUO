using Server;
using Server.Engines.Virtues;
using Server.Mobiles;
using Server.Regions;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class HonorTests
{
    private static readonly Rectangle3D Area = new(2200, 2200, -128, 60, 60, 256);

    [Fact]
    public void IsProtectedBlue_OnlyInsideAGuardedRegionUnderTrammelRules()
    {
        var blue = new PlayerMobile { Name = "honor-blue", Body = 0x190, Map = null };
        var guarded = new GuardedRegion("HonorTests Guarded", Map.Trammel, 50, Area);
        var unguarded = new GuardedRegion("HonorTests Unguarded", Map.Trammel, 50, Area) { GuardsDisabled = true };
        var wilds = new BaseRegion("HonorTests Wilds", Map.Trammel, 50, Area);
        var felucca = new GuardedRegion("HonorTests Felucca", Map.Felucca, 50, Area);

        Assert.True(HonorVirtue.IsProtectedBlue(blue, guarded, Map.Trammel));
        Assert.False(HonorVirtue.IsProtectedBlue(blue, unguarded, Map.Trammel));
        Assert.False(HonorVirtue.IsProtectedBlue(blue, wilds, Map.Trammel));
        Assert.False(HonorVirtue.IsProtectedBlue(blue, felucca, Map.Felucca));

        blue.Delete();
    }
}
