using System.Linq;
using Server;
using Server.Commands;
using Xunit;

namespace UOContent.Tests.Regions;

public class RegionOutlineTests
{
    private static readonly Rectangle2D Everywhere = new(0, 0, 10000, 10000);

    [Fact]
    public void Rectangle_MatchesSpawnerBorderLayout()
    {
        // 3x2 at (10,20): the spawner border draws north/west one tile out, south/east on the last row/column.
        var outline = ShowRegionBoundsCommand.GetOutline([new Rectangle3D(10, 20, -128, 3, 2, 256)], 0, Everywhere);

        Assert.Equal(
            new[]
            {
                (new Point2D(9, 19), ShowRegionBoundsCommand.NorthWestCorner),
                (new Point2D(10, 19), ShowRegionBoundsCommand.NorthSouthWall),
                (new Point2D(11, 19), ShowRegionBoundsCommand.NorthSouthWall),
                (new Point2D(12, 19), ShowRegionBoundsCommand.NorthSouthWall),
                (new Point2D(9, 20), ShowRegionBoundsCommand.EastWestWall),
                (new Point2D(12, 20), ShowRegionBoundsCommand.EastWestWall),
                (new Point2D(9, 21), ShowRegionBoundsCommand.EastWestWall),
                (new Point2D(10, 21), ShowRegionBoundsCommand.NorthSouthWall),
                (new Point2D(11, 21), ShowRegionBoundsCommand.NorthSouthWall),
                (new Point2D(12, 21), ShowRegionBoundsCommand.SouthEastCorner),
            }.OrderBy(p => p.Item1.Y).ThenBy(p => p.Item1.X).ThenBy(p => p.Item2),
            outline.OrderBy(p => p.Location.Y).ThenBy(p => p.Location.X).ThenBy(p => p.ItemId)
                .Select(p => (p.Location, p.ItemId))
        );
    }

    [Fact]
    public void AdjacentRectangles_HaveNoSeam()
    {
        Rectangle3D[] area = [new(10, 20, -128, 3, 2, 256), new(13, 20, -128, 3, 2, 256)];

        var outline = ShowRegionBoundsCommand.GetOutline(area, 0, Everywhere);

        Assert.DoesNotContain(outline, p => p.Location is { X: 12, Y: 20 });
        Assert.Equal(ShowRegionBoundsCommand.GetOutline([new Rectangle3D(10, 20, -128, 6, 2, 256)], 0, Everywhere).Count, outline.Count);
    }

    [Fact]
    public void RectangleOnAnotherFloor_IsSkipped()
    {
        // z2 is exclusive: a floor at z -30 starts where [-128, -30) ends.
        Rectangle3D[] area = [new(10, 20, -128, 3, 2, 98), new(30, 20, -30, 3, 2, 157)];

        var outline = ShowRegionBoundsCommand.GetOutline(area, -30, Everywhere);

        Assert.NotEmpty(outline);
        Assert.All(outline, p => Assert.InRange(p.Location.X, 29, 32));
    }

    [Fact]
    public void Window_ClipsFarEdges()
    {
        var outline = ShowRegionBoundsCommand.GetOutline(
            [new Rectangle3D(0, 0, -128, 1000, 1000, 256)],
            0,
            new Rectangle2D(0, 0, 50, 50)
        );

        Assert.All(outline, p => Assert.True(p.Location.X < 50 && p.Location.Y < 50));
        Assert.DoesNotContain(outline, p => p.Location.X == 999 || p.Location.Y == 999);
    }
}
