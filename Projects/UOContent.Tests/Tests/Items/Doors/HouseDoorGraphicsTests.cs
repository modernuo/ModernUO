using System.Collections.Generic;
using System.Globalization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Multis;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class HouseDoorGraphicsTests
{
    // First closed graphic, opened and closed sound, then the facing of each graphic pair from there on.
    private static readonly string[] _sets =
    [
        "E8 ED F4 0 1 2 3 4 5 6 7",
        "314 ED F4 0 1 2 3 4 5 6 7",
        "324 ED F4 0 1 2 3 4 5 6 7",
        "334 ED F4 0 1 2 3 4 5 6 7",
        "344 ED F4 0 1 2 3 4 5 6 7",
        "354 ED F4 0 1 2 3 4 5 6 7",
        "675 EC F3 0 1 2 3 4 5 6 7",
        "685 EC F3 0 1 2 3 4 5 6 7",
        "695 EB F2 0 1 2 3 4 5 6 7",
        "6A5 EA F1 0 1 2 3 4 5 6 7",
        "6B5 EA F1 0 1 2 3 4 5 6 7",
        "6C5 EC F3 0 1 2 3 4 5 6 7",
        "6D5 EA F1 0 1 2 3 4 5 6 7",
        "6E5 EA F1 0 1 2 3 4 5 6 7",
        "824 EC F3 0 1 2 3 4 5 6 7",
        "839 EB F2 0 1 2 3 4 5 6 7",
        "84C EC F3 0 1 2 3 4 5 6 7",
        "866 EB F2 0 1 2 3 4 5 6 7",
        "1FED EC F3 0 1 2 3 4 5 6 7",
        "241F FFFFFFFF FFFFFFFF 5",
        "2423 FFFFFFFF FFFFFFFF 0",
        "2A05 FFFFFFFF FFFFFFFF 8 9 A B",
        "2A0D 539 539 8 9 A B",
        "2A15 FFFFFFFF FFFFFFFF 8 9 A B",
        "2D46 EA F1 7 6",
        "2D63 EA F1 6 2 6 2 6 2",
        "2FE2 EA F1 6 2",
        "319C EA F1 3 7 3 7 3 7 7 3 3 2",
        "367B ED F4 0 1 2 3 4 5 6 7",
        "368B EC 3E7 0 1 2 3 4 5 6 7",
        "409B EA F1 2 3 6 7",
        "410C EA F1 2 3 6 7",
        "41C2 EA F1 2 3 6 7",
        "41CF EA F1 2 3 6 7",
        "436E EA F1 2 3 2 3 6 7 6 7",
        "46DD EB F2 2 3 6 7",
        "4D22 EA F1 2 3 6 7",
        "50C8 EA F1 2 3 6 7",
        "50D0 EA F1 2 3 6 7",
        "5142 F0 EF 2 3 6 7",
        "9AD7 ED F4 0 1 2 3 4 5 6 7",
        "9B3C ED F4 0 1 2 3 4 5 6 7"
    ];

    [Fact]
    public void CustomHouse_BuildsEachDoorFromItsClosedGraphic()
    {
        var (from, house) = CreateHouse();

        try
        {
            var count = 0;
            foreach (var set in _sets)
            {
                var values = set.Split(' ');
                for (var i = 3; i < values.Length; i++)
                {
                    AssertDoor(
                        from,
                        house,
                        Parse(values[0]) + 2 * (i - 3),
                        (DoorFacing)Parse(values[i]),
                        Parse(values[1]),
                        Parse(values[2])
                    );
                    count++;
                }
            }

            Assert.Equal(262, count);
        }
        finally
        {
            house.Delete();
            from.Delete();
        }
    }

    [Fact]
    public void CustomHouse_BuildsSomething_ForEveryFixtureGraphic()
    {
        var (from, house) = CreateHouse();

        try
        {
            List<string> lost = [];
            for (var itemId = 0; itemId <= ushort.MaxValue; itemId++)
            {
                if (!DesignState.IsFixture(itemId))
                {
                    continue;
                }

                var fixture = Build(from, house, itemId);
                if (fixture is not HouseTeleporter && !(fixture is BaseDoor door && (door.ClosedId == itemId || door.OpenedId == itemId)))
                {
                    lost.Add($"0x{itemId:X}");
                }
            }

            Assert.Empty(lost);
        }
        finally
        {
            house.Delete();
            from.Delete();
        }
    }

    [Fact]
    public void CustomHouse_LinksDoubleDoors()
    {
        var (from, house) = CreateHouse();

        try
        {
            house.ClearFixtures(from);
            house.AddFixtures(
                from,
                [
                    new MultiTileEntry(0x675, 1, 2, 7, TileFlag.None),
                    new MultiTileEntry(0x677, 2, 2, 7, TileFlag.None),
                    new MultiTileEntry(0x675, 5, 2, 7, TileFlag.None)
                ]
            );

            var west = (BaseDoor)house.Fixtures[0];
            var east = (BaseDoor)house.Fixtures[1];

            Assert.Equal(east, west.Link);
            Assert.Equal(west, east.Link);
            Assert.Null(((BaseDoor)house.Fixtures[2]).Link);
        }
        finally
        {
            house.Delete();
            from.Delete();
        }
    }

    private static int Parse(string hex) => int.Parse(hex, NumberStyles.HexNumber);

    private static (Mobile, HouseFoundation) CreateHouse()
    {
        var from = new PlayerMobile(World.NewMobile);
        from.DefaultMobileInit();

        return (from, new HouseFoundation(from, 0x13EC, 425, 3));
    }

    private static Item Build(Mobile from, HouseFoundation house, int itemId)
    {
        house.ClearFixtures(from);
        house.AddFixtures(from, [new MultiTileEntry((ushort)itemId, 1, 2, 7, TileFlag.None)]);

        return house.Fixtures.Count == 1 ? house.Fixtures[0] : null;
    }

    private static void AssertDoor(
        Mobile from, HouseFoundation house, int closedId, DoorFacing facing, int openedSound, int closedSound
    )
    {
        Assert.True(DesignState.IsFixture(closedId), $"0x{closedId:X} is not a fixture");

        var door = Assert.IsType<GenericHouseDoor>(Build(from, house, closedId));

        Assert.Equal(
            (closedId, closedId + 1, facing, BaseDoor.GetOffset(facing), openedSound, closedSound, true),
            (door.ClosedId, door.OpenedId, door.Facing, door.Offset, door.OpenedSound, door.ClosedSound, door.Locked)
        );
    }
}
