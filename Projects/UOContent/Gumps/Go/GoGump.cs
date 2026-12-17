using System;
using Server.Network;

using static Server.Gumps.PropsConfig;

namespace Server.Gumps;

public class GoGump : DynamicGump
{
    private const int EntryWidth = 320;
    private const int EntryCount = 10;

    private const int TotalWidth = OffsetSize + EntryWidth + OffsetSize + SetWidth + OffsetSize;

    // Shop signs are drawn in a column of their own; tune these to the sign art.
    private const int IconWidth = 44;
    private const int IconRowHeight = 34;
    private const int IconOffsetX = 0;
    private const int IconOffsetY = 0;

    private const int ParentColor = 0x2E4A7A;

    private const int ArrowTextX = PrevWidth + OffsetSize + TextOffsetX;
    private const int ArrowTextWidth = TotalWidth - PrevWidth - NextWidth - OffsetSize * 4 - TextOffsetX;

    private GoCategory _node;
    private int _page;

    private LocationTree _tree;

    public override bool Singleton => true;

    private GoGump(int page, Mobile from, LocationTree tree, GoCategory node) : base(50, 50)
    {
        if (node == tree.Root)
        {
            tree.LastBranch.Remove(from);
        }
        else
        {
            tree.LastBranch[from] = node;
        }

        _page = page;
        _tree = tree;
        _node = node;
    }

    public static void DisplayTo(Mobile from)
    {
        if (from?.NetState == null)
        {
            return;
        }

        var tree = GoLocations.GetLocations(from.Map);

        if (tree == null)
        {
            return;
        }

        if (!tree.LastBranch.TryGetValue(from, out var branch))
        {
            branch = tree.Root;
        }

        if (branch == null)
        {
            return;
        }

        from.SendGump(new GoGump(0, from, tree, branch));
    }

    // The next facet in Map.Maps order, wrapping; facets run from index 0 to the first null.
    private static Map StepFacet(Map current, int step)
    {
        var maps = Map.Maps;
        var count = 0;
        while (count < maps.Length && maps[count] != null)
        {
            count++;
        }

        var index = current.MapID;
        for (var i = 1; i < count; i++)
        {
            var map = maps[(index + step * i % count + count) % count];

            // A map without its own Go menu would open Felucca's; one whose file failed to load has none.
            if (map != Map.Internal && map != current && GoLocations.GetLocations(map) is { Root: not null } tree && tree.Map == map)
            {
                return map;
            }
        }

        return null;
    }

