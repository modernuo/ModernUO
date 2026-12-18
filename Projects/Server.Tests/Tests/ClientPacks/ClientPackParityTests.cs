using System;
using System.Collections.Generic;
using System.IO;
using Server.ClientPacks;
using Xunit;
using Xunit.Abstractions;

namespace Server.Tests.ClientPacks;

// Local-only: compares the MUL/UOP readers with a client pack converted from the same install.
// Set MUO_PARITY_DATA (client folder) and MUO_PARITY_PACK (pack folder) to run.
[Collection("Sequential Server Tests")]
public class ClientPackParityTests
{
    private readonly ITestOutputHelper _out;

    public ClientPackParityTests(ITestOutputHelper output) => _out = output;

    private static string Data => Environment.GetEnvironmentVariable("MUO_PARITY_DATA");
    private static string Pack => Environment.GetEnvironmentVariable("MUO_PARITY_PACK");

    private void UseData(bool pack)
    {
        ServerConfiguration.DataDirectories.Clear();
        ServerConfiguration.DataDirectories.Add(Data);
        ClientPack.Reset();
        if (pack)
        {
            ClientPack.Use(Pack);
        }
    }

    [Fact]
    public void Maps()
    {
        if (Data == null || Pack == null)
        {
            return;
        }

        UseData(true);
        List<PackFacet> facets = [];
        for (var i = 0; i < 6; i++)
        {
            if (ClientPack.TryGetFacet(i, out var f))
            {
                facets.Add(f);
            }
        }

        foreach (var facet in facets)
        {
            UseData(false);
            var mul = MulMapSource.Open(facet.Index, facet.BlocksX, facet.BlocksY);

            UseData(true);
            var pack = PackMapSource.Open(facet);
            Compare(facet.Index, mul, pack);
            _out.WriteLine($"facet {facet.Index}: mul statics {mul.LoadedStaticBytes / 1048576.0:F1} MiB, pack statics {pack.LoadedStaticBytes / 1048576.0:F1} MiB");
        }
    }

    private void Compare(int index, MapSource mul, MapSource pack)
    {
        long landDiff = 0, staticDiff = 0, droppedZero = 0, cells = 0;
        var examples = 0;
        List<StaticTile> expected = [];
        for (var x = 0; x < mul.BlockWidth * 8; x++)
        {
            for (var y = 0; y < mul.BlockHeight * 8; y++)
            {
                cells++;
                var a = mul.GetLandTile(x, y);
                var b = pack.GetLandTile(x, y);
                if ((a.ID & 0x3FFF) != b.ID || a.Z != b.Z)
                {
                    if (landDiff++ < 3)
                    {
                        _out.WriteLine($"  facet {index} land ({x},{y}): mul {a.ID:X4}@{a.Z} pack {b.ID:X4}@{b.Z}");
                    }
                }

                expected.Clear();
                var mt = mul.GetStatics(x, y, out var ms, out var me);
                for (var i = ms; i < me; i++)
                {
                    // the converter drops graphic 0 and 0xFFFF and x/y above 7, as the client does
                    if (mt[i].m_ID is 0 or 0xFFFF || mt[i].m_X > 7 || mt[i].m_Y > 7)
                    {
                        droppedZero++;
                        continue;
                    }

                    expected.Add(mt[i]);
                }

                var pt = pack.GetStatics(x, y, out var ps, out var pe);
                var same = pe - ps == expected.Count;
                for (var i = 0; same && i < expected.Count; i++)
                {
                    var p = pt[ps + i];
                    var e = expected[i];
                    same = p.m_ID == e.m_ID && p.m_Z == e.m_Z && p.m_Hue == e.m_Hue;
                }

                if (!same)
                {
                    staticDiff++;
                    if (examples++ < 5)
                    {
                        _out.WriteLine(
                            $"  facet {index} statics ({x},{y}): mul [{string.Join(", ", expected.ConvertAll(t => $"{t.m_ID:X4}@{t.m_Z} h{t.m_Hue}"))}] " +
                            $"pack [{string.Join(", ", Array.ConvertAll(pt[ps..pe], t => $"{t.m_ID:X4}@{t.m_Z} h{t.m_Hue}"))}]"
                        );
                    }
                }
            }
        }

        _out.WriteLine($"facet {index}: {cells} cells, {landDiff} land diffs, {staticDiff} static cell diffs, {droppedZero} statics the converter drops");
    }

