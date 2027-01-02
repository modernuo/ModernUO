using Server.Engines.Pathing.Cache;
using Server.Tests.Terrain;
using Xunit;

namespace Server.Tests.Pathfinding;

[Collection("Sequential Pathfinding Tests")]
public class SeasonalBlockingTests
{
    private const int X = 1203;
    private const int Y = 1205;

    [Theory]
    [InlineData(4, X, 0x0CE9, 0x0ED7)]    // sapling: a gravestone in desolation
    [InlineData(4, 6150, 0x0CE9, 0x0CE9)] // not in the far east
    [InlineData(2, X, 0x0C9E, 0x0D3F)]    // o'hii tree: brambles in fall
    [InlineData(3, X, 0x0CE9, 0x0CE9)]    // the EA client has no winter swap
    [InlineData(1, X, 0x0C9E, 0x0C9E)]
    public void StaticsBlockByTheGraphicTheSeasonShows(int season, int x, int onMap, int expected)
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.ClearStatics(x, Y);
        TestTerrain.AddStatic(x, Y, (ushort)onMap, 0);
        using var _ = new SeasonScope(Map.Felucca, season);

        var tiles = Map.Felucca.Tiles;
        Assert.Equal(expected, Only(tiles.GetStaticTiles(x, Y)));
        Assert.Equal(expected, Only(tiles.GetStaticAndMultiTiles(x, Y)));

        var count = 0;
        foreach (var tile in tiles.GetMapStaticTiles(x, Y))
        {
            Assert.Equal(onMap, tile.ID);
            count++;
        }

        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(1, 0x0CE9, false, true)] // a sapling does not block, the gravestone does
    [InlineData(4, 0x0CE9, true, false)]
    [InlineData(1, 0x0C99, true, false)] // a small palm blocks, the wood does not
    [InlineData(4, 0x0C99, false, true)]
    public void SeasonDecidesWhatBlocks(int season, int onMap, bool blocks, bool canFit)
    {
        using var terrain = TestTerrain.Scope();
        using var _ = new SeasonScope(Map.Felucca, season);
        TestTerrain.ClearStatics(X, Y);
        TestTerrain.AddStatic(X, Y, (ushort)onMap, 0);

        // The synthetic tiledata has none of the vegetation's flags
        var ids = new[] { 0x0CE9, 0x0ED7, 0x0C99, 0x1B8D };
        var old = System.Array.ConvertAll(ids, id => TileData.ItemTable[id]);
        try
        {
            for (var i = 0; i < ids.Length; i++)
            {
                TileData.ItemTable[ids[i]].Flags = i is 1 or 2 ? TileFlag.Impassable : TileFlag.None;
                TileData.ItemTable[ids[i]].Height = 5;
            }

            Map.Felucca.GetAverageZ(X, Y, out var _, out var z, out var _);
            TestTerrain.ClearStatics(X, Y);
            TestTerrain.AddStatic(X, Y, (ushort)onMap, (sbyte)z);

            Assert.Equal(canFit, Map.Felucca.CanFit(X, Y, z, 16, checkMobiles: false));
            Assert.Equal(blocks, !canFit);
        }
        finally
        {
            for (var i = 0; i < ids.Length; i++)
            {
                TileData.ItemTable[ids[i]] = old[i];
            }
        }
    }

    [Fact]
    public void SeasonIsPartOfTheCacheFingerprintWhereItChangesStatics()
    {
        var map = Map.Felucca;
        ulong summer, winter, fall, desolation;
        using (new SeasonScope(map, 1)) { summer = StepCacheFile.ComputeFingerprint(0); }
        using (new SeasonScope(map, 3)) { winter = StepCacheFile.ComputeFingerprint(0); }
        using (new SeasonScope(map, 2)) { fall = StepCacheFile.ComputeFingerprint(0); }
        using (new SeasonScope(map, 4)) { desolation = StepCacheFile.ComputeFingerprint(0); }

        Assert.Equal(summer, winter);
        Assert.NotEqual(summer, fall);
        Assert.NotEqual(fall, desolation);
    }

    private static int Only(Map.StaticTileEnumerable tiles)
    {
        var id = -1;
        foreach (var tile in tiles)
        {
            Assert.Equal(-1, id);
            id = tile.ID;
        }

        return id;
    }

    private readonly ref struct SeasonScope
    {
        private readonly Map _map;
        private readonly int _season;

        public SeasonScope(Map map, int season)
        {
            _map = map;
            _season = map.Season;
            map.Season = season;
        }

        public void Dispose() => _map.Season = _season;
    }
}
