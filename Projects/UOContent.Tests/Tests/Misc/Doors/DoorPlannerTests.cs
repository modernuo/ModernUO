using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Xunit;

namespace UOContent.Tests.Doors;

public class DoorPlannerTests
{
    // Frame IDs from DoorGenerator's tables: 0x0007 is a west and an east frame, 0x0006 a north and a south frame.
    private const int WestEast = 0x0007;
    private const int NorthSouth = 0x0006;

    private sealed class FakeStatics : IStaticSource
    {
        private readonly Dictionary<(int, int), List<(int Id, int Z)>> _tiles = [];

        public FakeStatics Add(int x, int y, int id, int z)
        {
            if (!_tiles.TryGetValue((x, y), out var list))
            {
                _tiles[(x, y)] = list = [];
            }

            list.Add((id, z));
            return this;
        }

        public void GetStatics(int x, int y, List<(int Id, int Z)> into)
        {
            if (_tiles.TryGetValue((x, y), out var list))
            {
                into.AddRange(list);
            }
        }
    }

    private static DoorFacetData Data(
        Rectangle2D[] exclude = null, DoorOverride[] doors = null, Rectangle2D[] scan = null
    ) =>
        new()
        {
            Facet = "malas",
            Maps = [Map.Malas],
            Scan = scan ?? [new Rectangle2D(new Point2D(0, 0), new Point2D(50, 50))],
            Exclude = exclude ?? [],
            Doors = doors ?? []
        };

    private static Rectangle2D Spot(int x, int y) => new(new Point2D(x, y), new Point2D(x + 1, y + 1));

