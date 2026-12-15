using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server.Items;
using Server.Regions;

namespace Server.Commands;

public static class ShowRegionBoundsCommand
{
    public const int SouthEastCorner = 0xF8;
    public const int NorthSouthWall = 0xF9;
    public const int EastWestWall = 0xFA;
    public const int NorthWestCorner = 0xFB;

    // Whole-facet regions would project millions of tiles; only the part near the caller is drawn.
    private const int ProjectionRange = 64;

    private static readonly Dictionary<Mobile, List<RegionBorder>> _projections = [];

    public static void Configure()
    {
        CommandSystem.Register("ShowRegionBounds", AccessLevel.GameMaster, ShowRegionBounds_OnCommand);
    }

    // Region.Find lowercases every region's name, and unnamed regions have none.
    public static Region FindByName(string name, Map map)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var regions = Region.Regions;
        for (var i = 0; i < regions.Count; i++)
        {
            var region = regions[i];
            if (region.Map == map && region.Name.InsensitiveEquals(name))
            {
                return region;
            }
        }

        return null;
    }

    [Usage("ShowRegionBounds [name]")]
    [Description(
        "Toggles a projection of the bounds of the region you stand in, or of the named region on your facet, " +
        "at your Z. Rectangles on other floors are not drawn."
    )]
    private static void ShowRegionBounds_OnCommand(CommandEventArgs e)
    {
        var from = e.Mobile;

        if (RemoveProjection(from) && e.Length == 0)
        {
            from.SendMessage("Region projection removed.");
            return;
        }

        var region = e.Length == 0 ? from.Region : FindByName(e.ArgString, from.Map);
        if (region == null || region.Map != from.Map || region.Area.Length == 0)
        {
            from.SendMessage("No such region on this facet.");
            return;
        }

        var window = new Rectangle2D(
            from.X - ProjectionRange,
            from.Y - ProjectionRange,
            ProjectionRange * 2 + 1,
            ProjectionRange * 2 + 1
        );

        var outline = GetOutline(region.Area, from.Z, window);
        if (outline.Count == 0)
        {
            from.SendMessage($"No part of {Describe(region)} is on your floor within {ProjectionRange} tiles.");
            return;
        }

        var hue = region is BuildingRegion ? 0x35 : 0x3F;
        var borders = new List<RegionBorder>(outline.Count);
        foreach (var (location, itemId) in outline)
        {
            var border = new RegionBorder(itemId) { Hue = hue };
            border.MoveToWorld(new Point3D(location, from.Z), from.Map);
            borders.Add(border);
        }

        _projections[from] = borders;

        from.SendMessage($"Showing {Describe(region)}: {region.GetType().Name}, priority {region.Priority}.");
        for (var parent = region.Parent; parent != null; parent = parent.Parent)
        {
            from.SendMessage($"Inside {Describe(parent)}.");
        }
    }

    private static string Describe(Region region) => region.Name ?? "an unnamed region";

    private static bool RemoveProjection(Mobile from)
    {
        if (!_projections.Remove(from, out var borders))
        {
            return false;
        }

        for (var i = 0; i < borders.Count; i++)
        {
            borders[i].Delete();
        }

        return true;
    }

    /// <summary>
    /// Border pieces around the union of the area's rectangles that contain <paramref name="z"/>, laid out like the
    /// spawner borders: north and west pieces one tile out, south and east pieces on the last row and column.
    /// Only cells inside <paramref name="window"/> are outlined.
    /// </summary>
    public static List<(Point2D Location, int ItemId)> GetOutline(Rectangle3D[] area, int z, Rectangle2D window)
    {
        var pieces = new HashSet<(Point2D, int)>();
        var result = new List<(Point2D Location, int ItemId)>();

        for (var i = 0; i < area.Length; i++)
        {
            var rect = area[i];
            if (z < rect.Start.Z || z >= rect.End.Z)
            {
                continue;
            }

            var x1 = Math.Max(rect.Start.X, window.Start.X);
            var y1 = Math.Max(rect.Start.Y, window.Start.Y);
            var x2 = Math.Min(rect.End.X, window.End.X);
            var y2 = Math.Min(rect.End.Y, window.End.Y);

            for (var y = y1; y < y2; y++)
            {
                for (var x = x1; x < x2; x++)
                {
                    var north = !Contains(area, x, y - 1, z);
                    var south = !Contains(area, x, y + 1, z);
                    var west = !Contains(area, x - 1, y, z);
                    var east = !Contains(area, x + 1, y, z);

                    if (north)
                    {
                        Add(x, y - 1, NorthSouthWall);
                    }

                    if (west)
                    {
                        Add(x - 1, y, EastWestWall);
                    }

                    if (north && west)
                    {
                        Add(x - 1, y - 1, NorthWestCorner);
                    }

                    if (south && east)
                    {
                        Add(x, y, SouthEastCorner);
                    }
                    else if (south)
                    {
                        Add(x, y, NorthSouthWall);
                    }
                    else if (east)
                    {
                        Add(x, y, EastWestWall);
                    }
                }
            }
        }

        return result;

        void Add(int x, int y, int itemId)
        {
            var piece = (new Point2D(x, y), itemId);
            if (pieces.Add(piece))
            {
                result.Add(piece);
            }
        }
    }

    private static bool Contains(Rectangle3D[] area, int x, int y, int z)
    {
        for (var i = 0; i < area.Length; i++)
        {
            var rect = area[i];
            if (x >= rect.Start.X && x < rect.End.X && y >= rect.Start.Y && y < rect.End.Y &&
                z >= rect.Start.Z && z < rect.End.Z)
            {
                return true;
            }
        }

        return false;
    }
}

[SerializationGenerator(0)]
public partial class RegionBorder : ProjectedItem
{
    [Constructible]
    public RegionBorder(int effectItemId) : base(effectItemId) => MinimumVisible = AccessLevel.GameMaster;

    public override string DefaultName => "Region Border";

    public override bool SkipSerialization => true;
}