    // [<] Facet [>] steps through the facets; a submenu adds [Back] Name; [<] 1 / 2 [>] pages a long menu.
    protected override void BuildLayout(ref DynamicGumpBuilder builder)
    {
        var totalEntryCount = _node.Categories.Length + _node.Locations.Length;
        var pageCount = Math.Max(1, (totalEntryCount + EntryCount - 1) / EntryCount);
        var count = Math.Clamp(totalEntryCount - _page * EntryCount, 0, EntryCount);
        var hasBack = _node.Parent != null;
        var hasPages = pageCount > 1;

        builder.AddPage();

        // A page with a sign on it draws every entry tall enough for the signs.
        var rowHeight = HasIcons() ? IconRowHeight : EntryHeight;
        var totalHeight = OffsetSize + (EntryHeight + OffsetSize) * (1 + (hasBack ? 1 : 0) + (hasPages ? 1 : 0)) +
                          (rowHeight + OffsetSize) * count;

        builder.AddBackground(0, 0, BorderSize + TotalWidth + BorderSize, BorderSize + totalHeight + BorderSize, BackGumpID);
        builder.AddImageTiled(BorderSize, BorderSize, TotalWidth, totalHeight, OffsetGumpID);
        var x = BorderSize + OffsetSize;
        var y = BorderSize + OffsetSize;

        var canSwitch = StepFacet(_tree.Map, 1) != null;
        AddArrowRow(ref builder, x, y, canSwitch, Buttons.PreviousFacet, canSwitch, Buttons.NextFacet);
        builder.AddHtml(x + ArrowTextX, y, ArrowTextWidth, EntryHeight, _tree.Map.Name, align: TextAlignment.Center);

        if (hasBack)
        {
            PropsLayout.NextRow(ref x, ref y);
            var titleWidth = TotalWidth - PrevWidth - OffsetSize * 3;

            builder.AddImageTiled(x, y, PrevWidth, EntryHeight, HeaderGumpID);
            builder.AddButton(x + PrevOffsetX, y + PrevOffsetY, PrevButtonID1, PrevButtonID2, (int)Buttons.Back);
            x += PrevWidth + OffsetSize;
            builder.AddImageTiled(x, y, titleWidth, EntryHeight, EntryGumpID);

            // Parent > Name, except directly under the facet, whose name is already on the row above.
            var parent = _node.Parent;
            if (parent.Parent != null)
            {
                builder.AddHtml(
                    x + TextOffsetX, y, titleWidth - TextOffsetX, EntryHeight,
                    $"<BASEFONT COLOR=#{ParentColor:X6}>{parent.Name}</BASEFONT> > {_node.Name}",
                    align: TextAlignment.Center
                );
            }
            else
            {
                builder.AddHtml(x + TextOffsetX, y, titleWidth - TextOffsetX, EntryHeight, _node.Name, align: TextAlignment.Center);
            }
        }

        var previousHeight = EntryHeight;
        for (int i = 0, index = _page * EntryCount; i < EntryCount && index < totalEntryCount; ++i, ++index)
        {
            PropsLayout.NextRow(ref x, ref y, previousHeight);
            previousHeight = rowHeight;

            var buttonId = index + (int)Buttons.FirstEntry;
            if (index < _node.Categories.Length)
            {
                var category = _node.Categories[index];
                AddEntry(ref builder, x, y, rowHeight, category.Name, category.ItemID, buttonId);
            }
            else
            {
                var location = _node.Locations[index - _node.Categories.Length];
                AddEntry(ref builder, x, y, rowHeight, location.Name, location.ItemID, buttonId);
            }
        }

        if (hasPages)
        {
            PropsLayout.NextRow(ref x, ref y, previousHeight);
            AddArrowRow(ref builder, x, y, _page > 0, Buttons.PreviousPage, _page + 1 < pageCount, Buttons.NextPage);
            builder.AddHtml(
                x + ArrowTextX, y, ArrowTextWidth, EntryHeight, $"{_page + 1} / {pageCount}", align: TextAlignment.Center
            );
        }
    }

    // The facet's own menu lists categories, not buildings, so it never draws the sign column.
    private bool HasIcons()
    {
        if (_node.Parent == null)
        {
            return false;
        }

        var categories = _node.Categories;
        var end = Math.Min((_page + 1) * EntryCount, categories.Length + _node.Locations.Length);
        for (var i = _page * EntryCount; i < end; i++)
        {
            var itemID = i < categories.Length ? categories[i].ItemID : _node.Locations[i - categories.Length].ItemID;
            if (itemID != 0)
            {
                return true;
            }
        }

        return false;
    }

    // [Icon] Name [>], or Name [>] on a page without signs.
    private static void AddEntry(ref DynamicGumpBuilder builder, int x, int y, int height, string name, int itemID, int buttonId)
    {
        var nameWidth = EntryWidth;
        var textY = y + (height - EntryHeight) / 2;

        if (height == IconRowHeight)
        {
            builder.AddImageTiled(x, y, IconWidth, height, EntryGumpID);
            if (itemID != 0)
            {
                builder.AddItem(x + IconOffsetX, y + IconOffsetY, itemID);
            }

            x += IconWidth + OffsetSize;
            nameWidth -= IconWidth + OffsetSize;
        }

        builder.AddImageTiled(x, y, nameWidth, height, EntryGumpID);
        builder.AddLabelCropped(x + TextOffsetX, textY, nameWidth - TextOffsetX, EntryHeight, TextHue, name);
        x += nameWidth + OffsetSize;

        builder.AddImageTiled(x, y, SetWidth, height, SetGumpID);
        builder.AddButton(x + SetOffsetX, textY + SetOffsetY, SetButtonID1, SetButtonID2, buttonId);
    }

