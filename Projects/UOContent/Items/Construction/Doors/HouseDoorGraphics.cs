using System;
using System.Collections.Generic;

namespace Server.Items;

/// <summary>
/// The doors that can be placed in a house design, by graphic.
/// </summary>
public static class HouseDoorGraphics
{
    private static readonly Dictionary<int, DoorGraphic> _byGraphic = Build();

    /// <summary>
    /// Finds the door that a graphic belongs to, whether it is the closed or the open one.
    /// </summary>
    public static bool TryGet(int itemId, out DoorGraphic graphic) => _byGraphic.TryGetValue(itemId, out graphic);

    private static Dictionary<int, DoorGraphic> Build()
    {
        Dictionary<int, DoorGraphic> byGraphic = [];

        ReadOnlySpan<Type> types =
        [
            typeof(SecretStoneDoor1),
            typeof(SecretDungeonDoor),
            typeof(SecretStoneDoor2),
            typeof(SecretWoodenDoor),
            typeof(SecretLightWoodDoor),
            typeof(SecretStoneDoor3),
            typeof(MetalDoor),
            typeof(BarredMetalDoor),
            typeof(RattanDoor),
            typeof(DarkWoodDoor),
            typeof(MediumWoodDoor),
            typeof(MetalDoor2),
            typeof(LightWoodDoor),
            typeof(StrongWoodDoor),
            typeof(IronGate),
            typeof(LightWoodGate),
            typeof(IronGateShort),
            typeof(DarkWoodGate),
            typeof(BarredMetalDoor2)
        ];

        for (var i = 0; i < types.Length; i++)
        {
            Add(byGraphic, DoorGraphics.GetAll(types[i]));
        }

        Add(byGraphic, DoorGraphics.Pairs(0x241F, -1, -1, DoorFacing.NorthCCW)); // Japanese
        Add(byGraphic, DoorGraphics.Pairs(0x2423, -1, -1, DoorFacing.WestCW));

        ReadOnlySpan<DoorFacing> sliding =
        [
            DoorFacing.SouthSW, DoorFacing.SouthSE, DoorFacing.WestSS, DoorFacing.WestSN
        ];

        Add(byGraphic, DoorGraphics.Pairs(0x2A05, -1, -1, sliding)); // Paper
        Add(byGraphic, DoorGraphics.Pairs(0x2A0D, 0x539, 0x539, sliding)); // Cloth
        Add(byGraphic, DoorGraphics.Pairs(0x2A15, -1, -1, sliding)); // Wooden

        // The facings of each elven door are spread over separate ranges.
        Add(byGraphic, DoorGraphics.Pairs(0x2D46, 0xEA, 0xF1, DoorFacing.NorthCW, DoorFacing.SouthCCW));
        Add(byGraphic, DoorGraphics.Pairs(0x2D63, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.WestCCW));
        Add(byGraphic, DoorGraphics.Pairs(0x2D67, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.WestCCW));
        Add(byGraphic, DoorGraphics.Pairs(0x2D6B, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.WestCCW));
        Add(byGraphic, DoorGraphics.Pairs(0x2FE2, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.WestCCW));
        Add(byGraphic, DoorGraphics.Pairs(0x319C, 0xEA, 0xF1, DoorFacing.EastCW, DoorFacing.NorthCW));
        Add(byGraphic, DoorGraphics.Pairs(0x31A0, 0xEA, 0xF1, DoorFacing.EastCW, DoorFacing.NorthCW));
        Add(byGraphic, DoorGraphics.Pairs(0x31A4, 0xEA, 0xF1, DoorFacing.EastCW, DoorFacing.NorthCW));
        Add(byGraphic, DoorGraphics.Pairs(0x31A8, 0xEA, 0xF1, DoorFacing.NorthCW, DoorFacing.EastCW));
        Add(byGraphic, DoorGraphics.Pairs(0x31AC, 0xEA, 0xF1, DoorFacing.EastCW, DoorFacing.WestCCW));

        Add(byGraphic, DoorGraphics.Swinging(0x367B, 0xED, 0xF4)); // Crystal
        Add(byGraphic, DoorGraphics.Swinging(0x368B, 0xEC, 0x3E7)); // Shadow

        ReadOnlySpan<DoorFacing> gargish =
        [
            DoorFacing.WestCCW, DoorFacing.EastCW, DoorFacing.SouthCCW, DoorFacing.NorthCW
        ];

        Add(byGraphic, DoorGraphics.Pairs(0x409B, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x410C, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x41C2, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x41CF, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x436E, 0xEA, 0xF1, DoorFacing.WestCCW, DoorFacing.EastCW));
        Add(byGraphic, DoorGraphics.Pairs(0x4372, 0xEA, 0xF1, DoorFacing.WestCCW, DoorFacing.EastCW));
        Add(byGraphic, DoorGraphics.Pairs(0x4376, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.NorthCW));
        Add(byGraphic, DoorGraphics.Pairs(0x437A, 0xEA, 0xF1, DoorFacing.SouthCCW, DoorFacing.NorthCW));
        Add(byGraphic, DoorGraphics.Pairs(0x46DD, 0xEB, 0xF2, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x4D22, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x50C8, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x50D0, 0xEA, 0xF1, gargish));
        Add(byGraphic, DoorGraphics.Pairs(0x5142, 0xF0, 0xEF, gargish));

        Add(byGraphic, DoorGraphics.Swinging(0x9AD7, 0xED, 0xF4)); // Jungle
        Add(byGraphic, DoorGraphics.Swinging(0x9B3C, 0xED, 0xF4)); // Shadowguard

        return byGraphic;
    }

    private static void Add(Dictionary<int, DoorGraphic> byGraphic, ReadOnlySpan<DoorGraphic> graphics)
    {
        for (var i = 0; i < graphics.Length; i++)
        {
            byGraphic.Add(graphics[i].ClosedId, graphics[i]);
            byGraphic.Add(graphics[i].OpenedId, graphics[i]);
        }
    }
}
