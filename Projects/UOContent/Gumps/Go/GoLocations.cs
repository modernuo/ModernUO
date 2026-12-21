using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Server.Collections;
using Server.Items;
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
        GoCategory root = null;

        foreach (var path in ContentPacks.GetFiles(Path.Join("locations", $"{fileName}.json")))
        {
            try
            {
                var packRoot = JsonConfig.Deserialize<GoCategory>(path);
                if (packRoot == null)
                {
                    throw new JsonException($"Failed to deserialize {path}.");
                }

                root = Merge(root, packRoot);
            }
            catch (Exception e)
            {
                logger.Error(e, "Failed to load file {Path}.", path);
            }
        }

        if (root == null)
        {
            logger.Warning("No Go locations for {Map}", map);
            return new LocationTree(map, [], null);
        }

        return BuildTree(root, map);
    }

    /// <summary>Adds the buildings and links the tree; a malformed entry gives an empty menu, not a failing [go.</summary>
    internal static LocationTree BuildTree(GoCategory root, Map map)
    {
        try
        {
            AddBuildings(root, map);
            return new LocationTree(map, [], root);
        }
        catch (Exception e)
        {
            logger.Error(e, "Failed to build Go locations for {Map}.", map);
            return new LocationTree(map, [], null);
        }
    }

    /// <summary>
    /// Folds one pack's menu into another's: categories with the same name merge, and locations append in pack order.
    /// </summary>
    internal static GoCategory Merge(GoCategory into, GoCategory from)
    {
        if (into == null)
        {
            return from;
        }

        if (from.Locations is { Length: > 0 })
        {
            into.Locations = [..into.Locations ?? [], ..from.Locations];
        }

        if (from.Categories is { Length: > 0 })
        {
            var intoCategories = into.Categories ?? [];
            using var categories = PooledRefList<GoCategory>.Create(intoCategories.Length + from.Categories.Length);
            for (var i = 0; i < intoCategories.Length; i++)
            {
                categories.Add(intoCategories[i]);
            }

            for (var i = 0; i < from.Categories.Length; i++)
            {
                var category = from.Categories[i];
                if (category == null)
                {
                    continue;
                }

                var existing = FindCategory(categories.AsSpan(), category.Name);
                if (existing != null)
                {
                    Merge(existing, category);
                }
                else
                {
                    categories.Add(category);
                }
            }

            into.Categories = categories.ToArray();
        }

        return into;
    }

    private static GoCategory FindCategory(ReadOnlySpan<GoCategory> categories, string name)
    {
        for (var i = 0; i < categories.Length; i++)
        {
            var category = categories[i];
            if (category != null && category.Name == name)
            {
                return category;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds the loaded buildings to their area's menu: "Shops", "Guild Halls", and "Banks", "Healers" or "Inns" when
    /// there are several; a lone bank, healer or inn, libraries and other buildings join the area's own list. Uses only loaded regions, so
    /// out-of-era buildings never appear, and replaces a hand-written entry that lies inside one.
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

            var category = area?.Name == null ? root : FindArea(root, area);
            if (!byArea.TryGetValue(category, out var lists))
            {
                byArea[category] = lists = new AreaLists();
            }

            var list = region switch
            {
                ShopRegion { Kind: ShopKind.Inn } => lists.Inns,
                ShopRegion { Kind: ShopKind.Bank } => lists.Banks,
                ShopRegion { Kind: ShopKind.Healer } => lists.Healers,
                ShopRegion { Kind: ShopKind.Library or ShopKind.Theatre } => lists.Buildings,
                ShopRegion => lists.Shops,
                GuildHallRegion => lists.Halls,
                _ => lists.Buildings
            };
            var itemID = region switch
            {
                ShopRegion shop => SignItemID(shop.Kind),
                GuildHallRegion hall => SignItemID(hall.Kind),
                _ => 0
            };
            list.Add(new GoLocation { Name = region.Name, Location = region.GoLocation, ItemID = itemID });
            lists.Regions.Add(region);
        }

        foreach (var (category, lists) in byArea)
        {
            var added = new List<GoCategory>(5);
            AddMenu(added, lists.Banks, "Banks", lists.Buildings, SignItemID(ShopKind.Bank));
            AddMenu(added, lists.Healers, "Healers", lists.Buildings, SignItemID(ShopKind.Healer));
            AddMenu(added, lists.Inns, "Inns", lists.Buildings, SignItemID(ShopKind.Inn));
            AddMenu(added, lists.Shops, "Shops", null, 0);
            AddMenu(added, lists.Halls, "Guild Halls", null, 0);

            category.Categories = [..category.Categories ?? [], ..added];
            category.Locations = [..WithoutBuildings(category.Locations, lists.Regions), ..Sorted(lists.Buildings)];
        }
    }

    // A lone entry joins single when given; otherwise the entries get their own menu. A menu with a sign of its own
    // shows it on the menu's entry, not on every entry inside.
    private static void AddMenu(
        List<GoCategory> menus, List<GoLocation> locations, string name, List<GoLocation> single, int itemID
    )
    {
        if (locations.Count == 1 && single != null)
        {
            single.Add(locations[0]);
        }
        else if (locations.Count > 0)
        {
            if (itemID != 0)
            {
                for (var i = 0; i < locations.Count; i++)
                {
                    locations[i].ItemID = 0;
                }
            }

            menus.Add(new GoCategory { Name = name, Locations = Sorted(locations), Categories = [], ItemID = itemID });
        }
    }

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

    // The north-facing sign shown beside a shop's entry.
    private static int SignItemID(ShopKind kind) =>
        kind switch
        {
            ShopKind.Armorer => Sign(SignType.Armourer),
            ShopKind.Baker => Sign(SignType.Bakery),
            ShopKind.Bank => Sign(SignType.Bank),
            ShopKind.Bard => Sign(SignType.Bard),
            ShopKind.Beekeeper => 0xC43,
            ShopKind.Blacksmith => Sign(SignType.Blacksmith),
            ShopKind.Bowyer => Sign(SignType.Bowyer),
            ShopKind.Butcher => Sign(SignType.Butcher),
            ShopKind.Carpenter => Sign(SignType.Woodworker),
            ShopKind.Cobbler => Sign(SignType.Provisioner),
            ShopKind.Healer => Sign(SignType.Healer),
            ShopKind.Inn => Sign(SignType.Inn),
            ShopKind.Jeweler => Sign(SignType.Jeweler),
            ShopKind.Library => Sign(SignType.Library),
            ShopKind.Mage => Sign(SignType.Mage),
            ShopKind.Painter => Sign(SignType.Painter),
            ShopKind.Provisioner => Sign(SignType.Provisioner),
            ShopKind.Reagent => Sign(SignType.ReagentShop),
            ShopKind.Scribe => Sign(SignType.Library),
            ShopKind.Shipwright => Sign(SignType.Shipwright),
            ShopKind.Stable => Sign(SignType.Stables),
            ShopKind.Tailor => Sign(SignType.Tailor),
            ShopKind.Tanner => Sign(SignType.WoodenSign),
            ShopKind.Tavern => Sign(SignType.Tavern),
            ShopKind.Theatre => Sign(SignType.Theatre),
            ShopKind.Tinker => Sign(SignType.Tinker),
            ShopKind.Weaponsmith => Sign(SignType.Blacksmith),
            _ => 0
        };

    private static int SignItemID(GuildHallKind kind) =>
        kind switch
        {
            GuildHallKind.Armaments => Sign(SignType.ArmamentsGuild),
            GuildHallKind.Bardic => Sign(SignType.BardicGuild),
            GuildHallKind.Blacksmiths => Sign(SignType.BlacksmithsGuild),
            GuildHallKind.Cavalry => Sign(SignType.CavalryGuild),
            GuildHallKind.Fishermen => Sign(SignType.FishermensGuild),
            GuildHallKind.Illusionists => Sign(SignType.IllusionistGuild),
            GuildHallKind.Mages => Sign(SignType.MagesGuild),
            GuildHallKind.Merchants => Sign(SignType.MerchantsGuild),
            GuildHallKind.Miners => Sign(SignType.MinersGuild),
            GuildHallKind.Rangers => Sign(SignType.ArchersGuild),
            GuildHallKind.Rogues => Sign(SignType.RoguesGuild),
            GuildHallKind.Sorcerers => Sign(SignType.SorcerersGuild),
            GuildHallKind.Thieves => Sign(SignType.ThievesGuild),
            GuildHallKind.Tinkers => Sign(SignType.TinkersGuild),
            GuildHallKind.Warriors => Sign(SignType.WarriorsGuild),
            GuildHallKind.Weapons => Sign(SignType.WeaponsGuild),
            _ => 0
        };

    private static int Sign(SignType type) => 0xB95 + 2 * (int)type + (int)SignFacing.North;

    private sealed class AreaLists
    {
        public readonly List<Region> Regions = [];
        public readonly List<GoLocation> Shops = [];
        public readonly List<GoLocation> Halls = [];
        public readonly List<GoLocation> Inns = [];
        public readonly List<GoLocation> Banks = [];
        public readonly List<GoLocation> Healers = [];
        public readonly List<GoLocation> Buildings = [];
    }

    private static GoLocation[] Sorted(List<GoLocation> locations)
    {
        locations.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return locations.ToArray();
    }

    /// <summary>
    /// The menu for an area such as a town, matched by name ignoring case, spaces and apostrophes ("Serpents Hold" is
    /// "Serpent's Hold"), under "Towns" first, then anywhere. Without one, a category is added under "Towns" or the root.
    /// </summary>
    // The menu for the area or its nearest parent with one, so an era's town (New Haven) joins its island's menu.
    private static GoCategory FindArea(GoCategory root, Region area)
    {
        var towns = Array.Find(root.Categories ?? [], c => c.Name == "Towns");
        for (var r = area; r != null; r = r.Parent)
        {
            if (r.Name == null)
            {
                continue;
            }

            var key = Normalize(r.Name);
            var match = (towns != null ? Find(towns, key) : null) ?? Find(root, key);

            // A town's outskirts lie outside the guarded town, so they cannot be its child region; they share its menu.
            if (match == null && key.EndsWith(OutskirtsKey, StringComparison.Ordinal) && key.Length > OutskirtsKey.Length)
            {
                key = key[..^OutskirtsKey.Length];
                match = (towns != null ? Find(towns, key) : null) ?? Find(root, key);
            }
            if (match != null)
            {
                return match;
            }
        }

        var parent = towns ?? root;
        var found = new GoCategory { Name = area.Name, Categories = [], Locations = [] };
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

    private const string OutskirtsKey = "outskirts";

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