    [Fact]
    public void Plan_WestEastGap1_OneWestCWDoor()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);

        var (doors, _) = DoorPlanner.Plan(Data(), statics);

        var door = Assert.Single(doors);
        Assert.Equal(typeof(DarkWoodDoor), door.Type);
        Assert.Equal(DoorFacing.WestCW, door.Facing);
        Assert.Equal(new Point3D(11, 10, 0), door.Location);
        Assert.Equal(PlannedDoorSource.Scan, door.Source);
        Assert.Equal(0, door.PairId);
    }

    [Fact]
    public void Plan_WestEastGap2_LinkedPair()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(13, 10, WestEast, 0);

        var (doors, _) = DoorPlanner.Plan(Data(), statics);

        Assert.Equal(2, doors.Count);
        Assert.Equal((DoorFacing.WestCW, new Point3D(11, 10, 0)), (doors[0].Facing, doors[0].Location));
        Assert.Equal((DoorFacing.EastCCW, new Point3D(12, 10, 0)), (doors[1].Facing, doors[1].Location));
        Assert.NotEqual(0, doors[0].PairId);
        Assert.Equal(doors[0].PairId, doors[1].PairId);
    }

    [Fact]
    public void Plan_NorthSouthGap2_LinkedPair()
    {
        var statics = new FakeStatics().Add(10, 10, NorthSouth, 0).Add(10, 13, NorthSouth, 0);

        var (doors, _) = DoorPlanner.Plan(Data(), statics);

        Assert.Equal(2, doors.Count);
        Assert.Equal((DoorFacing.NorthCCW, new Point3D(10, 11, 0)), (doors[0].Facing, doors[0].Location));
        Assert.Equal((DoorFacing.SouthCW, new Point3D(10, 12, 0)), (doors[1].Facing, doors[1].Location));
        Assert.Equal(doors[0].PairId, doors[1].PairId);
    }

    [Fact]
    public void Plan_NorthSouthGap1_OneSouthCWDoor()
    {
        var statics = new FakeStatics().Add(10, 10, NorthSouth, 0).Add(10, 12, NorthSouth, 0);

        var door = Assert.Single(DoorPlanner.Plan(Data(), statics).Doors);

        Assert.Equal((DoorFacing.SouthCW, new Point3D(10, 11, 0)), (door.Facing, door.Location));
    }

    [Fact]
    public void Plan_FrameZWithin1_MatchesAtMinZ()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 6).Add(12, 10, WestEast, 5);

        var door = Assert.Single(DoorPlanner.Plan(Data(), statics).Doors);

        Assert.Equal(5, door.Location.Z);
        Assert.Equal(6, door.FrameZ);
    }

    [Fact]
    public void Plan_FrameZOff2_NoDoor()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 2);

        Assert.Empty(DoorPlanner.Plan(Data(), statics).Doors);
    }

    [Fact]
    public void Plan_OutsideScanArea_NoDoor()
    {
        // Scan areas are end-exclusive: a frame at x2 is not scanned.
        var statics = new FakeStatics().Add(50, 10, WestEast, 0).Add(52, 10, WestEast, 0);

        Assert.Empty(DoorPlanner.Plan(Data(), statics).Doors);
    }

    [Fact]
    public void Plan_Excluded_SkippedWithReason()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);

        var (doors, skipped) = DoorPlanner.Plan(Data(exclude: [Spot(11, 10)]), statics);

        Assert.Empty(doors);
        var skip = Assert.Single(skipped);
        Assert.Equal(DoorSkipReason.Excluded, skip.Reason);
        Assert.Equal(new Point3D(11, 10, 0), skip.Door.Location);
    }

    [Fact]
    public void Plan_PairHalfExcluded_DropsPair()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(13, 10, WestEast, 0);

        var (doors, skipped) = DoorPlanner.Plan(Data(exclude: [Spot(12, 10)]), statics);

        Assert.Empty(doors);
        Assert.Equal(2, skipped.Count);
        Assert.All(skipped, s => Assert.Equal(DoorSkipReason.Excluded, s.Reason));
    }

    [Fact]
    public void Plan_PairHalfUnderOverride_OtherHalfPlacedAlone()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(13, 10, WestEast, 0);
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.EastCW, 0, new Point3D(12, 10, 0));

        var (doors, skipped) = DoorPlanner.Plan(Data(doors: [metal]), statics);

        var scanned = Assert.Single(doors, d => d.Source == PlannedDoorSource.Scan);
        Assert.Equal(
            (DoorFacing.WestCW, new Point3D(11, 10, 0), 0),
            (scanned.Facing, scanned.Location, scanned.PairId)
        );
        Assert.Equal(new Point3D(12, 10, 0), Assert.Single(skipped).Door.Location);
    }

    [Fact]
    public void Plan_OverrideAtScannedSpot_OverrideWins()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(11, 10, 2));

        var (doors, skipped) = DoorPlanner.Plan(Data(doors: [metal]), statics);

        var door = Assert.Single(doors);
        Assert.Equal(typeof(MetalDoor), door.Type);
        Assert.Equal(PlannedDoorSource.Override, door.Source);
        var skip = Assert.Single(skipped);
        Assert.Equal(DoorSkipReason.Override, skip.Reason);
    }

    [Fact]
    public void Plan_OverrideFarInZ_DoesNotSuppress()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);
        var upstairs = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(11, 10, 20));

        var (doors, skipped) = DoorPlanner.Plan(Data(doors: [upstairs]), statics);

        Assert.Equal(2, doors.Count);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Plan_NoScanAreas_OnlyOverrides()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.EastCW, 1109, new Point3D(30, 30, 0));

        var door = Assert.Single(DoorPlanner.Plan(Data(doors: [metal], scan: []), statics).Doors);

        Assert.Equal((typeof(MetalDoor), DoorFacing.EastCW, 1109), (door.Type, door.Facing, door.Hue));
        Assert.Equal(new Point3D(30, 30, 0), door.Location);
    }

    [Fact]
    public void Plan_OverridesComeFirst()
    {
        var statics = new FakeStatics().Add(10, 10, WestEast, 0).Add(12, 10, WestEast, 0);
        var metal = new DoorOverride(typeof(MetalDoor), DoorFacing.WestCW, 0, new Point3D(30, 30, 0));

        var doors = DoorPlanner.Plan(Data(doors: [metal]), statics).Doors;

        Assert.Equal([PlannedDoorSource.Override, PlannedDoorSource.Scan], doors.Select(d => d.Source));
    }
}
