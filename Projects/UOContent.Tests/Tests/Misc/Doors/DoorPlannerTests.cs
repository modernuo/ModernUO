using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Server.Tests.Terrain;
using Xunit;

namespace UOContent.Tests.Doors;

[Collection("Sequential UOContent Tests")]
public class DoorPlannerTests
{
    private static DoorFacetData Data(Rectangle2D[] exclude = null, DoorOverride[] doors = null) =>
        new()
        {
            Maps = [Map.Malas],
            Scan = [],
            Exclude = exclude ?? [],
            Doors = doors ?? []
        };

    private static Rectangle2D Spot(int x, int y) => new(new Point2D(x, y), new Point2D(x + 1, y + 1));

    private static PlannedDoor Scanned(int x, int y, int z, DoorFacing facing, int pairId = 0) =>
        new(typeof(DarkWoodDoor), facing, 0, new Point3D(x, y, z), PlannedDoorSource.Scan, pairId, z);

    private static List<PlannedDoor> Single() => [Scanned(11, 10, 0, DoorFacing.WestCW)];

    private static List<PlannedDoor> Pair() =>
        [Scanned(11, 10, 0, DoorFacing.WestCW, 1), Scanned(12, 10, 0, DoorFacing.EastCCW, 1)];

    [Fact]
    public void Resolve_NothingInTheWay_KeepsScannedDoors()
    {
        var (doors, skipped) = DoorPlanner.Resolve(Data(), Pair());

        Assert.Equal(2, doors.Count);
        Assert.All(doors, d => Assert.Equal(1, d.PairId));
        Assert.Empty(skipped);
    }

    [Fact]
    public void Resolve_Excluded_SkippedWithReason()
    {
        var (doors, skipped) = DoorPlanner.Resolve(Data(exclude: [Spot(11, 10)]), Single());

        Assert.Empty(doors);
        var skip = Assert.Single(skipped);
        Assert.Equal(DoorSkipReason.Excluded, skip.Reason);
        Assert.Equal(new Point3D(11, 10, 0), skip.Door.Location);
    }

    [Fact]
    public void Resolve_PairHalfExcluded_DropsPair()
    {
        var (doors, skipped) = DoorPlanner.Resolve(Data(exclude: [Spot(12, 10)]), Pair());

        Assert.Empty(doors);
        Assert.Equal(2, skipped.Count);
        Assert.All(skipped, s => Assert.Equal(DoorSkipReason.Excluded, s.Reason));
    }

    [Fact]
    public void Resolve_PairHalfUnderOverride_OtherHalfPlacedAlone()
    {
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.EastCW, 0, new Point3D(12, 10, 0));

        var (doors, skipped) = DoorPlanner.Resolve(Data(doors: [metal]), Pair());

