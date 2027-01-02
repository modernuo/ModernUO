using System;
using System.Collections.Generic;
using System.Linq;
using Server.Shapes;
using Xunit;

namespace Server.Tests.Shapes;

public class TraceTests
{
    private const int MaxRange = 40;

    private static readonly Point2D _center = new(1000, 2000);

    private static List<(int X, int Y)> Offsets<TTiles>(TTiles tiles) where TTiles : struct, ITileEnumerator =>
        tiles.Each().Select(p => (p.X - _center.X, p.Y - _center.Y)).ToList();

    internal static void AssertUnbroken(List<Point2D> tiles)
    {
        for (var i = 1; i < tiles.Count; i++)
        {
            Assert.True(Touch(tiles[i - 1], tiles[i]), $"{tiles[i - 1]} to {tiles[i]} skips a tile or repeats one");
        }
    }

    private static bool Touch(Point2D a, Point2D b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) == 1;

    private static void AssertNoRepeats(List<(int X, int Y)> tiles) => Assert.Equal(tiles.Count, tiles.ToHashSet().Count);

    [Theory]
    [InlineData(Direction.North)]
    [InlineData(Direction.Right)]
    [InlineData(Direction.East)]
    [InlineData(Direction.Down)]
    [InlineData(Direction.South)]
    [InlineData(Direction.Left)]
    [InlineData(Direction.West)]
    [InlineData(Direction.Up | Direction.Running)]
    public void Wedge_IsEveryTileWithin45DegreesOfFacing(Direction facing)
    {
        int forwardX = 0, forwardY = 0;
        Server.Movement.Movement.Offset(facing, ref forwardX, ref forwardY);

        for (var range = -1; range <= 20; range++)
        {
            var expected = new HashSet<(int, int)>();

            for (var x = -range; x <= range; x++)
            {
                for (var y = -range; y <= range; y++)
                {
                    var dot = x * forwardX + y * forwardY;
                    var lengths = (x * x + y * y) * (forwardX * forwardX + forwardY * forwardY);

                    if (dot > 0 && 2 * dot * dot >= lengths && x * x + y * y <= range * range)
                    {
                        expected.Add((x, y));
                    }
                }
            }

            var tiles = Offsets(new Wedge2D(_center, facing, range).GetEnumerator());

            AssertNoRepeats(tiles);
            Assert.Equal(expected, tiles.ToHashSet());

            var rows = tiles.Select(t => Math.Max(Math.Abs(t.X), Math.Abs(t.Y))).ToList();
            Assert.Equal(rows.Order(), rows);
        }
    }

    [Fact]
    public void Circle_IsThinUnbrokenAndGoesAroundOnce()
    {
        for (var radius = 1; radius <= MaxRange; radius++)
        {
            var tiles = Offsets(new Circle2D(_center, radius).GetEnumerator());
            var set = tiles.ToHashSet();

            Assert.Equal((radius, 0), tiles[0]);
            AssertNoRepeats(tiles);
            AssertUnbroken([.. tiles.Append(tiles[0]).Select(t => new Point2D(t.X, t.Y))]);

            for (var i = 0; i < tiles.Count; i++)
            {
                var (x, y) = tiles[i];

                Assert.True(Math.Abs(Math.Sqrt(x * x + y * y) - radius) <= 0.5 + 1e-9, $"{x}, {y} at radius {radius}");
                Assert.Contains((-y, x), set);
                Assert.Contains((x, -y), set);

                if (i > 0)
                {
                    Assert.True(Angle(tiles[i - 1]) < Angle(tiles[i]));
                }
            }
        }

        Assert.Equal([(0, 0)], Offsets(new Circle2D(_center, 0).GetEnumerator()));
        Assert.Empty(Offsets(new Circle2D(_center, -1).GetEnumerator()));

        static double Angle((int X, int Y) t) => (Math.Atan2(t.Y, t.X) + 2 * Math.PI) % (2 * Math.PI);
    }

    [Fact]
    public void Diamond_IsEveryTileAtItsManhattanDistance()
    {
        for (var radius = 1; radius <= MaxRange; radius++)
        {
            var tiles = Offsets(new Diamond2D(_center, radius).GetEnumerator());

            AssertNoRepeats(tiles);
            AssertUnbroken([.. tiles.Append(tiles[0]).Select(t => new Point2D(t.X, t.Y))]);
            Assert.Equal(radius * 4, tiles.Count);
            Assert.All(tiles, t => Assert.Equal(radius, Math.Abs(t.X) + Math.Abs(t.Y)));
        }

        Assert.Equal([(0, 0)], Offsets(new Diamond2D(_center, 0).GetEnumerator()));
        Assert.Empty(Offsets(new Diamond2D(_center, -1).GetEnumerator()));
    }

