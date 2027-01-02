using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Xunit;
using Xunit.Abstractions;

namespace Server.Tests.Maps;

// Local-only: compares the MUL/UOP map reader with an independent read of staidx/statics.
// Set MUO_PARITY_DATA to a client folder to run.
[Collection("Sequential Server Tests")]
public class MulMapSourceParityTests
{
    private readonly ITestOutputHelper _out;

    public MulMapSourceParityTests(ITestOutputHelper output) => _out = output;

    private static string Data => Environment.GetEnvironmentVariable("MUO_PARITY_DATA");

    // Facet block sizes of a 7.0 client install
    private static readonly (int Index, int BlocksX, int BlocksY)[] Facets =
        [(0, 896, 512), (1, 896, 512), (2, 288, 200), (3, 320, 256), (4, 181, 181), (5, 160, 512)];

    [Fact]
    public void StaticsMatchAnIndependentRead()
    {
        if (Data == null)
        {
            return;
        }

        ServerConfiguration.DataDirectories.Clear();
        ServerConfiguration.DataDirectories.Add(Data);
        foreach (var (index, blocksX, blocksY) in Facets)
        {
            var source = MulMapSource.Open(index, blocksX, blocksY);
            if (source != null && File.Exists(Path.Combine(Data, $"staidx{index}.mul")))
            {
                CheckMulAgainstRaw(index, source);

                // Loaded regions are refilled for a season, and for the next one
                var files = $"parity:{index}";
                var seasonal = MapSource.Acquire(files, 1, () => source);
                foreach (var season in new[] { 4, 2, 0, 1 })
                {
                    seasonal = MapSource.ChangeSeason(seasonal, files, season, () => null);
                    CheckMulAgainstRaw(index, (MulMapSource)seasonal);
                }
            }
        }
    }

    // Independent reader: whole staidx/statics into arrays, cell lists in file order.
    private void CheckMulAgainstRaw(int index, MulMapSource source)
    {
        var idx = File.ReadAllBytes(Path.Combine(Data, $"staidx{index}.mul"));
        var data = File.ReadAllBytes(Path.Combine(Data, $"statics{index}.mul"));
        long mismatches = 0, statics = 0;
        var cell = new List<StaticTile>[64];
        for (var i = 0; i < 64; i++)
        {
            cell[i] = [];
        }

        for (var bx = 0; bx < source.BlockWidth; bx++)
        {
            for (var by = 0; by < source.BlockHeight; by++)
            {
                foreach (var c in cell)
                {
                    c.Clear();
                }

                var b = bx * source.BlockHeight + by;
                var off = BitConverter.ToInt32(idx, b * 12);
                var len = BitConverter.ToInt32(idx, b * 12 + 4);
                if (off >= 0 && len > 0)
                {
                    foreach (var t in MemoryMarshal.Cast<byte, StaticTile>(data.AsSpan(off, len / 7 * 7)))
                    {
                        cell[((t.m_X & 7) << 3) | (t.m_Y & 7)].Add(t);
                    }
                }

                for (var cx = 0; cx < 8; cx++)
                {
                    for (var cy = 0; cy < 8; cy++)
                    {
                        var expected = cell[(cx << 3) | cy];
                        var tiles = source.GetStatics(bx * 8 + cx, by * 8 + cy, out var start, out var end);
                        statics += end - start;
                        if (end - start != expected.Count)
                        {
                            mismatches++;
                            continue;
                        }

                        for (var i = 0; i < expected.Count; i++)
                        {
                            var t = tiles[start + i];
                            var e = expected[i];
                            var id = SeasonalStatics.Shown(SeasonalStatics.GetSwaps(source.Season, bx * 8), e.m_ID, source.Season, bx * 8 + cx, by * 8 + cy);
                            if (t.m_ID != id || t.m_Z != e.m_Z || t.m_Hue != e.m_Hue || t.m_X != e.m_X || t.m_Y != e.m_Y)
                            {
                                mismatches++;
                                break;
                            }
                        }
                    }
                }
            }
        }

        _out.WriteLine($"facet {index} season {source.Season}: MUL source vs raw: {statics} statics, {mismatches} mismatched cells");
        Assert.Equal(0, mismatches);
    }
}