    [Fact]
    public void TileDataAndMultis()
    {
        if (Data == null || Pack == null)
        {
            return;
        }

        UseData(false);
        TileData.Load();
        var mulItems = (ItemData[])TileData.ItemTable.Clone();
        var mulLand = (LandData[])TileData.LandTable.Clone();
        MultiData.Configure();
        var mulMultis = new MultiTileEntry[0x4000][];
        for (var i = 0; i < 0x4000; i++)
        {
            mulMultis[i] = MultiData.GetComponents(i).List;
        }

        UseData(true);
        TileData.Load();
        MultiData.Configure();

        int landDiff = 0, itemDiff = 0, nameDiff = 0;
        for (var i = 0; i < mulLand.Length; i++)
        {
            if (mulLand[i].Flags != TileData.LandTable[i].Flags || mulLand[i].Name != TileData.LandTable[i].Name)
            {
                landDiff++;
                _out.WriteLine($"  land {i:X4}: '{mulLand[i].Name}' {mulLand[i].Flags} / '{TileData.LandTable[i].Name}' {TileData.LandTable[i].Flags}");
            }
        }

        for (var i = 0; i < mulItems.Length; i++)
        {
            var a = mulItems[i];
            var b = TileData.ItemTable[i];
            if (a.Flags != b.Flags || a.Weight != b.Weight || a.Quality != b.Quality || a.Height != b.Height || a.Quantity != b.Quantity || a.Value != b.Value || a.Animation != b.Animation)
            {
                if (itemDiff++ < 5)
                {
                    _out.WriteLine($"  item {i:X4}: mul {a.Flags} w{a.Weight} q{a.Quality} h{a.Height} n{a.Quantity} / pack {b.Flags} w{b.Weight} q{b.Quality} h{b.Height} n{b.Quantity}");
                }
            }

            if (a.Name != b.Name && nameDiff++ < 10)
            {
                _out.WriteLine($"  item {i:X4} name: '{a.Name}' / '{b.Name}'");
            }
        }

        _out.WriteLine($"tiledata: {landDiff} land flag diffs, {itemDiff} item diffs, {nameDiff} name diffs");

        int multiDiff = 0, visibilityDiff = 0;
        for (var i = 0; i < 0x4000; i++)
        {
            var a = mulMultis[i];
            var b = MultiData.GetComponents(i).List;
            if (a.Length != b.Length)
            {
                if (multiDiff++ < 5)
                {
                    _out.WriteLine($"  multi {i:X4}: {a.Length} / {b.Length} components");
                }

                continue;
            }

            for (var c = 0; c < a.Length; c++)
            {
                if (a[c].ItemId != b[c].ItemId || a[c].OffsetX != b[c].OffsetX || a[c].OffsetY != b[c].OffsetY || a[c].OffsetZ != b[c].OffsetZ)
                {
                    multiDiff++;
                    break;
                }

                if ((a[c].Flags != 0) != (b[c].Flags != 0) && visibilityDiff++ < 5)
                {
                    _out.WriteLine($"  multi {i:X4} component {c}: flags {a[c].Flags} / {b[c].Flags}");
                }
            }
        }

        _out.WriteLine($"multis: {multiDiff} multis differ, {visibilityDiff} components differ in visibility");
    }

    [Fact]
    public void Clilocs()
    {
        if (Data == null || Pack == null)
        {
            return;
        }

        UseData(false);
        var file = ClilocTable.FromClientFile(Path.Combine(Data, "Cliloc.enu"));
        UseData(true);
        PackClilocs.Reset();
        Assert.True(PackClilocs.TryLoadLanguage("enu", out var pack));

        var diffs = 0;
        for (var i = 0; i < file.Count; i++)
        {
            var n = file.NumberAt(i);
            file.TryGetText(n, out var a);
            if (!pack.TryGetText(n, out var b) || a != b)
            {
                if (diffs++ < 5)
                {
                    _out.WriteLine($"  cliloc {n}: '{a}' / '{b}'");
                }
            }
        }

        _out.WriteLine($"cliloc enu: {file.Count} file entries, {pack.Count} pack entries, {diffs} differ; table {file.MemoryBytes / 1048576.0:F1} MiB");
        PackClilocs.Reset();
    }
}
