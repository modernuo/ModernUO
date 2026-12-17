using System.Text.Json.Serialization;

namespace Server.Regions;

/// <summary>
/// A guild hall inside a town. Not a shop: for a repair deed, vendors inside it count under the town's rules, as
/// vendors in the street do.
/// </summary>
public class GuildHallRegion : BuildingRegion
{
    [JsonConstructor] // Don't include parent, since it is special
    public GuildHallRegion(string name, Map map, int priority, params Rectangle3D[] area) : base(name, map, priority, area)
    {
    }

    public GuildHallRegion(string name, Map map, Region parent, params Rectangle3D[] area) : base(name, map, parent, area)
    {
    }

    public GuildHallRegion(string name, Map map, Region parent, int priority, params Rectangle3D[] area)
        : base(name, map, parent, priority, area)
    {
    }

    public GuildHallKind Kind { get; set; }
}
