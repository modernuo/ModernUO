using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Xunit;

namespace UOContent.Tests.Doors;

[Collection("Sequential UOContent Tests")]
public class DoorPlacerTests : IDisposable
{
    private const int X = 1200;
    private const int Y = 1200;

    private static Map Map => Map.Felucca;

    public void Dispose()
    {
        var doors = new List<BaseDoor>();
        foreach (var door in Map.GetItemsInRange<BaseDoor>(new Point3D(X, Y, 0), 10))
        {
            doors.Add(door);
        }

        for (var i = 0; i < doors.Count; i++)
        {
            doors[i].Delete();
        }
    }

    private static PlannedDoor Door(
        Type type, DoorFacing facing, int x, int y, int z = 0, PlannedDoorSource source = PlannedDoorSource.Override,
        int pairId = 0, int hue = 0
    ) => new(type, facing, hue, new Point3D(x, y, z), source, pairId, z);

    private static List<BaseDoor> DoorsNear()
    {
        var doors = new List<BaseDoor>();
        foreach (var door in Map.GetItemsInRange<BaseDoor>(new Point3D(X, Y, 0), 10))
        {
            doors.Add(door);
        }

        return doors;
    }

    [Fact]
    public void Place_EmptySpot_Places()
    {
        var result = DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)], Map);

        Assert.Equal((1, 0, 0), result);
        var door = Assert.Single(DoorsNear());
        Assert.IsType<MetalDoor>(door);
        Assert.Equal(new Point3D(X, Y, 0), door.Location);
    }

    [Fact]
    public void Place_SameDoorTwice_SecondRunKeeps()
    {
        PlannedDoor[] plan = [Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)];

        DoorPlacer.Place(plan, Map);
        var second = DoorPlacer.Place(plan, Map);

        Assert.Equal((0, 1, 0), second);
        Assert.Single(DoorsNear());
    }

    [Fact]
    public void Place_OpenSameDoor_Skipped()
    {
        PlannedDoor[] plan = [Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)];
        DoorPlacer.Place(plan, Map);
        Assert.Single(DoorsNear()).Open = true;

        var second = DoorPlacer.Place(plan, Map);

        Assert.Equal((0, 1, 0), second);
        Assert.Single(DoorsNear());
    }

    [Fact]
    public void Place_DifferentFacing_Replaced()
    {
        DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)], Map);

        var result = DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.EastCCW, X, Y)], Map);

        var probe = new MetalDoor(DoorFacing.EastCCW);
        var expected = probe.ClosedId;
        probe.Delete();
        Assert.Equal((0, 0, 1), result);
        Assert.Equal(expected, Assert.Single(DoorsNear()).ClosedId);
    }

    [Fact]
    public void Place_DifferentDoor_ReplacedThenStable()
    {
        var old = new DarkWoodDoor(DoorFacing.WestCW);
        old.MoveToWorld(new Point3D(X, Y, 2), Map);
        PlannedDoor[] plan = [Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)];

        var first = DoorPlacer.Place(plan, Map);
        var second = DoorPlacer.Place(plan, Map);

        Assert.Equal((0, 0, 1), first);
        Assert.Equal((0, 1, 0), second);
        Assert.IsType<MetalDoor>(Assert.Single(DoorsNear()));
        Assert.True(old.Deleted);
    }

    [Fact]
    public void Place_DuplicateAtSpot_KeepsMatchDeletesOthers()
    {
        // DoorGen and Decorate both placed a door at override spots, leaving two doors on one tile.
        var scanned = new DarkWoodDoor(DoorFacing.WestCW);
        scanned.MoveToWorld(new Point3D(X, Y, 0), Map);
        var decorated = new MetalDoor(DoorFacing.WestCW);
        decorated.MoveToWorld(new Point3D(X, Y, 0), Map);

        var result = DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)], Map);

        Assert.Equal((0, 1, 0), result);
        Assert.Same(decorated, Assert.Single(DoorsNear()));
        Assert.True(scanned.Deleted);
    }

    [Fact]
    public void Place_SameDoorWrongZ_Replaced()
    {
        var off = new DarkWoodDoor(DoorFacing.WestCW);
        off.MoveToWorld(new Point3D(X, Y, 5), Map);

        var result = DoorPlacer.Place([Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X, Y)], Map);

        Assert.Equal((0, 0, 1), result);
        Assert.Equal(0, Assert.Single(DoorsNear()).Z);
    }

    [Fact]
    public void Place_TwoRecordsTenZApart_BothPlacedThenStable()
    {
        PlannedDoor[] plan =
        [
            Door(typeof(DarkWoodGate), DoorFacing.WestCW, X, Y, 40),
            Door(typeof(DarkWoodGate), DoorFacing.WestCW, X, Y, 50)
        ];

        var first = DoorPlacer.Place(plan, Map);
        var second = DoorPlacer.Place(plan, Map);

        Assert.Equal((2, 0, 0), first);
        Assert.Equal((0, 2, 0), second);
        Assert.Equal(2, DoorsNear().Count);
    }

    [Fact]
    public void Place_ScannedSpotWithOtherDoorType_LeftAlone()
    {
        var staff = new MetalDoor(DoorFacing.WestCW);
        staff.MoveToWorld(new Point3D(X, Y, 0), Map);

        var result = DoorPlacer.Place(
            [Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X, Y, source: PlannedDoorSource.Scan)],
            Map
        );

        Assert.Equal((0, 0, 0), result);
        Assert.Same(staff, Assert.Single(DoorsNear()));
    }

    [Fact]
    public void Place_KeptHalfLinkedToReplacedHalf_Relinks()
    {
        var left = new MetalDoor(DoorFacing.WestCW);
        left.MoveToWorld(new Point3D(X, Y, 0), Map);
        var right = new MetalDoor(DoorFacing.EastCCW);
        right.MoveToWorld(new Point3D(X + 1, Y, 0), Map);
        left.Link = right;
        right.Link = left;

        DoorPlacer.Place(
            [Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y), Door(typeof(MetalDoor), DoorFacing.EastCW, X + 1, Y)],
            Map
        );

        Assert.True(right.Deleted);
        var newRight = Assert.Single(DoorsNear(), d => d.X == X + 1);
        Assert.Same(newRight, left.Link);
        Assert.Same(left, newRight.Link);
    }

    [Fact]
    public void Remove_ExcludedScannedDoor_DeletesOnlyMatchingDarkWoodDoor()
    {
        DoorPlacer.Place([Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X, Y, source: PlannedDoorSource.Scan)], Map);
        var staff = new MetalDoor(DoorFacing.WestCW);
        staff.MoveToWorld(new Point3D(X + 3, Y, 0), Map);

        var removed = DoorPlacer.Remove(
            [
                Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X, Y, source: PlannedDoorSource.Scan),
                Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X + 3, Y, source: PlannedDoorSource.Scan)
            ],
            Map
        );

        Assert.Equal(1, removed);
        Assert.Same(staff, Assert.Single(DoorsNear()));
    }

    [Fact]
    public void Place_DoorFarAboveInZ_NotTouched()
    {
        var upstairs = new DarkWoodDoor(DoorFacing.WestCW);
        upstairs.MoveToWorld(new Point3D(X, Y, 20), Map);

        var result = DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y)], Map);

        Assert.Equal((1, 0, 0), result);
        Assert.False(upstairs.Deleted);
    }

    [Fact]
    public void Place_ScannedPair_LinkedBothWays()
    {
        DoorPlacer.Place(
            [
                Door(typeof(DarkWoodDoor), DoorFacing.WestCW, X, Y, source: PlannedDoorSource.Scan, pairId: 1),
                Door(typeof(DarkWoodDoor), DoorFacing.EastCCW, X + 1, Y, source: PlannedDoorSource.Scan, pairId: 1)
            ],
            Map
        );

        var doors = DoorsNear().OrderBy(d => d.X).ToList();
        Assert.Equal(2, doors.Count);
        Assert.Same(doors[1], doors[0].Link);
        Assert.Same(doors[0], doors[1].Link);
    }

    [Fact]
    public void Place_OverrideNextToSameType_Linked()
    {
        DoorPlacer.Place(
            [
                Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y),
                Door(typeof(MetalDoor), DoorFacing.EastCCW, X + 1, Y)
            ],
            Map
        );

        var doors = DoorsNear().OrderBy(d => d.X).ToList();
        Assert.Same(doors[1], doors[0].Link);
        Assert.Same(doors[0], doors[1].Link);
    }

    [Fact]
    public void Place_Hue_Applied()
    {
        DoorPlacer.Place([Door(typeof(MetalDoor), DoorFacing.WestCW, X, Y, hue: 1109)], Map);

        Assert.Equal(1109, Assert.Single(DoorsNear()).Hue);
    }
}

