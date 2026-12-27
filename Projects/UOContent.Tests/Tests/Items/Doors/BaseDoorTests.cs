using Server;
using Server.Engines.Spawners;
using Server.Items;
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
}
