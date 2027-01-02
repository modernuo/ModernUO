using System;
using System.Collections.Generic;
using System.Linq;
using Server.Shapes;
using Xunit;

namespace Server.Tests.Shapes;

public class ShapeTests
{
    private const int MaxRadius = 16;

    private static readonly Point3D _center = new(1000, 2000, 7);
    private static readonly Point2D _center2D = new(1000, 2000);

    public static TheoryData<bool> Hollow => [false, true];

    private static List<Point3D> Points<TShape>(TShape shape) where TShape : struct, IShape3D
    {
        var points = new List<Point3D>();

        foreach (var point in shape.GetEnumerator().Each())
        {
            points.Add(point);
        }

        return points;
    }

    // Tests every tile of the bounding box against the definition of the shape.
    private static List<Point3D> Expected(int layers, int radius, Func<int, int, int, bool> contains)
    {
        var points = new List<Point3D>();

        for (var z = -layers; z <= layers; z++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                for (var y = -radius; y <= radius; y++)
                {
                    if (contains(x, y, z))
                    {
                        points.Add(new Point3D(_center.X + x, _center.Y + y, _center.Z + z * 5));
                    }
                }
            }
        }

        return points;
    }

    private static int Distance(int x, int y, int z = 0) => (int)Math.Sqrt(x * x + y * y + z * z);

    [Theory]
    [MemberData(nameof(Hollow))]
    public void FlatShapes_MatchTheirDefinition(bool hollow)
    {
        for (var r = -2; r <= MaxRadius; r++)
        {
            Assert.Equal(
                Expected(0, r, (x, y, _) => !hollow || Math.Abs(x) == r || Math.Abs(y) == r),
                Points(new Plane3D(_center, r, hollow))
            );
            Assert.Equal(
                Expected(0, r, (x, y, _) => hollow ? Distance(x, y) == r : Distance(x, y) <= r),
                Points(new Disc3D(_center, r, hollow))
            );
        }
    }

    [Theory]
    [MemberData(nameof(Hollow))]
    public void TallShapes_MatchTheirDefinition(bool hollow)
    {
        for (var r = -2; r <= MaxRadius; r++)
        {
            Assert.Equal(
                Expected(r, r, (x, y, z) => !hollow || Math.Abs(x) == r || Math.Abs(y) == r || Math.Abs(z) == r),
                Points(new Cube3D(_center, r, hollow))
            );
            Assert.Equal(
                Expected(r, r, (x, y, z) => Distance(x, y) <= r && (!hollow || Math.Abs(z) == r || Distance(x, y) == r)),
                Points(new Cylinder3D(_center, r, hollow))
            );
            Assert.Equal(
                Expected(r - 1, r, (x, y, _) => Distance(x, y) == r),
                Points(new Cylinder3D(_center, r, true, false))
            );
            Assert.Equal(
                Expected(r, r, (x, y, z) => hollow ? Distance(x, y, z) == r : Distance(x, y, z) <= r),
                Points(new Sphere3D(_center, r, hollow))
            );
        }
    }

    [Fact]
    public void Rings_MatchTheirDefinition()
    {
        for (var a = -1; a <= MaxRadius; a++)
        {
            for (var b = -1; b <= MaxRadius; b++)
            {
                var min = Math.Min(a, b);
                var max = Math.Max(a, b);
                var expected = Expected(0, max, (x, y, _) => Distance(x, y) >= min && Distance(x, y) <= max);

                Assert.Equal(expected, Points(new Ring3D(_center, a, b)));
                Assert.Equal(expected.Select(p => new Point2D(p)), new Ring2D(_center2D, a, b).GetEnumerator().Each());
            }
        }
    }

    [Fact]
    public void Lines_AreUnbrokenAndCoverTheSameTilesBackward()
    {
        for (var dx = -20; dx <= 20; dx++)
        {
            for (var dy = -20; dy <= 20; dy++)
            {
                var end = new Point2D(_center2D.X + dx, _center2D.Y + dy);
                var line = new Line2D(_center2D, end);
                var tiles = line.GetEnumerator().Each().ToList();
                var length = Math.Sqrt(dx * dx + dy * dy);

                Assert.Equal(line.Count, tiles.Count);
                Assert.Equal(_center2D, tiles[0]);
                Assert.Equal(end, tiles[^1]);
                TraceTests.AssertUnbroken(tiles);
                Assert.Equal(tiles, new Line2D(end, _center2D).GetEnumerator().Each().Reverse());

                // No tile strays more than half a tile from the ideal line.
                Assert.All(
                    tiles,
                    t => Assert.True(
                        Math.Abs((t.X - _center2D.X) * dy - (t.Y - _center2D.Y) * dx) <= 0.5 * Math.Max(Math.Abs(dx), Math.Abs(dy)) + length * 1e-9
                    )
                );
            }
        }
    }

    private static List<List<Point3D>> Steps<TShape, TOrder>(TShape shape, TOrder order)
        where TShape : struct, IShape3D
        where TOrder : struct, IDrawOrder
    {
        var steps = new List<List<Point3D>>();
        var drawing = shape.DrawBy(order);

        for (var step = drawing.FirstStep; step <= drawing.LastStep; step++)
        {
            var points = new List<Point3D>();

            foreach (var point in drawing.GetStep(step))
            {
                points.Add(point);
            }

            steps.Add(points);
        }

        return steps;
    }

    private static void AssertRises(List<List<Point3D>> steps, Func<Point3D, double> value)
    {
        for (var i = 1; i < steps.Count; i++)
        {
            Assert.True(steps[i - 1].Max(value) < steps[i].Min(value), $"step {i} overlaps the one before it");
        }
    }

    private static double FromCenter(Point3D p) => Math.Sqrt(
        Math.Pow(p.X - _center.X, 2) + Math.Pow(p.Y - _center.Y, 2) + Math.Pow((p.Z - _center.Z) / 5.0, 2)
    );

    [Fact]
    public void DrawOrders_GoTheWayTheySay()
    {
        var sphere = new Sphere3D(_center, 9);

        AssertRises(Steps(sphere, new LayerOrder()), p => p.Z);
        AssertRises(Steps(sphere, new LayerOrder().Reverse()), p => -p.Z);
        AssertRises(Steps(sphere, new DistanceOrder()), FromCenter);
        AssertRises(Steps(sphere, new DistanceOrder().Reverse()), p => -FromCenter(p));
        AssertRises(Steps(sphere, new SideOrder(1, 0)), p => p.X);
        AssertRises(Steps(sphere, new SideOrder(0, -1)), p => -p.Y);

        var quarters = Steps(new Disc3D(_center, 6, true), new SweepOrder(4));

        Assert.Equal(4, quarters.Count);
        Assert.Contains(new Point3D(_center.X, _center.Y - 6, _center.Z), quarters[0]);
        Assert.Contains(new Point3D(_center.X + 6, _center.Y, _center.Z), quarters[1]);
        Assert.Contains(new Point3D(_center.X, _center.Y + 6, _center.Z), quarters[2]);
        Assert.Contains(new Point3D(_center.X - 6, _center.Y, _center.Z), quarters[3]);
    }

    [Fact]
    public void DrawOrders_DrawEveryPointOnce()
    {
        for (var r = -1; r <= 8; r++)
        {
            AssertComplete(new Sphere3D(_center, r, true), new DistanceOrder());
            AssertComplete(new Sphere3D(_center, r), new SweepOrder(24));
            AssertComplete(new Cube3D(_center, r, true), new SideOrder(-1, 1));
            AssertComplete(new Cylinder3D(_center, r), new ClimbOrder(12));
            AssertComplete(new Cylinder3D(_center, r), new ClimbOrder(12).Reverse());
        }

        static void AssertComplete<TShape, TOrder>(TShape shape, TOrder order)
            where TShape : struct, IShape3D
            where TOrder : struct, IDrawOrder
        {
            var drawn = Steps(shape, order).SelectMany(step => step).OrderBy(p => p.Z).ThenBy(p => p.X).ThenBy(p => p.Y);
            Assert.Equal(Points(shape), drawn);
        }
    }

    [Fact]
    public void Shapes_DoNotAllocate()
    {
        Draw(2);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sum = Draw(12);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.NotEqual(0, sum);
        Assert.Equal(0, allocated);

        static long Draw(int r)
        {
            long total = 0;

            foreach (var p in new Plane3D(_center, r, true))
            {
                total += p.X;
            }

            foreach (var p in new Cube3D(_center, r, true))
            {
                total += p.X;
            }

            foreach (var p in new Sphere3D(_center, r) with { Hollow = true })
            {
                total += p.X;
            }

            foreach (var p in new Ring2D(_center2D, r / 2, r))
            {
                total += p.X;
            }

            foreach (var p in new Line2D(_center2D, new Point2D(_center2D.X + r, _center2D.Y - 3)))
            {
                total += p.X;
            }

            var drawing = new Cylinder3D(_center, r, true).DrawBy(new ClimbOrder(16).Reverse());

            for (var step = drawing.FirstStep; step <= drawing.LastStep; step++)
            {
                foreach (var p in drawing.GetStep(step))
                {
                    total += p.X;
                }
            }

            return total;
        }
    }

    // Winds around the shape as it climbs.
    private readonly record struct ClimbOrder(int StepsPerTurn) : IDrawOrder
    {
        public int GetStep(int x, int y, int layer) =>
            layer * StepsPerTurn + new SweepOrder(StepsPerTurn).GetStep(x, y, layer);
    }
}

internal static class ShapeTestExtensions
{
    public static IEnumerable<Point2D> Each<TTiles>(this TTiles tiles) where TTiles : struct, ITileEnumerator
    {
        while (tiles.MoveNext())
        {
            yield return tiles.Current;
        }
    }

    public static IEnumerable<Point3D> Each(this Shape3DEnumerator points)
    {
        while (points.MoveNext())
        {
            yield return points.Current;
        }
    }
}
