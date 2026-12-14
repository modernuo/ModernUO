using ModernUO.Serialization;
using Server.Regions;

namespace Server.Items;

[SerializationGenerator(0, false)]
public partial class Kindling : Item
{
    [Constructible]
    public Kindling(int amount = 1) : base(0xDE1)
    {
        Stackable = true;
        Amount = amount;
    }

    public override double DefaultWeight => 5.0;

    public override void OnDoubleClick(Mobile from)
    {
        if (!VerifyMove(from))
        {
            return;
        }

        if (!from.InRange(GetWorldLocation(), 2))
        {
            from.LocalOverheadMessage(MessageType.Regular, 0x3B2, 1019045); // I can't reach that.
            return;
        }

        var fireLocation = GetFireLocation(from);

        if (fireLocation == Point3D.Zero)
        {
            from.SendLocalizedMessage(501695); // There is not a spot nearby to place your campfire.
        }
        else if (!from.CheckSkill(SkillName.Camping, 0.0, 100.0))
        {
            from.SendLocalizedMessage(501696); // You fail to ignite the campfire.
        }
        else
        {
            Consume();

            if (!Deleted && Parent == null)
            {
                from.PlaceInBackpack(this);
            }

            new Campfire().MoveToWorld(fireLocation, from.Map);
        }
    }

    private Point3D GetFireLocation(Mobile from)
    {
        if (from.Region.IsPartOf<DungeonRegion>())
        {
            return Point3D.Zero;
        }

        if (Parent == null)
        {
            return Location;
        }

        var fireLocation = Point3D.Zero;
        var found = 0;

        PickOffsetLocation(from, 0, -1, ref fireLocation, ref found);
        PickOffsetLocation(from, -1, 0, ref fireLocation, ref found);
        PickOffsetLocation(from, 0, 1, ref fireLocation, ref found);
        PickOffsetLocation(from, 1, 0, ref fireLocation, ref found);

        return fireLocation;
    }

    private static void PickOffsetLocation(Mobile from, int offsetX, int offsetY, ref Point3D picked, ref int found)
    {
        var map = from.Map;

        var x = from.X + offsetX;
        var y = from.Y + offsetY;

        var loc = new Point3D(x, y, from.Z);

        if (!map.CanFit(loc, 1) || !from.InLOS(loc))
        {
            loc = new Point3D(x, y, map.GetAverageZ(x, y));

            if (!map.CanFit(loc, 1) || !from.InLOS(loc))
            {
                return;
            }
        }

        if (Utility.Random(++found) == 0)
        {
            picked = loc;
        }
    }
}
