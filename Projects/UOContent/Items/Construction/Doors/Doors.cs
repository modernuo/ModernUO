using ModernUO.Serialization;

namespace Server.Items;

public enum DoorFacing
{
    WestCW,
    EastCCW,
    WestCCW,
    EastCW,
    SouthCW,
    NorthCCW,
    SouthCCW,
    NorthCW,

    // Sliding Doors
    SouthSW,
    SouthSE,
    WestSS,
    WestSN
}

[SerializationGenerator(0, false)]
public partial class IronGateShort : BaseDoor
{
    [Constructible]
    public IronGateShort(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class IronGate : BaseDoor
{
    [Constructible]
    public IronGate(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class LightWoodGate : BaseDoor
{
    [Constructible]
    public LightWoodGate(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class DarkWoodGate : BaseDoor
{
    [Constructible]
    public DarkWoodGate(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class MetalDoor : BaseDoor
{
    [Constructible]
    public MetalDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class BarredMetalDoor : BaseDoor
{
    [Constructible]
    public BarredMetalDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class BarredMetalDoor2 : BaseDoor
{
    [Constructible]
    public BarredMetalDoor2(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class RattanDoor : BaseDoor
{
    [Constructible]
    public RattanDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class DarkWoodDoor : BaseDoor
{
    [Constructible]
    public DarkWoodDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class MediumWoodDoor : BaseDoor
{
    [Constructible]
    public MediumWoodDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class MetalDoor2 : BaseDoor
{
    [Constructible]
    public MetalDoor2(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class LightWoodDoor : BaseDoor
{
    [Constructible]
    public LightWoodDoor(DoorFacing facing) : base(facing)
    {
    }
}

[SerializationGenerator(0, false)]
public partial class StrongWoodDoor : BaseDoor
{
    [Constructible]
    public StrongWoodDoor(DoorFacing facing) : base(facing)
    {
    }
}