    [Fact]
    public void Spiral_CoversTheSquareFromTheInsideOut()
    {
        for (var range = -1; range <= MaxRange; range++)
        {
            var tiles = Offsets(new Spiral2D(_center, range).GetEnumerator());
            var rings = tiles.Select(t => Math.Max(Math.Abs(t.X), Math.Abs(t.Y))).ToList();

            AssertNoRepeats(tiles);
            AssertUnbroken([.. tiles.Select(t => new Point2D(t.X, t.Y))]);
            Assert.Equal(range <= 0 ? 0 : (2 * range + 1) * (2 * range + 1) - 1, tiles.Count);
            Assert.Equal(rings.Order(), rings);
        }
    }

    [Fact]
    public void Helix_HasTwoMirroredStrandsThatShareTheirCrossings()
    {
        var tiles = Offsets(new Helix2D(_center, Direction.East, 16).GetEnumerator());

        AssertNoRepeats(tiles);
        Assert.All(tiles, t => Assert.Contains((t.X, -t.Y), tiles));
        Assert.Equal([4, 8, 12, 16], tiles.Where(t => t.Y == 0).Select(t => t.X));
        Assert.Equal(3, tiles.Max(t => t.Y));
        Assert.Equal(16 * 2 - 4, tiles.Count);

        Assert.All(
            Offsets(new Helix2D(_center, Direction.East, 5, 3.0, 0).GetEnumerator()),
            t => Assert.Equal(0, t.Y)
        );
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 4)]
    [InlineData(3, 3)]
    [InlineData(4, 8)]
    [InlineData(5, 5)]
    [InlineData(7, 7)]
    public void Rose_IsUnbrokenWithOneTipPerPetal(int petals, int expectedTips)
    {
        for (var radius = 8; radius <= MaxRange; radius++)
        {
            var tiles = new Rose2D(_center, radius, petals).GetEnumerator().Each().ToList();

            AssertUnbroken(tiles);
            Assert.True(Touch(tiles[^1], tiles[0]));
            Assert.Single(tiles, t => t == new Point2D(_center.X + radius, _center.Y));

            for (var i = 0; i < expectedTips; i++)
            {
                // Odd roses point one petal east and space the rest evenly, as do even ones with twice as many.
                var (sin, cos) = Math.SinCos(2 * Math.PI * i / expectedTips);
                var tip = new Point2D(
                    _center.X + (int)Math.Round(radius * cos),
                    _center.Y + (int)Math.Round(radius * sin)
                );

                Assert.Contains(tiles, t => t == tip || Touch(t, tip));
            }
        }

        Assert.Empty(new Rose2D(_center, -1).GetEnumerator().Each());
    }

    [Fact]
    public void Burst_GrowsOutwardWithoutRepeats()
    {
        for (var spokes = 1; spokes <= 32; spokes++)
        {
            var tiles = Offsets(new Burst2D(_center, 12, spokes).GetEnumerator());
            var rings = tiles.GroupBy(t => (int)Math.Round(Math.Sqrt(t.X * t.X + t.Y * t.Y))).ToList();

            for (var distance = 1; distance <= 12; distance++)
            {
                Assert.Contains((distance, 0), tiles);
            }

            // Tiles of one distance are emitted together, and none twice.
            var start = 0;

            while (start < tiles.Count)
            {
                var end = start + 1;

                while (end < tiles.Count && tiles[end] != (tiles[start].X + 1, 0))
                {
                    end++;
                }

                AssertNoRepeats(tiles[start..end]);
                start = end;
            }

            Assert.True(rings.Count >= 12);
        }

        Assert.Empty(Offsets(new Burst2D(_center, 5, 0).GetEnumerator()));
        Assert.Empty(Offsets(new Burst2D(_center, 0).GetEnumerator()));
    }

    [Fact]
    public void Traces_DoNotAllocate()
    {
        Draw(2);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var count = Draw(12);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.NotEqual(0, count);
        Assert.Equal(0, allocated);

        static int Draw(int size) =>
            Count(new Wedge2D(_center, Direction.Up, size).GetEnumerator()) +
            Count(new Circle2D(_center, size).GetEnumerator()) +
            Count(new Diamond2D(_center, size).GetEnumerator()) +
            Count(new Spiral2D(_center, size).GetEnumerator()) +
            Count(new Helix2D(_center, Direction.South, size).GetEnumerator()) +
            Count(new Rose2D(_center, size).GetEnumerator()) +
            Count(new Burst2D(_center, size).GetEnumerator());

        static int Count<TTiles>(TTiles tiles) where TTiles : struct, ITileEnumerator
        {
            var count = 0;

            while (tiles.MoveNext())
            {
                count++;
            }

            return count;
        }
    }
}
