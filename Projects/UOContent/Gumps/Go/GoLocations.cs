using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Json;
using Server.Logging;
using Server.Regions;
using Server.Text;

namespace Server.Gumps;

public static class GoLocations
{
    private static readonly ILogger logger = LogFactory.GetLogger(typeof(GoLocations));

    private static LocationTree _felucca;
    private static LocationTree _trammel;
    private static LocationTree _ilshenar;
    private static LocationTree _malas;
    private static LocationTree _tokuno;
    private static LocationTree _terMur;

    public static LocationTree GetLocations(Map map)
    {
        if (map == Map.Ilshenar)
        {
            return _ilshenar ??= LoadLocations("ilshenar", Map.Ilshenar);
        }

        if (map == Map.TerMur)
        {
            return _terMur ??= LoadLocations("termur", Map.TerMur);
        }

        if (map == Map.Trammel)
        {
            return _trammel ??= LoadLocations("trammel", Map.Trammel);
        }

        if (map == Map.Malas)
        {
            return _malas ??= LoadLocations("malas", Map.Malas);
        }

        if (map == Map.Tokuno)
        {
            return _tokuno ??= LoadLocations("tokuno", Map.Tokuno);
        }

        return _felucca ??= LoadLocations("felucca", Map.Felucca);
    }

    private static LocationTree LoadLocations(string fileName, Map map)
    {
        var lastBranch = new Dictionary<Mobile, GoCategory>();

        var path = Path.Combine($"Data/Locations/{fileName}.json");

        try
        {
            var root = JsonConfig.Deserialize<GoCategory>(path);
            if (root == null)
            {
                throw new JsonException($"Failed to deserialize {path}.");
            }

            AddBuildings(root, map);
            return new LocationTree(map, lastBranch, root);
        }
        catch (Exception e)
        {
            logger.Error(e, "Failed to load file {Path}.", path);
            return new LocationTree(map, [], null);
        }
    }

    /// <summary>
    /// Lists the loaded shops, guild halls and named buildings under the area that holds them: shops in a "Shops" menu,
    /// guild halls in a "Guild Halls" menu, buildings and libraries in the area's own list. An area's inn or bank goes in
    /// its own list too, or, when it has several, in an "Inns" or "Banks" menu. Built from the regions actually loaded,
    /// so out-of-era shops never appear, and an area's hand-written entry inside a loaded building gives way to it.
    /// </summary>
    internal static void AddBuildings(GoCategory root, Map map)
    {
        var byArea = new Dictionary<GoCategory, AreaLists>();

        foreach (var region in Region.Regions)
        {
            if (region.Map != map || region is not BuildingRegion || region.Name == null || region.GoLocation == Point3D.Zero)
            {
                continue;
            }

            var area = region.Parent;
            while (area is BuildingRegion)
            {
                area = area.Parent;
            }

            var category = area?.Name == null ? root : FindArea(root, area.Name);
            if (!byArea.TryGetValue(category, out var lists))
            {
                byArea[category] = lists = new AreaLists();
            }

            var list = region switch
            {
                ShopRegion { Kind: ShopKind.Inn } => lists.Inns,
                ShopRegion { Kind: ShopKind.Bank } => lists.Banks,
                ShopRegion { Kind: ShopKind.Library } => lists.Buildings,
                ShopRegion => lists.Shops,
                GuildHallRegion => lists.Halls,
                _ => lists.Buildings
            };
            list.Add(new GoLocation { Name = region.Name, Location = region.GoLocation });
            lists.Regions.Add(region);
        }

        foreach (var (category, lists) in byArea)
        {
            var added = new List<GoCategory>(4);
            AddMenu(added, lists.Banks, "Banks", lists.Buildings);
            AddMenu(added, lists.Inns, "Inns", lists.Buildings);
            AddMenu(added, lists.Shops, "Shops", null);
            AddMenu(added, lists.Halls, "Guild Halls", null);

            category.Categories = [..category.Categories ?? [], ..added];
            category.Locations = [..WithoutBuildings(category.Locations, lists.Regions), ..Sorted(lists.Buildings)];
        }
    }

    // A lone entry goes in the area's own list when one is given; otherwise the entries get their own menu.
    private static void AddMenu(List<GoCategory> menus, List<GoLocation> locations, string name, List<GoLocation> single)
    {
        if (locations.Count == 1 && single != null)
        {
            single.Add(locations[0]);
        }
        else if (locations.Count > 0)
        {
            menus.Add(new GoCategory { Name = name, Locations = Sorted(locations), Categories = [] });
        }
    }

    // A hand-written entry for a building that is loaded is dropped: the building's own entry replaces it.
    private static List<GoLocation> WithoutBuildings(GoLocation[] locations, List<Region> buildings)
    {
        var kept = new List<GoLocation>(locations?.Length ?? 0);
        foreach (var location in locations ?? [])
        {
            if (!buildings.Exists(b => b.Contains(location.Location)))
            {
                kept.Add(location);
            }
        }

        return kept;
    }

    private sealed class AreaLists
    {
        public readonly List<Region> Regions = [];
        public readonly List<GoLocation> Shops = [];
        public readonly List<GoLocation> Halls = [];
        public readonly List<GoLocation> Inns = [];
        public readonly List<GoLocation> Banks = [];
        public readonly List<GoLocation> Buildings = [];
    }

    private static GoLocation[] Sorted(List<GoLocation> locations)
    {
        locations.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return locations.ToArray();
    }

    /// <summary>
    /// The menu for an area such as a town: a category with its name (ignoring case, spaces and apostrophes, since the
    /// menus spell "Serpents Hold" where the region is "Serpent's Hold"), looked up under "Towns" first, then anywhere.
    /// Without one, a new category is added under "Towns", or the root when the facet has no towns menu.
    /// </summary>
    private static GoCategory FindArea(GoCategory root, string name)
    {
        var key = Normalize(name);
        var towns = Array.Find(root.Categories ?? [], c => c.Name == "Towns");
        var found = (towns != null ? Find(towns, key) : null) ?? Find(root, key);
        if (found != null)
        {
            return found;
        }

        var parent = towns ?? root;
        found = new GoCategory { Name = name, Categories = [], Locations = [] };
        parent.Categories = [..parent.Categories ?? [], found];
        return found;
    }

    private static GoCategory Find(GoCategory node, string key)
    {
        var categories = node.Categories ?? [];
        for (var i = 0; i < categories.Length; i++)
        {
            if (Normalize(categories[i].Name) == key)
            {
                return categories[i];
            }
        }

        for (var i = 0; i < categories.Length; i++)
        {
            var found = Find(categories[i], key);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static string Normalize(string name)
    {
        using var builder = ValueStringBuilder.Create(name.Length);
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
