using Server;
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
}