    // [<] cell [>]; the caller writes the cell's text at ArrowTextX.
    private static void AddArrowRow(
        ref DynamicGumpBuilder builder, int x, int y, bool hasPrevious, Buttons previous, bool hasNext, Buttons next
    )
    {
        builder.AddImageTiled(x, y, PrevWidth, EntryHeight, HeaderGumpID);
        if (hasPrevious)
        {
            builder.AddButton(x + PrevOffsetX, y + PrevOffsetY, PrevButtonID1, PrevButtonID2, (int)previous);
        }

        x += PrevWidth + OffsetSize;
        builder.AddImageTiled(x, y, ArrowTextWidth + TextOffsetX, EntryHeight, EntryGumpID);

        x += ArrowTextWidth + TextOffsetX + OffsetSize;
        builder.AddImageTiled(x, y, NextWidth, EntryHeight, HeaderGumpID);
        if (hasNext)
        {
            builder.AddButton(x + NextOffsetX, y + NextOffsetY, NextButtonID1, NextButtonID2, (int)next);
        }
    }

    private void SwitchFacet(Mobile from, int step)
    {
        var map = StepFacet(_tree.Map, step);
        if (map == null)
        {
            return;
        }

        var tree = GoLocations.GetLocations(map);
        if (!tree.LastBranch.TryGetValue(from, out var branch))
        {
            branch = tree.Root;
        }

        _tree = tree;
        _node = branch;
        _page = 0;
        from.SendGump(this);
    }

    public override void OnResponse(NetState state, in RelayInfo info)
    {
        var from = state.Mobile;

        switch ((Buttons)info.ButtonID)
        {
            case Buttons.Back:
                {
                    if (_node.Parent != null)
                    {
                        _page = 0;
                        _node = _node.Parent;

                        if (_node == _tree.Root)
                        {
                            _tree.LastBranch.Remove(from);
                        }
                        else
                        {
                            _tree.LastBranch[from] = _node;
                        }

                        from.SendGump(this);
                    }

                    break;
                }
            case Buttons.PreviousPage:
                {
                    if (_page > 0)
                    {
                        _page--;
                        from.SendGump(this);
                    }

                    break;
                }
            case Buttons.NextPage:
                {
                    if ((_page + 1) * EntryCount < _node.Categories.Length + _node.Locations.Length)
                    {
                        _page++;
                        from.SendGump(this);
                    }

                    break;
                }
            case Buttons.PreviousFacet:
                {
                    SwitchFacet(from, -1);
                    break;
                }
            case Buttons.NextFacet:
                {
                    SwitchFacet(from, 1);
                    break;
                }
            default:
                {
                    var index = info.ButtonID - (int)Buttons.FirstEntry;

                    if (index < 0)
                    {
                        break;
                    }

                    if (index < _node.Categories.Length)
                    {
                        _page = 0;
                        _node = _node.Categories[index];
                        _tree.LastBranch[from] = _node;
                        from.SendGump(this);
                    }
                    else
                    {
                        index -= _node.Categories.Length;
                        if (index < _node.Locations.Length)
                        {
                            from.MoveToWorld(_node.Locations[index].Location, _tree.Map);
                        }
                    }

                    break;
                }
        }
    }

    private enum Buttons
    {
        Close,
        Back,
        PreviousPage,
        NextPage,
        PreviousFacet,
        NextFacet,
        FirstEntry
    }
}
