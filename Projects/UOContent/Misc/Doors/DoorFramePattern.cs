using System;

namespace Server.Items;

/// <summary>
/// An opening between two exact wall tiles that always holds the same door on the stock maps. <see cref="From"/> is the
/// west or north wall, <see cref="To"/> the east or south one. With a <see cref="SecondFacing"/> it is a double door.
/// </summary>
public sealed record DoorFramePattern(
    bool EastWest, int From, int To, Type Type, DoorFacing Facing, DoorFacing? SecondFacing = null
)
{
    /// <summary>
    /// Only patterns that hold on every stock map: a new row changes the door in every such opening in the scan areas.
    /// </summary>
    public static readonly DoorFramePattern[] All =
    [
        // Wood and stone walls
        new(true, 0x000E, 0x000E, typeof(StrongWoodDoor), DoorFacing.WestCW, DoorFacing.EastCCW),
        new(false, 0x000F, 0x000F, typeof(StrongWoodDoor), DoorFacing.NorthCCW, DoorFacing.SouthCW),
        new(true, 0x0081, 0x0081, typeof(StrongWoodDoor), DoorFacing.WestCW),
        new(true, 0x0081, 0x0081, typeof(StrongWoodDoor), DoorFacing.WestCW, DoorFacing.EastCCW),
        new(false, 0x0082, 0x0082, typeof(StrongWoodDoor), DoorFacing.NorthCCW, DoorFacing.SouthCW),
        new(true, 0x00BF, 0x00BF, typeof(LightWoodGate), DoorFacing.WestCW, DoorFacing.EastCCW),
        new(true, 0x03C0, 0x03C0, typeof(DarkWoodGate), DoorFacing.WestCCW, DoorFacing.EastCW),

        // Marble walls
        new(true, 0x00F9, 0x00F9, typeof(MetalDoor), DoorFacing.WestCW, DoorFacing.EastCCW),

        // Rattan walls
        new(true, 0x01A6, 0x01A6, typeof(RattanDoor), DoorFacing.WestCW),
        new(true, 0x01A6, 0x01A6, typeof(RattanDoor), DoorFacing.WestCW, DoorFacing.EastCCW),
        new(false, 0x01A9, 0x01A9, typeof(RattanDoor), DoorFacing.SouthCW),

        // Dungeon stone walls
        new(true, 0x01D0, 0x01D0, typeof(BarredMetalDoor), DoorFacing.WestCW),
        new(false, 0x01D0, 0x01CF, typeof(MetalDoor), DoorFacing.NorthCCW, DoorFacing.SouthCW),
        new(false, 0x01D1, 0x01D1, typeof(BarredMetalDoor), DoorFacing.NorthCW),
        new(false, 0x01D1, 0x01D1, typeof(StrongWoodDoor), DoorFacing.NorthCW, DoorFacing.SouthCCW),

        // Fences
        new(true, 0x0836, 0x0835, typeof(LightWoodGate), DoorFacing.WestCW, DoorFacing.EastCCW),
        new(false, 0x0837, 0x0835, typeof(LightWoodGate), DoorFacing.SouthCW),
        new(false, 0x0837, 0x0837, typeof(LightWoodGate), DoorFacing.NorthCW),
        new(true, 0x0860, 0x0860, typeof(DarkWoodGate), DoorFacing.WestCW, DoorFacing.EastCCW)
    ];

    /// <summary>Tiles from one wall to the other.</summary>
    public int Width => SecondFacing == null ? 2 : 3;
}
