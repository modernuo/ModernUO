using System;
using System.Collections.Generic;
using Server.Random;
using Xunit;

namespace Server.Tests;

[Collection("Sequential Server Tests")]
public class RandomUtilityTests
{
    [Fact]
    public void RandomWeightedElement_GivesEachEntryExactlyItsWeight()
    {
        WeightedValue<char>[] table = [(1, 'A'), (0, 'B'), (2, 'C'), (1, 'D')];
        var expected = "ACCD";

        for (var roll = 0; roll < expected.Length; roll++)
        {
            using var rng = new ScriptedRandom(roll);
            Assert.Equal(expected[roll], new ReadOnlySpan<WeightedValue<char>>(table).RandomWeightedElement().Value);

            using var rng2 = new ScriptedRandom(roll);
            Assert.Equal(expected[roll], ((IList<WeightedValue<char>>)table).RandomWeightedElement().Value);
        }
    }

    [Fact]
    public void RandomWeightedElement_AllZeroWeightsReturnsDefault()
    {
        WeightedValue<string>[] table = [(0, "A"), (0, "B")];
        Assert.Null(new ReadOnlySpan<WeightedValue<string>>(table).RandomWeightedElement().Value);
    }

    [Fact]
    public void CoinFlips_NeverCountsMoreFlipsThanRequested()
    {
        using var rng = new ScriptedRandom(allBitsSet: true);

        for (var amount = 1; amount <= 200; amount++)
        {
            Assert.Equal(amount, Utility.CoinFlips(amount));
            Assert.Equal(Math.Min(amount, 100), Utility.CoinFlips(amount, 100));
        }
    }

    [Theory]
    [InlineData(0, int.MaxValue)]
    [InlineData(-10, int.MaxValue)]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(int.MinValue, 0)]
    public void RandomMinMax_Int_HandlesFullRange(int min, int max)
    {
        for (var i = 0; i < 1000; i++)
        {
            var value = Utility.RandomMinMax(min, max);
            Assert.InRange(value, min, max);
        }
    }

    [Theory]
    [InlineData(0L, long.MaxValue)]
    [InlineData(-10L, long.MaxValue)]
    [InlineData(long.MinValue, long.MaxValue)]
    [InlineData(long.MinValue, 0L)]
    public void RandomMinMax_Long_HandlesFullRange(long min, long max)
    {
        for (var i = 0; i < 1000; i++)
        {
            var value = Utility.RandomMinMax(min, max);
            Assert.InRange(value, min, max);
        }
    }

    [Fact]
    public void RandomMinMax_IsInclusiveOfBothEnds()
    {
        var seen = new bool[3];
        for (var i = 0; i < 1000; i++)
        {
            seen[Utility.RandomMinMax(-1, 1) + 1] = true;
        }

        Assert.All(seen, Assert.True);
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(5, 5)]
    [InlineData(5, 9)]
    [InlineData(0, 2)]
    [InlineData(1000, 700)]
    public void RandomSample_ReturnsDistinctElements(int length, int count)
    {
        var source = new int[length];
        for (var i = 0; i < length; i++)
        {
            source[i] = i;
        }

        var expected = Math.Min(length, count);

        AssertDistinctSubset(source.RandomSample(count), expected);
        AssertDistinctSubset(new List<int>(source).RandomSample(count), expected);

        var dest = new List<int> { -1 };
        source.RandomSample(count, dest);
        Assert.Equal(-1, dest[0]);
        AssertDistinctSubset(dest.GetRange(1, dest.Count - 1), expected);
    }

    [Fact]
    public void RandomSample_EveryOrderedPairIsEquallyLikely()
    {
        var original = BuiltInRng.Generator;
        BuiltInRng.Generator = new System.Random(12345);

        try
        {
            int[] source = [0, 1, 2];
            var counts = new int[9];
            const int trials = 90_000;

            for (var i = 0; i < trials; i++)
            {
                var sample = source.RandomSample(2);
                counts[sample[0] * 3 + sample[1]]++;
            }

            // 6 ordered pairs at 15,000 each; a 1,000 band is over 8 standard deviations.
            for (var a = 0; a < 3; a++)
            {
                for (var b = 0; b < 3; b++)
                {
                    var count = counts[a * 3 + b];
                    if (a == b)
                    {
                        Assert.Equal(0, count);
                    }
                    else
                    {
                        Assert.InRange(count, 14_000, 16_000);
                    }
                }
            }
        }
        finally
        {
            BuiltInRng.Generator = original;
        }
    }

    private static void AssertDistinctSubset(IList<int> sample, int expectedCount)
    {
        Assert.Equal(expectedCount, sample.Count);
        Assert.Equal(expectedCount, new HashSet<int>(sample).Count);
    }

    /// <summary>
    /// Bounded draws return a fixed roll (or the top of the range when <c>allBitsSet</c>);
    /// unbounded <see cref="NextInt64()"/> returns all 63 bits set.
    /// </summary>
    private sealed class ScriptedRandom : System.Random, IDisposable
    {
        private readonly System.Random _original;
        private readonly int _roll;
        private readonly bool _allBitsSet;

        public ScriptedRandom(int roll = 0, bool allBitsSet = false)
        {
            _roll = roll;
            _allBitsSet = allBitsSet;
            _original = BuiltInRng.Generator;
            BuiltInRng.Generator = this;
        }

        public void Dispose() => BuiltInRng.Generator = _original;

        public override int Next(int maxValue) => _allBitsSet ? maxValue - 1 : _roll;
        public override int Next(int minValue, int maxValue) => _allBitsSet ? maxValue - 1 : minValue + _roll;
        public override long NextInt64() => long.MaxValue;
        public override long NextInt64(long maxValue) => _allBitsSet ? maxValue - 1 : _roll;
        public override long NextInt64(long minValue, long maxValue) => _allBitsSet ? maxValue - 1 : minValue + _roll;
    }
}
