using System;
using Xunit;

namespace Server.Tests.Maps;

[Collection("Sequential Server Tests")]
public class RandomNearbyLocationTests
{
    // Open synthetic ground: every tile fits, so each call returns its first draw.
    private static readonly Point3D Origin = new(1500, 1600, 0);

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 2)]
    [InlineData(2, -2)]
    [InlineData(1, 1)]
    public void GetRandomNearbyLocation_CoversTheWholeRing(int maxRange, int minRange)
    {
        var innerRange = Math.Max(minRange, 0);
        var side = maxRange * 2 + 1;
        var seen = new bool[side, side];

        for (var i = 0; i < 4000; i++)
        {
            var loc = Map.Felucca.GetRandomNearbyLocation(Origin, maxRange, minRange);
            var dx = loc.X - Origin.X;
            var dy = loc.Y - Origin.Y;
            var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));

            Assert.InRange(distance, innerRange, maxRange);
            seen[dx + maxRange, dy + maxRange] = true;
        }

        for (var dx = -maxRange; dx <= maxRange; dx++)
        {
            for (var dy = -maxRange; dy <= maxRange; dy++)
            {
                var inRing = Math.Max(Math.Abs(dx), Math.Abs(dy)) >= innerRange;
                Assert.Equal(inRing, seen[dx + maxRange, dy + maxRange]);
            }
        }
    }
}
