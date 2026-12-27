using System;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Mobiles;
using Server.Multis;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class BaseDoorTests
{
    private static readonly Point3D _spot = new(1400, 1400, 0);

    [Fact]
    public void ClosedLocation_StaysPut_WhileDoorOpensAndCloses()
    {
        BaseDoor[] doors = [new MetalDoor(DoorFacing.EastCW), new PortcullisNS()];

        try
        {
            foreach (var door in doors)
            {
                door.MoveToWorld(_spot, Map.Felucca);
                Assert.Equal(_spot, door.ClosedLocation);

                door.Open = true;
                Assert.NotEqual(_spot, door.Location);
                Assert.Equal(_spot, door.ClosedLocation);

                door.Open = false;
                Assert.Equal(_spot, door.Location);
                Assert.Equal(_spot, door.ClosedLocation);
            }
        }
        finally
        {
            foreach (var door in doors)
            {
                door.Delete();
            }
        }
    }

    [Fact]
    public void Delete_UnlinksPartner()
    {
        var a = new MetalDoor(DoorFacing.WestCW);
        var b = new MetalDoor(DoorFacing.EastCCW);

        try
        {
            a.Link = b;
            b.Link = a;

            a.Delete();

            Assert.Null(b.Link);
        }
        finally
        {
            a.Delete();
            b.Delete();
        }
    }

    [Fact]
    public void Delete_InChain_UnlinksOnlyThePreviousDoor()
    {
        var a = new MetalDoor(DoorFacing.WestCW);
        var b = new MetalDoor(DoorFacing.WestCW);
        var c = new MetalDoor(DoorFacing.WestCW);

        try
        {
            a.Link = b;
            b.Link = c;
            c.Link = a;

            b.Delete();

            Assert.Null(a.Link);
            Assert.Equal(a, c.Link);
        }
        finally
        {
            a.Delete();
            b.Delete();
            c.Delete();
        }
    }

    [Fact]
    public void Delete_KeepsPartnersLinkToAnotherDoor()
    {
        var a = new MetalDoor(DoorFacing.WestCW);
        var b = new MetalDoor(DoorFacing.EastCCW);
        var copy = new MetalDoor(DoorFacing.WestCW);

        try
        {
            a.Link = b;
            b.Link = a;
            copy.Link = b;

            copy.Delete();

            Assert.Equal(b, a.Link);
            Assert.Equal(a, b.Link);
        }
        finally
        {
            a.Delete();
            b.Delete();
            copy.Delete();
        }
    }

    [Fact]
    public void Delete_ReleasesSpawner()
    {
        var spawner = new Spawner();
        var door = new MetalDoor(DoorFacing.WestCW);

        try
        {
            door.Spawner = spawner;

            door.Delete();

            Assert.Null(door.Spawner);
        }
        finally
        {
            door.Delete();
            spawner.Delete();
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void Use_OpensLockedPair_OnlyWithTheKeysOfBoth(bool firstKey, bool secondKey, bool opens)
    {
        var (from, a, b) = CreatePair(new MetalDoor(DoorFacing.WestCW), new MetalDoor(DoorFacing.EastCCW));

        try
        {
            a.KeyValue = 1;
            b.KeyValue = 2;
            a.Locked = true;
            b.Locked = true;

            if (firstKey)
            {
                from.Backpack.DropItem(new Key(KeyType.Iron, 1));
            }

            if (secondKey)
            {
                from.Backpack.DropItem(new Key(KeyType.Iron, 2));
            }

            a.Use(from);

            Assert.Equal((opens, opens), (a.Open, b.Open));
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    [Fact]
    public void Use_LeavesPairShut_WhenOnlyThePartnerIsLocked()
    {
        var (from, a, b) = CreatePair(new MetalDoor(DoorFacing.WestCW), new MetalDoor(DoorFacing.EastCCW));

        try
        {
            b.KeyValue = 2;
            b.Locked = true;
            Assert.False(a.Locked);

            a.Use(from);

            Assert.Equal((false, false), (a.Open, b.Open));
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    [Fact]
    public void Use_LeavesPairShut_WhenThePartnerDeniesAccess()
    {
        // A house door that stands in no house denies everyone.
        var (from, a, b) = CreatePair(new MetalDoor(DoorFacing.WestCW), new MetalHouseDoor(DoorFacing.EastCCW));

        try
        {
            a.Use(from);

            Assert.Equal((false, false), (a.Open, b.Open));
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    [Fact]
    public void Use_OpensBothDoors_WhenBothAllowIt()
    {
        var (from, a, b) = CreatePair(new MetalDoor(DoorFacing.WestCW), new MetalDoor(DoorFacing.EastCCW));

        try
        {
            a.Use(from);

            Assert.Equal((true, true), (a.Open, b.Open));
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    [Theory]
    [InlineData(1u, 1u, true)]
    [InlineData(1u, 2u, false)]
    public void Locked_IsShared_OnlyWhenTheSameKeyFitsBoth(uint firstKey, uint secondKey, bool shared)
    {
        var (from, a, b) = CreatePair(new MetalDoor(DoorFacing.WestCW), new MetalDoor(DoorFacing.EastCCW));

        try
        {
            a.KeyValue = firstKey;
            b.KeyValue = secondKey;

            a.Locked = true;
            Assert.Equal(shared, b.Locked);

            b.Locked = true;
            a.Locked = false;
            Assert.Equal(!shared, b.Locked);
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    [Fact]
    public void Level_IsShared_ByLinkedHouseDoors()
    {
        var (from, a, b) = CreatePair(new MetalHouseDoor(DoorFacing.WestCW), new MetalHouseDoor(DoorFacing.EastCCW));

        try
        {
            ((BaseHouseDoor)a).Level = SecureLevel.CoOwners;
            Assert.Equal(SecureLevel.CoOwners, ((BaseHouseDoor)b).Level);

            ((BaseHouseDoor)b).Level = SecureLevel.Friends;
            Assert.Equal(SecureLevel.Friends, ((BaseHouseDoor)a).Level);
        }
        finally
        {
            Delete(from, a, b);
        }
    }

    private static (PlayerMobile, BaseDoor, BaseDoor) CreatePair(BaseDoor a, BaseDoor b)
    {
        var from = new PlayerMobile(World.NewMobile);
        from.DefaultMobileInit();
        from.AddItem(new Backpack());

        a.MoveToWorld(_spot, Map.Felucca);
        b.MoveToWorld(new Point3D(_spot.X + 1, _spot.Y, _spot.Z), Map.Felucca);
        a.Link = b;
        b.Link = a;

        return (from, a, b);
    }

    private static void Delete(params ReadOnlySpan<IEntity> entities)
    {
        foreach (var entity in entities)
        {
            entity.Delete();
        }
    }
}
