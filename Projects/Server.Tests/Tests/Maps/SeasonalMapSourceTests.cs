using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Xunit;

namespace Server.Tests.Maps;

[Collection("Sequential Server Tests")]
public class SeasonalMapSourceTests : IDisposable
{
    private const int FileIndex = 91;
    private const int Blocks = 2;

    private readonly string _directory = Directory.CreateTempSubdirectory("modernuo-season-").FullName;
    private readonly string _files = $"test:{Guid.NewGuid()}";

    public SeasonalMapSourceTests()
    {
        // Out of cell order, and with graphics that two others become (0x1B8D) or that no season changes (0x0001)
        StaticTile[] statics =
        [
            new(0x0CE9, 5, 3, 0, 0), new(0x0C99, 1, 2, 4, 7), new(0x1B8D, 1, 2, 9, 0), new(0x0001, 1, 2, 11, 0),
            new(0x0C9E, 0, 0, -3, 0), new(0x0CBA, 5, 3, 2, 0)
        ];

        var index = new int[Blocks * Blocks * 3];
        Array.Fill(index, -1);
        index[0] = 0;
        index[1] = statics.Length * 7;

        File.WriteAllBytes(Path.Combine(_directory, $"statics{FileIndex}.mul"), MemoryMarshal.AsBytes(statics.AsSpan()).ToArray());
        File.WriteAllBytes(Path.Combine(_directory, $"staidx{FileIndex}.mul"), MemoryMarshal.AsBytes(index.AsSpan()).ToArray());
        ServerConfiguration.DataDirectories.Add(_directory);
    }

    public void Dispose() => ServerConfiguration.DataDirectories.Remove(_directory);

    private static MapSource Open() => MulMapSource.Open(FileIndex, Blocks, Blocks);

    private static int[] Ids(MapSource source, int x, int y)
    {
        var tiles = source.GetStatics(x, y, out var start, out var end);
        return Array.ConvertAll(tiles[start..end], t => t.ID);
    }

    private static void AssertSeason(MapSource source, int sapling, int grass, int palm, int ohii)
    {
        Assert.Equal([sapling, grass], Ids(source, 5, 3));
        Assert.Equal([palm, 0x1B8D, 0x0001], Ids(source, 1, 2));
        Assert.Equal([ohii], Ids(source, 0, 0));
    }

    [Fact]
    public void EverySeasonChangeStartsFromTheFile()
    {
        var source = MapSource.Acquire(_files, 1, Open);
        AssertSeason(source, 0x0CE9, 0x0CBA, 0x0C99, 0x0C9E);

        for (var i = 0; i < 2; i++)
        {
            source = MapSource.ChangeSeason(source, _files, 4, Open);
            AssertSeason(source, 0x0ED7, 0x1B8D, 0x1B8D, 0x1182);
            source = MapSource.ChangeSeason(source, _files, 2, Open);
            AssertSeason(source, 0x0D3F, 0x0CBA, 0x0C99, 0x0D3F);
            source = MapSource.ChangeSeason(source, _files, 1, Open);
            AssertSeason(source, 0x0CE9, 0x0CBA, 0x0C99, 0x0C9E);
        }

        // Changed twice before anything read it
        source = MapSource.ChangeSeason(source, _files, 4, Open);
        source = MapSource.ChangeSeason(source, _files, 2, Open);
        AssertSeason(source, 0x0D3F, 0x0CBA, 0x0C99, 0x0D3F);
    }

    [Fact]
    public void ASeasonChangeRefillsTheSameArrays()
    {
        var source = MapSource.Acquire(_files, 1, Open);
        var before = source.GetStatics(5, 3, out _, out _);
        var bytes = source.LoadedStaticBytes;

        var changed = MapSource.ChangeSeason(source, _files, 4, Open);

        Assert.Same(source, changed);
        Assert.Same(before, changed.GetStatics(5, 3, out _, out _));
        Assert.Equal(bytes, changed.LoadedStaticBytes);
    }

    [Fact]
    public void MapsOnTheSameFilesKeepTheirOwnSeason()
    {
        var first = MapSource.Acquire(_files, 1, Open);
        var second = MapSource.Acquire(_files, 3, Open); // winter blocks like summer
        Assert.Same(first, second);

        second = MapSource.ChangeSeason(second, _files, 4, Open);
        AssertSeason(first, 0x0CE9, 0x0CBA, 0x0C99, 0x0C9E);
        AssertSeason(second, 0x0ED7, 0x1B8D, 0x1B8D, 0x1182);

        first = MapSource.ChangeSeason(first, _files, 4, Open);
        Assert.Same(second, first);
    }

