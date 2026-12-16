using System;
using Server.Network;

using static Server.Gumps.PropsConfig;

namespace Server.Gumps;

public class GoGump : DynamicGump
{
    private const int EntryWidth = 180;
    private const int EntryCount = 6;

    private const int TotalWidth = OffsetSize + EntryWidth + OffsetSize + SetWidth + OffsetSize;

    // [<] text [>] rows: the text sits between the two arrow cells.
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

    // The facet before or after this one in Map.Maps order, wrapping round; facets run from index 0 to the first null.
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

        builder.AddPropsFrame(TotalWidth, 1 + (hasBack ? 1 : 0) + count + (hasPages ? 1 : 0), out var x, out var y);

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
            builder.AddHtml(x + TextOffsetX, y, titleWidth - TextOffsetX, EntryHeight, _node.Name, align: TextAlignment.Center);
        }

        for (int i = 0, index = _page * EntryCount; i < EntryCount && index < totalEntryCount; ++i, ++index)
        {
            PropsLayout.NextRow(ref x, ref y);

            var name = index >= _node.Categories.Length
                ? _node.Locations[index - _node.Categories.Length].Name
                : _node.Categories[index].Name;

            builder.AddPropsEntryButton(ref x, ref y, EntryWidth, name, true, index + (int)Buttons.FirstEntry);
        }

        if (hasPages)
        {
            PropsLayout.NextRow(ref x, ref y);
            AddArrowRow(ref builder, x, y, _page > 0, Buttons.PreviousPage, _page + 1 < pageCount, Buttons.NextPage);
            builder.AddHtml(
                x + ArrowTextX, y, ArrowTextWidth, EntryHeight, $"{_page + 1} / {pageCount}", align: TextAlignment.Center
            );
        }
    }

    // The arrows and the text cell between them; the caller writes the text at ArrowTextX.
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
