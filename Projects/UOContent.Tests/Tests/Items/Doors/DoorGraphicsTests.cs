using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Gumps;
using Server.Items;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class DoorGraphicsTests
{
    public static TheoryData<Type, int, int, int> SwingingDoors => new()
    {
        { typeof(SecretStoneDoor1), 0xE8, 0xED, 0xF4 },
        { typeof(SecretDungeonDoor), 0x314, 0xED, 0xF4 },
        { typeof(SecretStoneDoor2), 0x324, 0xED, 0xF4 },
        { typeof(SecretWoodenDoor), 0x334, 0xED, 0xF4 },
        { typeof(SecretLightWoodDoor), 0x344, 0xED, 0xF4 },
        { typeof(SecretStoneDoor3), 0x354, 0xED, 0xF4 },
        { typeof(MetalDoor), 0x675, 0xEC, 0xF3 },
        { typeof(MetalHouseDoor), 0x675, 0xEC, 0xF3 },
        { typeof(BarredMetalDoor), 0x685, 0xEC, 0xF3 },
        { typeof(RattanDoor), 0x695, 0xEB, 0xF2 },
        { typeof(DarkWoodDoor), 0x6A5, 0xEA, 0xF1 },
        { typeof(DarkWoodHouseDoor), 0x6A5, 0xEA, 0xF1 },
        { typeof(MediumWoodDoor), 0x6B5, 0xEA, 0xF1 },
        { typeof(MetalDoor2), 0x6C5, 0xEC, 0xF3 },
        { typeof(LightWoodDoor), 0x6D5, 0xEA, 0xF1 },
        { typeof(StrongWoodDoor), 0x6E5, 0xEA, 0xF1 },
        { typeof(IronGate), 0x824, 0xEC, 0xF3 },
        { typeof(LightWoodGate), 0x839, 0xEB, 0xF2 },
        { typeof(IronGateShort), 0x84C, 0xEC, 0xF3 },
        { typeof(DarkWoodGate), 0x866, 0xEB, 0xF2 },
        { typeof(BarredMetalDoor2), 0x1FED, 0xEC, 0xF3 }
    };

    [Theory]
    [MemberData(nameof(SwingingDoors))]
    public void SwingingDoor_LooksAndSoundsRight_ForEveryFacing(Type type, int firstId, int openedSound, int closedSound)
    {
        for (var facing = DoorFacing.WestCW; facing <= DoorFacing.NorthCW; facing++)
        {
            var door = Construct(type, facing);

            try
            {
                Assert.Equal(firstId + 2 * (int)facing, door.ClosedId);
                Assert.Equal(firstId + 2 * (int)facing + 1, door.OpenedId);
                Assert.Equal(BaseDoor.GetOffset(facing), door.Offset);
                Assert.Equal(openedSound, door.OpenedSound);
                Assert.Equal(closedSound, door.ClosedSound);
            }
            finally
            {
                door.Delete();
            }
        }
    }

    [Fact]
    public void Lookup_AgreesWithConstructedDoor_ForEveryTypeAndFacing()
    {
        var types = GetTypesBuiltFromOnlyAFacing();
        Assert.NotEmpty(types);

        foreach (var type in types)
        {
            Assert.False(DoorGraphics.GetAll(type).IsEmpty, $"{type.Name} is not listed");

            foreach (var facing in Enum.GetValues<DoorFacing>())
            {
                if (!DoorGraphics.TryGet(type, facing, out var graphic))
                {
                    continue;
                }

                var door = Construct(type, facing);

                try
                {
                    Assert.Equal(graphic.ClosedId, door.ItemID);
                    Assert.Equal(
                        graphic,
                        new DoorGraphic(
                            door.ClosedId, door.OpenedId, facing, door.Offset, door.OpenedSound, door.ClosedSound
                        )
                    );
                }
                finally
                {
                    door.Delete();
                }
            }
        }
    }

    [Fact]
    public void ItemIdLookup_FindsOneDoor_ForEveryListedGraphic()
    {
        foreach (var type in GetTypesBuiltFromOnlyAFacing())
        {
            foreach (var graphic in DoorGraphics.GetAll(type))
            {
                Assert.True(DoorGraphics.TryGet(graphic.ClosedId, out var byClosed));
                Assert.Equal(graphic, byClosed);
                Assert.True(DoorGraphics.TryGet(graphic.OpenedId, out var byOpened));
                Assert.Equal(graphic, byOpened);
            }
        }
    }

    [Fact]
    public void DerivedDoor_UsesTheGraphicsOfItsBaseType()
    {
        var door = new DerivedDoor(DoorFacing.EastCW);

        try
        {
            Assert.Equal((0x67B, 0x67C), (door.ClosedId, door.OpenedId));
        }
        finally
        {
            door.Delete();
        }
    }

    [Theory]
    [InlineData(typeof(JapaneseDoor), DoorFacing.EastCW, 0x6AB)]
    [InlineData(typeof(ElvenMoonDoor), DoorFacing.WestCW, 0x6A5)]
    [InlineData(typeof(MetalHouseDoor), DoorFacing.SouthSE, 0x2A17)]
    [InlineData(typeof(MetalDoor), (DoorFacing)99, 0x6A5)]
    public void UnsupportedFacing_GivesAWoodenDoor(Type type, DoorFacing facing, int closedId)
    {
        var door = Construct(type, facing);

        try
        {
            Assert.True(DoorGraphics.TryGet(closedId, out var expected));
            Assert.Equal(
                expected,
                new DoorGraphic(
                    door.ClosedId, door.OpenedId, expected.Facing, door.Offset, door.OpenedSound, door.ClosedSound
                )
            );
        }
        finally
        {
            door.Delete();
        }
    }

    private class DerivedDoor(DoorFacing facing) : MetalDoor(facing);

    [Fact]
    public void AddDoorGump_ListsEveryDoorOnce()
    {
        List<Type> listed = [];
        foreach (var page in AddDoorGump.Pages)
        {
            listed.AddRange(page);
        }

        var expected = GetTypesBuiltFromOnlyAFacing();
        expected.RemoveAll(type => type.IsSubclassOf(typeof(BaseHouseDoor)));

        Assert.Equal(expected.OrderBy(type => type.Name), listed.OrderBy(type => type.Name));
    }

    [Theory]
    [InlineData(typeof(PortcullisNS))]
    [InlineData(typeof(PortcullisEW))]
    [InlineData(typeof(GenericHouseDoor))]
    [InlineData(typeof(Item))]
    public void Lookup_HasNoAnswer_ForTypesWithoutFixedGraphics(Type type)
    {
        Assert.False(DoorGraphics.TryGet(type, DoorFacing.WestCW, out _));
    }

    [Theory]
    [InlineData(true, 0x680, 0x681)]
    [InlineData(false, 0x676, 0x677)]
    public void GenericHouseDoor_AdjustsGraphicsOnlyWhenAsked(bool autoAdjust, int closedId, int openedId)
    {
        var door = new GenericHouseDoor(DoorFacing.NorthCCW, 0x676, 0xEC, 0xF3, autoAdjust);

        try
        {
            Assert.Equal(closedId, door.ClosedId);
            Assert.Equal(openedId, door.OpenedId);
            Assert.Equal(DoorFacing.NorthCCW, door.Facing);
            Assert.Equal(BaseDoor.GetOffset(DoorFacing.NorthCCW), door.Offset);
        }
        finally
        {
            door.Delete();
        }
    }

    private static BaseDoor Construct(Type type, DoorFacing facing) =>
        (BaseDoor)Activator.CreateInstance(type, facing)!;

    private static List<Type> GetTypesBuiltFromOnlyAFacing()
    {
        List<Type> types = [];
        foreach (var type in typeof(BaseDoor).Assembly.GetTypes())
        {
            if (!type.IsAbstract && type.IsSubclassOf(typeof(BaseDoor)) &&
                type.GetConstructor([typeof(DoorFacing)]) != null)
            {
                types.Add(type);
            }
        }

        return types;
    }
}
