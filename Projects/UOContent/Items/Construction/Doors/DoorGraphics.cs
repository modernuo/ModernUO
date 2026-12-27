using System;
using System.Collections.Generic;

namespace Server.Items;

/// <summary>
/// How a door looks, moves and sounds when placed with one facing.
/// </summary>
/// <param name="ClosedId">The graphic shown while closed.</param>
/// <param name="OpenedId">The graphic shown while open.</param>
/// <param name="Facing">The facing these graphics are drawn for.</param>
/// <param name="Offset">How far the door moves from its closed location when it opens.</param>
/// <param name="OpenedSound">The sound played when it opens, or -1 for none.</param>
/// <param name="ClosedSound">The sound played when it closes, or -1 for none.</param>
public readonly record struct DoorGraphic(
    int ClosedId, int OpenedId, DoorFacing Facing, Point3D Offset, int OpenedSound, int ClosedSound
);

/// <summary>
/// The graphics of each door type for each facing, for constructing doors and for reading them without constructing one.
/// Types with no facing, or whose graphics are chosen per door, are not listed.
/// </summary>
public static class DoorGraphics
{
    private static readonly Dictionary<Type, DoorGraphic[]> _graphics = new()
    {
        [typeof(SecretStoneDoor1)] = Swinging(0xE8, 0xED, 0xF4),
        [typeof(SecretDungeonDoor)] = Swinging(0x314, 0xED, 0xF4),
        [typeof(SecretStoneDoor2)] = Swinging(0x324, 0xED, 0xF4),
        [typeof(SecretWoodenDoor)] = Swinging(0x334, 0xED, 0xF4),
        [typeof(SecretLightWoodDoor)] = Swinging(0x344, 0xED, 0xF4),
        [typeof(SecretStoneDoor3)] = Swinging(0x354, 0xED, 0xF4),
        [typeof(MetalDoor)] = Swinging(0x675, 0xEC, 0xF3),
        [typeof(MetalHouseDoor)] = Swinging(0x675, 0xEC, 0xF3),
        [typeof(BarredMetalDoor)] = Swinging(0x685, 0xEC, 0xF3),
        [typeof(RattanDoor)] = Swinging(0x695, 0xEB, 0xF2),
        [typeof(DarkWoodDoor)] = Swinging(0x6A5, 0xEA, 0xF1),
        [typeof(DarkWoodHouseDoor)] = Swinging(0x6A5, 0xEA, 0xF1),
        [typeof(MediumWoodDoor)] = Swinging(0x6B5, 0xEA, 0xF1),
        [typeof(MetalDoor2)] = Swinging(0x6C5, 0xEC, 0xF3),
        [typeof(LightWoodDoor)] = Swinging(0x6D5, 0xEA, 0xF1),
        [typeof(StrongWoodDoor)] = Swinging(0x6E5, 0xEA, 0xF1),
        [typeof(IronGate)] = Swinging(0x824, 0xEC, 0xF3),
        [typeof(LightWoodGate)] = Swinging(0x839, 0xEB, 0xF2),
        [typeof(IronGateShort)] = Swinging(0x84C, 0xEC, 0xF3),
        [typeof(DarkWoodGate)] = Swinging(0x866, 0xEB, 0xF2),
        [typeof(BarredMetalDoor2)] = Swinging(0x1FED, 0xEC, 0xF3),
        [typeof(JapaneseDoor)] =
        [
            Pair(0x2423, DoorFacing.WestCW, -1, -1),
            Pair(0x241F, DoorFacing.NorthCCW, -1, -1)
        ],
        [typeof(PaperSlidingDoor)] = Sliding(0x2A05, -1, -1),
        [typeof(ClothSlidingDoor)] = Sliding(0x2A0D, 0x539, 0x539),
        [typeof(WoodenSlidingDoor)] = Sliding(0x2A15, -1, -1),
        [typeof(ElvenWoodDoor)] =
        [
            Pair(0x31AE, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x31AC, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x2D48, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x2D46, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(ElvenWhiteWoodDoor)] =
        [
            Pair(0x2D65, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x31A0, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x2D63, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x31A2, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(ElvenOrnateDoor)] =
        [
            Pair(0x2D69, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x31A4, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x2D67, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x31A6, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(ElvenKiaWoodDoor)] =
        [
            Pair(0x2D6D, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x31AA, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x2D6B, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x31A8, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(ElvenMoonDoor)] =
        [
            Pair(0x2FE4, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x319C, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x2FE2, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x319E, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(CrystalDoor)] = Swinging(0x367B, 0xED, 0xF4),
        [typeof(ShadowDoor)] = Swinging(0x368B, 0xEC, 0x3E7),
        [typeof(GargishCarvedGreenDoor)] = Gargish(0x409B, 0xEA, 0xF1),
        [typeof(GargishBrownDoor)] = Gargish(0x410C, 0xEA, 0xF1),
        [typeof(SunDoor)] = Gargish(0x41C2, 0xEA, 0xF1),
        [typeof(GargishGreyDoor)] = Gargish(0x41CF, 0xEA, 0xF1),
        [typeof(GargishSetDoor)] =
        [
            Pair(0x436E, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x4370, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x4376, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x4378, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(GargishSetDoor2)] =
        [
            Pair(0x4372, DoorFacing.WestCCW, 0xEA, 0xF1),
            Pair(0x4374, DoorFacing.EastCW, 0xEA, 0xF1),
            Pair(0x437A, DoorFacing.SouthCCW, 0xEA, 0xF1),
            Pair(0x437C, DoorFacing.NorthCW, 0xEA, 0xF1)
        ],
        [typeof(RuinedDoor)] = Gargish(0x46DD, 0xEB, 0xF2),
        [typeof(GargishBlueDoor)] = Gargish(0x4D22, 0xEA, 0xF1),
        [typeof(GargishRedDoor)] = Gargish(0x50C8, 0xEA, 0xF1),
        [typeof(GargishRedDoor2)] = Gargish(0x50D0, 0xEA, 0xF1),
        [typeof(GargishPrisonDoor)] = Gargish(0x5142, 0xF0, 0xEF),
        [typeof(JungleDoor)] = Swinging(0x9AD7, 0xED, 0xF4),
        [typeof(ShadowguardDoor)] = Swinging(0x9B3C, 0xED, 0xF4)
    };

    // Reads _graphics, so it must stay below it
    private static readonly Dictionary<int, DoorGraphic> _byItemId = IndexByItemId();

    /// <summary>
    /// Finds the graphics of a door type for a facing. Returns false when the type is not listed or lacks that facing.
    /// </summary>
    public static bool TryGet(Type type, DoorFacing facing, out DoorGraphic graphic)
    {
        var graphics = GetAll(type);
        for (var i = 0; i < graphics.Length; i++)
        {
            if (graphics[i].Facing == facing)
            {
                graphic = graphics[i];
                return true;
            }
        }

        graphic = default;
        return false;
    }

    /// <summary>
    /// The graphics of a door type for a facing, or those of a standard wooden door with that facing if it has none.
    /// </summary>
    public static DoorGraphic GetOrDefault(Type type, DoorFacing facing) =>
        TryGet(type, facing, out var graphic) ||
        TryGet(typeof(DarkWoodDoor), facing, out graphic) ||
        TryGet(typeof(WoodenSlidingDoor), facing, out graphic)
            ? graphic
            : _graphics[typeof(DarkWoodDoor)][0];

    /// <summary>
    /// Finds the graphics that a closed or open graphic belongs to. Returns false when no listed door uses it.
    /// </summary>
    public static bool TryGet(int itemId, out DoorGraphic graphic) => _byItemId.TryGetValue(itemId, out graphic);

    /// <summary>
    /// Every facing a door type has graphics for. A type that is not listed has those of its nearest listed base type.
    /// </summary>
    public static ReadOnlySpan<DoorGraphic> GetAll(Type type)
    {
        for (; type != null; type = type.BaseType)
        {
            if (_graphics.TryGetValue(type, out var graphics))
            {
                return graphics;
            }
        }

        return default;
    }

    private static Dictionary<int, DoorGraphic> IndexByItemId()
    {
        Dictionary<int, DoorGraphic> byItemId = [];

        foreach (var graphics in _graphics.Values)
        {
            for (var i = 0; i < graphics.Length; i++)
            {
                // House door types repeat the graphics of the plain ones
                byItemId.TryAdd(graphics[i].ClosedId, graphics[i]);
                byItemId.TryAdd(graphics[i].OpenedId, graphics[i]);
            }
        }

        return byItemId;
    }

    internal static DoorGraphic Pair(int closedId, DoorFacing facing, int openedSound, int closedSound) =>
        new(closedId, closedId + 1, facing, BaseDoor.GetOffset(facing), openedSound, closedSound);

    /// <summary>
    /// Consecutive closed and open graphics, one pair for each of <paramref name="facings"/> in order.
    /// </summary>
    private static DoorGraphic[] Pairs(
        int firstClosedId, int openedSound, int closedSound, params ReadOnlySpan<DoorFacing> facings
    )
    {
        var graphics = new DoorGraphic[facings.Length];
        for (var i = 0; i < facings.Length; i++)
        {
            graphics[i] = Pair(firstClosedId + 2 * i, facings[i], openedSound, closedSound);
        }

        return graphics;
    }

    /// <summary>
    /// The layout of the original doors: a pair for each swinging facing, in <see cref="DoorFacing"/> order.
    /// </summary>
    private static DoorGraphic[] Swinging(int firstClosedId, int openedSound, int closedSound) =>
        Pairs(
            firstClosedId,
            openedSound,
            closedSound,
            DoorFacing.WestCW,
            DoorFacing.EastCCW,
            DoorFacing.WestCCW,
            DoorFacing.EastCW,
            DoorFacing.SouthCW,
            DoorFacing.NorthCCW,
            DoorFacing.SouthCCW,
            DoorFacing.NorthCW
        );

    private static DoorGraphic[] Sliding(int firstClosedId, int openedSound, int closedSound) =>
        Pairs(
            firstClosedId,
            openedSound,
            closedSound,
            DoorFacing.SouthSW,
            DoorFacing.SouthSE,
            DoorFacing.WestSS,
            DoorFacing.WestSN
        );

    private static DoorGraphic[] Gargish(int firstClosedId, int openedSound, int closedSound) =>
        Pairs(
            firstClosedId,
            openedSound,
            closedSound,
            DoorFacing.WestCCW,
            DoorFacing.EastCW,
            DoorFacing.SouthCCW,
            DoorFacing.NorthCW
        );
}
