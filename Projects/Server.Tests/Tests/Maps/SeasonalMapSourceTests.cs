using System;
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

    [Theory]
    [InlineData(null, true)]
    [InlineData("4.0.11.2", true)]
    [InlineData("7.0.103.0", true)]
    [InlineData("7.0.114.0", false)]
    [InlineData("7.0.118.46", false)]
    public void FallLeavesChangeOnlyBefore70114(string version, bool swapped)
    {
        var fall = SeasonalStatics.Fall(version == null ? null : new ClientVersion(version));

        Assert.Equal(swapped ? 0x0CCF : 0x0CCE, SeasonalStatics.Shown(fall, 0x0CCE));
        Assert.Equal(swapped ? 0x1B22 : 0x0C84, SeasonalStatics.Shown(fall, 0x0C84));
        Assert.Equal(0x0D3F, SeasonalStatics.Shown(fall, 0x0CE9));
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
}
