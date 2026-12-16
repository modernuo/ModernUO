using System;
using System.Text.Json.Serialization;

namespace Server.Regions;

/// <summary>
/// A shop building inside a town, with the kind of shop it is. Inside one, only that shop's own vendors count.
/// </summary>
public class ShopRegion : BuildingRegion
{
    [JsonConstructor] // Don't include parent, since it is special
    public ShopRegion(string name, Map map, int priority, params Rectangle3D[] area) : base(name, map, priority, area)
    {
    }

    public ShopRegion(string name, Map map, Region parent, params Rectangle3D[] area) : base(name, map, parent, area)
    {
    }

    public ShopRegion(string name, Map map, Region parent, int priority, params Rectangle3D[] area)
        : base(name, map, parent, priority, area)
    {
    }

    public ShopKind Kind { get; set; }

    public static ShopRegion Find(Point3D p, Map map) => Region.Find(p, map)?.GetRegion<ShopRegion>();

    /// <summary>
    /// True when a living mobile whose type is (or derives from) one of <paramref name="types"/> stands inside this shop.
    /// </summary>
    public bool HasMobileOfType(Type[] types)
    {
        // Walks each of the region's sectors once, and keeps mobiles whose Region (current on every move and region
        // change) is this shop, so no rect tests are needed.
        using var mobiles = GetMobilesPooled();
        for (var i = 0; i < mobiles.Count; i++)
        {
            var m = mobiles[i];
            if (!m.Alive)
            {
                continue;
            }

            var type = m.GetType();
            for (var j = 0; j < types.Length; j++)
            {
                if (types[j].IsAssignableFrom(type))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
