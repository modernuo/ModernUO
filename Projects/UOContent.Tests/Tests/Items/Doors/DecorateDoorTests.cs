using Server;
using Server.Commands;
using Server.Items;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class DecorateDoorTests
{
    private static readonly Point3D _spot = new(1410, 1410, 0);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FindDoor_RecognizesADoorStandingOpenOrClosed(bool open)
    {
        BaseDoor[] doors = [new MetalDoor(DoorFacing.EastCW), new PortcullisNS()];

        foreach (var door in doors)
        {
            try
            {
                door.MoveToWorld(_spot, Map.Felucca);
                door.Open = open;

                Assert.True(DecorationList.FindDoor(_spot, Map.Felucca, door.ClosedId));
                Assert.False(door.Deleted);
            }
            finally
            {
                door.Delete();
            }
        }
    }

    [Fact]
    public void FindDoor_DeletesOnlyOtherDoorsOfTheSameSpot()
    {
        var other = new MetalDoor(DoorFacing.EastCW);
        var neighbor = new MetalDoor(DoorFacing.WestCCW);

        try
        {
            other.MoveToWorld(_spot, Map.Felucca);
            other.Open = true;
            neighbor.MoveToWorld(new Point3D(_spot.X - 1, _spot.Y, _spot.Z), Map.Felucca);

            Assert.False(DecorationList.FindDoor(_spot, Map.Felucca, 0x6A5));
            Assert.True(other.Deleted);
            Assert.False(neighbor.Deleted);
        }
        finally
        {
            other.Delete();
            neighbor.Delete();
        }
    }
}
