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
/// Lookups match the exact type. Types with no facing, or whose graphics are chosen per door, are not listed.
/// </summary>
public static class DoorGraphics
{
    // The closed graphics of one type must be distinct, or TryGetByClosedId cannot tell its facings apart.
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
        [typeof(BarredMetalDoor2)] = Swinging(0x1FED, 0xEC, 0xF3)
    };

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
    /// Finds the graphics, and so the facing, of a door type from its closed graphic. Returns false when the type is not
    /// listed or never uses that graphic while closed.
    /// </summary>
    public static bool TryGetByClosedId(Type type, int closedId, out DoorGraphic graphic)
    {
        var graphics = GetAll(type);
        for (var i = 0; i < graphics.Length; i++)
        {
            if (graphics[i].ClosedId == closedId)
            {
                graphic = graphics[i];
                return true;
            }
        }

        graphic = default;
        return false;
    }

    /// <summary>
    /// Every facing a door type has graphics for. Empty when the type is not listed.
    /// </summary>
    public static ReadOnlySpan<DoorGraphic> GetAll(Type type) => _graphics.GetValueOrDefault(type);

    internal static DoorGraphic Get(Type type, DoorFacing facing) =>
        TryGet(type, facing, out var graphic)
            ? graphic
            : throw new ArgumentOutOfRangeException(nameof(facing), facing, $"{type.Name} has no graphics for this facing.");

    internal static DoorGraphic Pair(int closedId, DoorFacing facing, int openedSound, int closedSound) =>
        new(closedId, closedId + 1, facing, BaseDoor.GetOffset(facing), openedSound, closedSound);

    /// <summary>
    /// Consecutive closed and open graphics, one pair for each of <paramref name="facings"/> in order.
    /// </summary>
    internal static DoorGraphic[] Pairs(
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
    internal static DoorGraphic[] Swinging(int firstClosedId, int openedSound, int closedSound) =>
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
}
