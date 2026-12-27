using Server;
using Server.Engines.Doom;
using Server.Items;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class GauntletSpawnerTests
{
    [Fact]
    public void StartingAFight_ClosesAndLocksBothDoors()
    {
        var west = new MetalDoor(DoorFacing.WestCW);
        var east = new MetalDoor(DoorFacing.EastCCW);
        var spawner = new GauntletSpawner { Door = west };

        try
        {
            west.MoveToWorld(new Point3D(1400, 1400, 0), Map.Felucca);
            east.MoveToWorld(new Point3D(1401, 1400, 0), Map.Felucca);
            west.Link = east;
            east.Link = west;
            west.Open = true;
            east.Open = true;

            spawner.State = GauntletSpawnerState.InProgress;

            Assert.Equal((false, false), (west.Open, east.Open));
            Assert.Equal((true, true), (west.Locked, east.Locked));
        }
        finally
        {
            spawner.Delete();
            west.Delete();
            east.Delete();
        }
    }
}