        var scanned = Assert.Single(doors, d => d.Source == PlannedDoorSource.Scan);
        Assert.Equal(
            (DoorFacing.WestCW, new Point3D(11, 10, 0), 0),
            (scanned.Facing, scanned.Location, scanned.PairId)
        );
        Assert.Equal(new Point3D(12, 10, 0), Assert.Single(skipped).Door.Location);
    }

    [Fact]
    public void Resolve_OverrideAtScannedSpot_OverrideWins()
    {
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(11, 10, 2));

        var (doors, skipped) = DoorPlanner.Resolve(Data(doors: [metal]), Single());

        var door = Assert.Single(doors);
        Assert.Equal(typeof(MetalDoor), door.Type);
        Assert.Equal(PlannedDoorSource.Override, door.Source);
        Assert.Equal(DoorSkipReason.Override, Assert.Single(skipped).Reason);
    }

    [Fact]
    public void Resolve_OverrideFarInZ_DoesNotSuppress()
    {
        var upstairs = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(11, 10, 20));

        var (doors, skipped) = DoorPlanner.Resolve(Data(doors: [upstairs]), Single());

        Assert.Equal(2, doors.Count);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Resolve_NoScannedDoors_OnlyOverrides()
    {
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.EastCW, 1109, new Point3D(30, 30, 0));

        var door = Assert.Single(DoorPlanner.Resolve(Data(doors: [metal]), []).Doors);

        Assert.Equal((typeof(MetalDoor), DoorFacing.EastCW, 1109), (door.Type, door.Facing, door.Hue));
        Assert.Equal(new Point3D(30, 30, 0), door.Location);
    }

    [Fact]
    public void Resolve_OverridesComeFirst()
    {
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(30, 30, 0));

        var doors = DoorPlanner.Resolve(Data(doors: [metal]), Single()).Doors;

        Assert.Equal([PlannedDoorSource.Override, PlannedDoorSource.Scan], doors.Select(d => d.Source));
    }

    private static List<PlannedDoor> ScanAt(int x, int y)
    {
        var area = new Rectangle2D(new Point2D(x, y), new Point2D(x + 1, y + 1));
        var data = new DoorFacetData { Maps = [Map.Felucca], Scan = [area], Exclude = [], Doors = [] };
        return DoorPlanner.Plan(data, Map.Felucca).Doors;
    }

    [Fact]
    public void Plan_PatternDoubleDoor_BothHalvesPaired()
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.AddStatic(1300, 1300, 0x00F9, 0);
        TestTerrain.AddStatic(1303, 1300, 0x00F9, 1);

        var doors = ScanAt(1300, 1300);

        Assert.Equal(2, doors.Count);
        Assert.All(doors, d => Assert.Equal(typeof(MetalDoor), d.Type));
        Assert.Equal([DoorFacing.WestCW, DoorFacing.EastCCW], doors.Select(d => d.Facing));
        Assert.Equal([new Point3D(1301, 1300, 0), new Point3D(1302, 1300, 0)], doors.Select(d => d.Location));
        Assert.NotEqual(0, doors[0].PairId);
        Assert.Equal(doors[0].PairId, doors[1].PairId);
    }

    [Fact]
    public void Plan_PatternSingleDoorNorthSouth()
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.AddStatic(1300, 1300, 0x0837, 0);
        TestTerrain.AddStatic(1300, 1302, 0x0835, 0);

        var door = Assert.Single(ScanAt(1300, 1300));

        Assert.Equal((typeof(LightWoodGate), DoorFacing.SouthCW, 0), (door.Type, door.Facing, door.PairId));
        Assert.Equal(new Point3D(1300, 1301, 0), door.Location);
    }

    [Fact]
    public void Plan_FramesWithoutPattern_DarkWoodDoor()
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.AddStatic(1300, 1300, 0x0007, 0);
        TestTerrain.AddStatic(1302, 1300, 0x0007, 0);

        var door = Assert.Single(ScanAt(1300, 1300));

        Assert.Equal((typeof(DarkWoodDoor), DoorFacing.WestCW), (door.Type, door.Facing));
    }

    [Fact]
    public void Patterns_HaveGraphicsAndAreUnique()
    {
        HashSet<(bool, int, int, int)> seen = [];
        foreach (var p in DoorFramePattern.All)
        {
            Assert.True(seen.Add((p.EastWest, p.From, p.To, p.Width)), p.ToString());
            Assert.True(DoorGraphics.TryGet(p.Type, p.Facing, out _), p.ToString());
            Assert.True(p.SecondFacing is not { } second || DoorGraphics.TryGet(p.Type, second, out _), p.ToString());
        }
    }

    [Theory]
    [InlineData(9, 0, true)]   // too few to judge
    [InlineData(10, 4, false)]
    [InlineData(10, 5, true)]
    public void MatchesMap_HalfTheOverridesNextToWalls(int count, int walls, bool expected)
    {
        using var terrain = TestTerrain.Scope();
        var doors = new DoorOverride[count];
        for (var i = 0; i < count; i++)
        {
            doors[i] = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(1300 + i * 4, 1300, 0));
            if (i < walls)
            {
                TestTerrain.AddStatic(1301 + i * 4, 1300, TestTiles.Wall, 0);
            }
        }

        Assert.Equal(expected, DoorPlanner.MatchesMap(Data(doors: doors), Map.Felucca));
    }
}
