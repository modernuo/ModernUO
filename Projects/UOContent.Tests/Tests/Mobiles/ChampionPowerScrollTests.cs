using System;
using Server.Items;
using Server.Mobiles;
using Server.Random;
using Xunit;

namespace Server.Tests;

/// <summary>
/// Champion power scrolls go to a uniform random subset of the looters, and when there are fewer
/// looters than scrolls every looter gets one before a random subset gets the extras.
/// </summary>
[Collection("Sequential UOContent Tests")]
public class ChampionPowerScrollTests
{
    private const int Trials = 600;

    private class Looter : Mobile
    {
    }

    [Theory]
    [InlineData(10)] // more looters than the 6 scrolls: each wins with probability 6/10
    [InlineData(4)]  // fewer: each gets 1, and 2 random looters get a second (probability 1/2)
    public void GivePowerScrolls_SpreadsScrollsUniformly(int looterCount)
    {
        var original = BuiltInRng.Generator;
        BuiltInRng.Generator = new System.Random(2807);

        var champion = new Barracoon();
        var looters = new Looter[looterCount];

        try
        {
            champion.MoveToWorld(new Point3D(1500, 1600, 0), Map.Felucca);

            for (var i = 0; i < looterCount; i++)
            {
                looters[i] = new Looter { Player = true };
                looters[i].AddItem(new Backpack());
                looters[i].MoveToWorld(new Point3D(1501 + i, 1600, 0), Map.Felucca);

                // Equal damage keeps every looter above the rights threshold.
                champion.RegisterDamage(100, looters[i]);
            }

            var minimum = 6 / looterCount;
            var hits = new int[looterCount]; // times a looter received more than the minimum

            for (var trial = 0; trial < Trials; trial++)
            {
                champion.GivePowerScrolls();

                var total = 0;
                for (var i = 0; i < looterCount; i++)
                {
                    var items = looters[i].Backpack.Items;
                    var scrolls = 0;

                    for (var j = items.Count - 1; j >= 0; j--)
                    {
                        if (items[j] is PowerScroll scroll)
                        {
                            scrolls++;
                            scroll.Delete();
                        }
                    }

                    total += scrolls;

                    Assert.InRange(scrolls, minimum, minimum + 1);
                    if (scrolls > minimum)
                    {
                        hits[i]++;
                    }
                }

                Assert.Equal(6, total);
            }

            // Expected share of trials each looter gets the extra scroll: 6/10 or 2/4.
            var expected = Trials * (6 % looterCount) / (double)looterCount;
            var band = 5 * Math.Sqrt(expected * (1 - expected / Trials));

            for (var i = 0; i < looterCount; i++)
            {
                Assert.InRange(hits[i], expected - band, expected + band);
            }
        }
        finally
        {
            BuiltInRng.Generator = original;
            champion.Delete();
            for (var i = 0; i < looterCount; i++)
            {
                looters[i]?.Delete();
            }
        }
    }
}