    [Fact]
    public void BlockStaticsAreTheFiles()
    {
        var source = MapSource.Acquire(_files, 4, Open);
        AssertSeason(source, 0x0ED7, 0x1B8D, 0x1B8D, 0x1182);

        Assert.Equal(0x0CE9, source.GetBlockStatics(0, 0)[0].ID);
        Assert.Equal(6, source.GetBlockStatics(0, 0).Length);
    }

    [Fact]
    public void AMapGivesTheFilesStaticsOfEachTile()
    {
        var map = new Map(0x70, 0x70, FileIndex, Blocks * 8, Blocks * 8, 4, "Files", MapRules.FeluccaRules);
        try
        {
            Assert.Equal([0x0CE9, 0x0CBA], MapIds(map, 5, 3));
            Assert.Equal([0x0C99, 0x1B8D, 0x0001], MapIds(map, 1, 2));
            Assert.Equal([0x0C9E], MapIds(map, 0, 0));
            Assert.Empty(MapIds(map, 2, 2));
            Assert.Empty(MapIds(map, 9, 9));
            Assert.Empty(MapIds(map, -1, 3));
        }
        finally
        {
            map.Tiles.Dispose();
        }
    }

    private static List<int> MapIds(Map map, int x, int y)
    {
        var ids = new List<int>();
        foreach (var tile in new Map.MapStaticTileEnumerable(map, new Point2D(x, y), includeMultis: false))
        {
            ids.Add(tile.ID);
        }

        Assert.Equal(ids, Array.ConvertAll(map.Tiles.GetMapStaticTiles(x, y), t => t.ID));
        return ids;
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("4.0.11.2", true)]
    [InlineData("7.0.103.0", true)]
    [InlineData("7.0.114.0", false)]
    [InlineData("7.0.118.46", false)]
    public void FallLeavesChangeOnlyBefore70114(string version, bool swapped)
    {
        var fall = SeasonalStatics.Fall(version == null ? null : new ClientVersion(version));

        Assert.Equal(swapped ? 0x0CCF : 0x0CCE, SeasonalStatics.Shown(fall, 0x0CCE, 2, 0, 0));
        Assert.Equal(swapped ? 0x1B22 : 0x0C84, SeasonalStatics.Shown(fall, 0x0C84, 2, 0, 0));
        Assert.Equal(0x0D3F, SeasonalStatics.Shown(fall, 0x0CE9, 2, 0, 0));
        Assert.Equal(swapped ? 27 : 16, Changed(fall));
    }

    private static int Changed(ushort[] shown)
    {
        var count = 0;
        for (var i = 0; i < shown.Length; i++)
        {
            if (shown[i] != i)
            {
                count++;
            }
        }

        return count;
    }

    private sealed class Options : IDisposable
    {
        public Options(string version, bool newArt = false, bool classicUOWinter = false) =>
            SeasonalStatics.Use(version == null ? null : new ClientVersion(version), newArt, classicUOWinter);

        public void Dispose() => SeasonalStatics.Use(UOClient.ServerClientVersion, false, false);
    }

    private static int At(int id, int season, int x = 3200, int y = 100) =>
        SeasonalStatics.Shown(SeasonalStatics.GetSwaps(season, x), (ushort)id, season, x, y);

    [Theory]
    [InlineData(0, 38)]
    [InlineData(1, 0)]
    [InlineData(2, 37)]
    [InlineData(3, 122)]
    [InlineData(4, 72)]
    [InlineData(5, 86)]
    public void NewArtHasItsOwnLists(int season, int swaps)
    {
        using var _ = new Options("7.0.118.46", newArt: true);
        Assert.Equal(swaps, SeasonalStatics.GetSwaps(season, 0) is { } shown ? Changed(shown) : 0);
    }

