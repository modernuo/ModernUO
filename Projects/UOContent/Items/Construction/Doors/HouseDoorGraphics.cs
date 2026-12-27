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
            typeof(BarredMetalDoor2),
            typeof(JapaneseDoor),
            typeof(PaperSlidingDoor),
            typeof(ClothSlidingDoor),
            typeof(WoodenSlidingDoor),
            typeof(ElvenWoodDoor),
            typeof(ElvenWhiteWoodDoor),
            typeof(ElvenOrnateDoor),
            typeof(ElvenKiaWoodDoor),
            typeof(ElvenMoonDoor),
            typeof(CrystalDoor),
            typeof(ShadowDoor),
            typeof(GargishCarvedGreenDoor),
            typeof(GargishBrownDoor),
            typeof(SunDoor),
            typeof(GargishGreyDoor),
            typeof(GargishSetDoor),
            typeof(GargishSetDoor2),
            typeof(RuinedDoor),
            typeof(GargishBlueDoor),
            typeof(GargishRedDoor),
            typeof(GargishRedDoor2),
            typeof(GargishPrisonDoor),
            typeof(JungleDoor),
            typeof(ShadowguardDoor)
        ];

        for (var i = 0; i < types.Length; i++)
        {
            Add(byGraphic, DoorGraphics.GetAll(types[i]));
        }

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
