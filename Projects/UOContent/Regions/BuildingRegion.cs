using System.Text.Json.Serialization;

namespace Server.Regions;

/// <summary>
/// A building inside a town. It only identifies the building: every rule is the parent region's, except an explicit
/// <see cref="BaseRegion.NoLogoutDelay"/> (inns).
/// </summary>
public class BuildingRegion : BaseRegion
{
    [JsonConstructor] // Don't include parent, since it is special
    public BuildingRegion(string name, Map map, int priority, params Rectangle3D[] area) : base(name, map, priority, area)
    {
    }

    public BuildingRegion(string name, Map map, Region parent, params Rectangle3D[] area) : base(name, map, parent, area)
    {
    }

    public BuildingRegion(string name, Map map, Region parent, int priority, params Rectangle3D[] area)
        : base(name, map, parent, priority, area)
    {
    }
}