    [Fact]
    public void NewArtLeavesSomeAreas()
    {
        using var _ = new Options("7.0.118.46", newArt: true);
        Assert.Equal(0xA674, At(0x0C99, 3));
        Assert.Equal(0xA674, At(0x0C99, 3, 3459, 1020));
        Assert.Equal(0x0C99, At(0x0C99, 3, 3460, 1020));
        Assert.Equal(0x0C99, At(0x0C99, 3, 3840, 1440));
        Assert.Equal(0xA674, At(0x0C99, 3, 3841, 1440));
        Assert.Equal(0x0CE9, At(0x0CE9, 4, 3460, 1020));
        Assert.Equal(0x0ED7, At(0x0CE9, 5, 3460, 1020)); // not the burnt season
    }

    [Theory]
    [InlineData(null, 0x0CCD, 0x0ED7)]
    [InlineData("7.0.103.0", 0x0CCD, 0x0ED7)] // as desolation
    [InlineData("7.0.114.0", 0xA70B, 0x0ED7)]
    public void BurntNeedsClient70114(string version, int tree, int sapling)
    {
        using var _ = new Options(version);
        Assert.Equal(tree, At(0x0CCD, SeasonalStatics.Burnt));
        Assert.Equal(sapling, At(0x0CE9, SeasonalStatics.Burnt));
    }

    [Fact]
    public void OlderClientsGetDesolationForBurnt()
    {
        Assert.Equal(4, SeasonalStatics.ForClient(5, new ClientVersion("7.0.103.0")));
        Assert.Equal(5, SeasonalStatics.ForClient(5, new ClientVersion("7.0.114.0")));
        Assert.Equal(3, SeasonalStatics.ForClient(3, new ClientVersion("7.0.103.0")));
    }

    [Fact]
    public void ClassicUOWinterLeavesWhatItWalksByTheMap()
    {
        Assert.False(SeasonalStatics.ChangesStatics(3));
        Assert.False(SeasonalLand.Changes(3));

        using var _ = new Options(null, classicUOWinter: true);
        Assert.Equal(67, Changed(SeasonalStatics.GetSwaps(3, 0)));
        Assert.Equal(0x0CE9, At(0x0CE9, 3));
        Assert.Equal(0x0C99, At(0x0C99, 3));
        Assert.Equal(0x0CAC, At(0x0CAC, 3));
        Assert.True(SeasonalLand.Changes(3));

        SeasonalStatics.Use(new ClientVersion("7.0.118.46"), true, true);
        Assert.Equal(122, Changed(SeasonalStatics.GetSwaps(3, 0))); // the newer art has a winter of its own
    }

    [Fact]
    public void WinterLandFollowsTheSeasonAndItsNeighbors()
    {
        var map = Map.Felucca;
        var tiles = map.Tiles;
        var season = map.Season;
        const int bx = 300, by = 20; // outside the areas that stay
        using var options = new Options("7.0.118.46", newArt: true);

        var grass = new LandTile[64];
        Array.Fill(grass, new LandTile(3, 5));
        var road = new LandTile[64];
        Array.Fill(road, new LandTile(0x71A0 & 0x3FFF, 0));

        try
        {
            for (var x = bx - 1; x <= bx + 1; x++)
            {
                for (var y = by - 1; y <= by + 1; y++)
                {
                    tiles.SetLandBlock(x, y, grass);
                }
            }

            map.Season = 1;
            Assert.Equal(3, tiles.GetLandTile(bx * 8, by * 8).ID);

            map.Season = 3;
            Assert.Equal(0x011A, tiles.GetLandTile(bx * 8, by * 8).ID);
            Assert.Equal(5, tiles.GetLandTile(bx * 8, by * 8).Z);
            Assert.Equal(0x011A, tiles.GetLandBlock(bx, by)[0].ID);
            Assert.Equal(3, tiles.GetMapLandBlock(bx, by)[0].ID);

            // Another block next to it gives the snow an edge
            tiles.SetLandBlock(bx - 1, by, road);
            Assert.NotEqual(0x011A, tiles.GetLandTile(bx * 8, by * 8 + 3).ID);
            Assert.Equal(0x011A, tiles.GetLandTile(bx * 8 + 4, by * 8 + 3).ID);

            map.Season = 1;
            Assert.Equal(3, tiles.GetLandTile(bx * 8, by * 8 + 3).ID);
        }
        finally
        {
            for (var x = bx - 1; x <= bx + 1; x++)
            {
                for (var y = by - 1; y <= by + 1; y++)
                {
                    tiles.SetLandBlock(x, y, null);
                }
            }

            map.Season = season;
        }
    }
}
