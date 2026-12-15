namespace Server.Regions;

/// <summary>
/// A building inside a town. It only identifies the building: every rule is the parent region's, except an explicit
/// <see cref="BaseRegion.NoLogoutDelay"/> (inns).
/// </summary>
public abstract class BuildingRegion : BaseRegion
{
    protected BuildingRegion(string name, Map map, int priority, params Rectangle3D[] area) : base(name, map, priority, area)
    {
    }

    protected BuildingRegion(string name, Map map, Region parent, params Rectangle3D[] area) : base(name, map, parent, area)
    {
    }

    protected BuildingRegion(string name, Map map, Region parent, int priority, params Rectangle3D[] area)
        : base(name, map, parent, priority, area)
    {
    }

    private BaseRegion ParentBase => Parent?.GetRegion<BaseRegion>();

    public override bool YoungProtected => ParentBase?.YoungProtected ?? true;
    public override bool YoungMayEnter => ParentBase?.YoungMayEnter ?? true;
    public override bool MountsAllowed => ParentBase?.MountsAllowed ?? true;
    public override bool DeadMayEnter => ParentBase?.DeadMayEnter ?? true;
    public override bool ResurrectionAllowed => ParentBase?.ResurrectionAllowed ?? true;
    public override bool LogoutAllowed => ParentBase?.LogoutAllowed ?? true;

    // The parent chain gets its own OnEnter calls from Region.OnRegionChange.
    public override void OnEnter(Mobile m)
    {
    }

    public override void OnRegister()
    {
        base.OnRegister();

        // Region resolves its default music before JSON sets the parent; without this, walking into a building
        // sends no-music and the town's track restarts on the way out.
        if (Music == MusicName.Invalid && Parent != null)
        {
            Music = Parent.Music;
        }
    }
}
