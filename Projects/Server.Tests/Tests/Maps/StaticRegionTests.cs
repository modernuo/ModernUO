using System;
using System.Collections.Generic;
using Xunit;

namespace Server.Tests.Maps;

public class StaticRegionTests
{
    private static StaticTile Tile(ushort id, int x, int y, sbyte z = 0) => new(id, (byte)x, (byte)y, z, 0);

    [Fact]
    public void StaticRegion_SortsByCellAndKeepsFileOrderInACell()
    {
        var builder = new StaticRegion.Builder(3, 0);
        builder.Add([Tile(1, 3, 4), Tile(2, 0, 0), Tile(3, 3, 4), Tile(4, 7, 7), Tile(5, 11, 12)]);
        builder.Add(default);
        builder.Add([Tile(6, 2, 2)]);
        var region = builder.Build();

        // (11, 12) is cell (3, 4): coordinates are taken within the block
        Assert.Equal(new ushort[] { 1, 3, 5 }, Ids(region, 0, 3, 4));
        Assert.Equal(new ushort[] { 2 }, Ids(region, 0, 0, 0));
        Assert.Equal(new ushort[] { 4 }, Ids(region, 0, 7, 7));
        Assert.Empty(Ids(region, 0, 1, 1));
        Assert.Equal(5, region.GetBlock(0).Length);

        for (var c = 0; c < 64; c++)
        {
            Assert.Empty(Ids(region, 1, c >> 3, c & 7));
        }

        Assert.Equal(new ushort[] { 6 }, Ids(region, 2, 2, 2));
        Assert.Empty(region.GetBlock(1).ToArray());
    }

    [Fact]
    public void StaticRegion_BlockOverByteRangeUsesWideTable()
    {
        // 300 statics in cell (5, 6) and one each before and after it: the cell table no longer fits bytes.
        var statics = new List<StaticTile> { Tile(1, 0, 0) };
        for (var i = 0; i < 300; i++)
        {
            statics.Add(Tile((ushort)(100 + i), 5, 6));
        }

        statics.Add(Tile(2, 7, 7));

        var builder = new StaticRegion.Builder(2, 0);
        builder.Add([Tile(9, 1, 1)]);
        builder.Add(statics.ToArray());
        var region = builder.Build();

        var cell = Ids(region, 1, 5, 6);
        Assert.Equal(300, cell.Length);
        for (var i = 0; i < 300; i++)
        {
            Assert.Equal(100 + i, cell[i]);
        }

        Assert.Equal(new ushort[] { 1 }, Ids(region, 1, 0, 0));
        Assert.Equal(new ushort[] { 2 }, Ids(region, 1, 7, 7));
        Assert.Equal(new ushort[] { 9 }, Ids(region, 0, 1, 1));
    }

    [Fact]
    public void StaticRegion_EmptyCoversAWholeRegion()
    {
        var last = MapSource.RegionBlocks * MapSource.RegionBlocks - 1;
        StaticRegion.Empty.GetCell(last, 7, 7, out var start, out var end);
        Assert.Equal(start, end);
        Assert.Equal(0, StaticRegion.Empty.GetBlock(last).Length);

        var none = new StaticRegion.Builder(4, 0).Build();
        none.GetCell(3, 7, 7, out start, out end);
        Assert.Equal(start, end);
    }

    private static ushort[] Ids(StaticRegion region, int block, int cx, int cy)
    {
        var tiles = region.GetCell(block, cx, cy, out var start, out var end);
        return Array.ConvertAll(tiles[start..end], t => t.m_ID);
    }
}
