using System;
using System.Collections.Generic;
using System.IO;
using Server.ClientPacks;
using Xunit;

namespace Server.Tests.ClientPacks;

[Collection("Sequential Server Tests")]
public class ClientPackTests
{
    private static TestClientPack.Block Block(ushort land, params (ushort Graphic, byte X, byte Y)[] statics)
    {
        var block = new TestClientPack.Block();
        for (var i = 0; i < 64; i++)
        {
            block.Land[i] = ((ushort)(land + i), (sbyte)(i - 10));
        }

        foreach (var (graphic, x, y) in statics)
        {
            block.Statics.Add((graphic, x, y, 5, 0x21));
        }

        return block;
    }

    [Fact]
    public void PackMapSource_ReadsLandAndStaticsAcrossRegions()
    {
        using var pack = new TestClientPack();
        // 70x3 blocks: two regions across, the second 6 blocks wide.
        pack.AddFacet(0, 70, 3);
        pack.WriteRegion(0, 0, 0, 64, 3, (lx, ly) => lx == 2 && ly == 1 ? Block(0x100, (0x500, 3, 4), (0x501, 3, 4)) : null);
        pack.WriteRegion(0, 1, 0, 6, 3, (lx, ly) => lx == 5 && ly == 2 ? Block(0x200, (0x600, 0, 7)) : null);
        pack.Use();

        Assert.True(ClientPack.TryGetFacet(0, out var facet));
        var source = PackMapSource.Open(facet);

        // block (2, 1), cell (3, 4): land index 4 * 8 + 3
        var land = source.GetLandTile(2 * 8 + 3, 1 * 8 + 4);
        Assert.Equal(0x100 + 35, land.ID);
        Assert.Equal(35 - 10, land.Z);
        Assert.Equal(64, source.GetLandBlock(2, 1).Length);

        var tiles = source.GetStatics(2 * 8 + 3, 1 * 8 + 4, out var start, out var end);
        Assert.Equal(new ushort[] { 0x500, 0x501 }, Array.ConvertAll(tiles[start..end], t => t.m_ID));
        Assert.Equal(5, tiles[start].Z);
        Assert.Equal(0x21, tiles[start].Hue);

        tiles = source.GetStatics(69 * 8, 2 * 8 + 7, out start, out end);
        Assert.Equal(new ushort[] { 0x600 }, Array.ConvertAll(tiles[start..end], t => t.m_ID));

        // an empty block has no statics and land 0
        source.GetStatics(0, 0, out start, out end);
        Assert.Equal(start, end);
        Assert.Equal(0, source.GetLandTile(0, 0).ID);
    }

    [Fact]
    public void PackMapSource_OverlayInheritsFromItsBase()
    {
        using var pack = new TestClientPack();
        pack.AddFacet(0, 128, 2);
        pack.AddFacet(1, 128, 2, baseFacet: 0, (1, 0));
        pack.WriteRegion(0, 0, 0, 64, 2, (lx, ly) => lx < 3 && ly == 0 ? Block((ushort)(0x10 * (lx + 1)), (0x700, 1, 1)) : null);
        pack.WriteRegion(0, 1, 0, 64, 2, (lx, ly) => lx == 0 && ly == 0 ? Block(0x40, (0x701, 2, 2)) : null);

        // Overlay region 0: block 0 inherits, block 1 is its own, block 2 is blanked; region 1 is inherited whole.
        pack.WriteRegion(
            1, 0, 0, 64, 2,
            (lx, ly) => (lx, ly) switch
            {
                (0, 0) => TestClientPack.Inherit,
                (1, 0) => Block(0x90, (0x800, 1, 1)),
                _      => null
            }
        );
        pack.Use();

        Assert.True(ClientPack.TryGetFacet(1, out var facet));
        var trammel = PackMapSource.Open(facet);

        Assert.Equal(0x10, trammel.GetLandTile(0, 0).ID);
        Assert.Equal(new ushort[] { 0x700 }, Statics(trammel, 1, 1));

        Assert.Equal(0x90, trammel.GetLandTile(8, 0).ID);
        Assert.Equal(new ushort[] { 0x800 }, Statics(trammel, 8 + 1, 1));

        Assert.Equal(0, trammel.GetLandTile(16, 0).ID);
        Assert.Empty(Statics(trammel, 16 + 1, 1));

        Assert.Equal(0x40, trammel.GetLandTile(64 * 8, 0).ID);
        Assert.Equal(new ushort[] { 0x701 }, Statics(trammel, 64 * 8 + 2, 2));
    }

    [Fact]
    public void PackMapSource_FingerprintCoversTheFacetAndItsBase()
    {
        using var pack = new TestClientPack();
        pack.AddFacet(0, 64, 2);
        pack.AddFacet(1, 64, 2, baseFacet: 0);

        (ulong Felucca, ulong Trammel) Fingerprints(string felucca, string trammel, string other)
        {
            pack.Use(
                ("map/0/r_0_0.bin", felucca),
                ("map/1/r_0_0.bin", trammel),
                ("map/10/r_0_0.bin", other),
                ("tiledata.bin", other)
            );
            Assert.True(ClientPack.TryGetFacet(0, out var f0));
            Assert.True(ClientPack.TryGetFacet(1, out var f1));
            return (PackMapSource.Open(f0).Fingerprint, PackMapSource.Open(f1).Fingerprint);
        }

        var first = Fingerprints("aa", "bb", "cc");
        Assert.Equal(first, Fingerprints("aa", "bb", "cc"));
        Assert.NotEqual(first.Felucca, first.Trammel);

        // A base facet's change reaches its overlays; an overlay's change stays out of its base.
        var baseChanged = Fingerprints("a2", "bb", "cc");
        Assert.NotEqual(first.Felucca, baseChanged.Felucca);
        Assert.NotEqual(first.Trammel, baseChanged.Trammel);

        var overlayChanged = Fingerprints("aa", "b2", "cc");
        Assert.Equal(first.Felucca, overlayChanged.Felucca);
        Assert.NotEqual(first.Trammel, overlayChanged.Trammel);

        // map/10 shares map/1's leading characters but is another facet.
        Assert.Equal(first, Fingerprints("aa", "bb", "c2"));
    }

    private static ushort[] Statics(MapSource source, int x, int y)
    {
        var tiles = source.GetStatics(x, y, out var start, out var end);
        return Array.ConvertAll(tiles[start..end], t => t.m_ID);
    }

    [Fact]
    public void PackMapSource_RejectsARegionInTheWrongPlace()
    {
        using var pack = new TestClientPack();
        pack.AddFacet(0, 64, 2);
        pack.WriteRegion(0, 0, 0, 64, 3, (_, _) => null);
        pack.Use();

        Assert.True(ClientPack.TryGetFacet(0, out var facet));
        var source = PackMapSource.Open(facet);
        Assert.Throws<InvalidDataException>(() => source.GetLandTile(0, 0));
    }

    [Fact]
    public void ReadPackTileData()
    {
        using var pack = new TestClientPack();
        pack.WriteTileData(
            (land, statics) =>
            {
                BitConverter.TryWriteBytes(land[3].AsSpan(0), (ulong)(TileFlag.Wet | TileFlag.Impassable));

                var e = statics[0xF00];
                BitConverter.TryWriteBytes(e.AsSpan(0), (ulong)(TileFlag.Wearable | TileFlag.Weapon));
                // count: misc u16 0x1234, unknown byte, quantity 7
                BitConverter.TryWriteBytes(e.AsSpan(8), 0x07_00_1234u);
                // lightIndex: stacking offset 2, value 9
                BitConverter.TryWriteBytes(e.AsSpan(22), (ushort)0x0902);
                e[24] = 12; // weight
                e[25] = 4;  // layer
                e[26] = 3;  // height
            },
            new Dictionary<int, string> { [0xF00] = "a sword", [0xF01] = "a sword" }
        );
        pack.Use();

        var landTable = new LandData[0x4000];
        var itemTable = new ItemData[0x10000];
        PackTileData.Read(ClientPack.GetFile("tiledata.bin"), landTable, itemTable);

        Assert.Equal(TileFlag.Wet | TileFlag.Impassable, landTable[3].Flags);
        var item = itemTable[0xF00];
        Assert.Equal("a sword", item.Name);
        Assert.Same(item.Name, itemTable[0xF01].Name);
        Assert.Equal(TileFlag.Wearable | TileFlag.Weapon, item.Flags);
        Assert.Equal(12, item.Weight);
        Assert.Equal(4, item.Quality);
        Assert.Equal(0x1234, item.Animation);
        Assert.Equal(7, item.Quantity);
        Assert.Equal(9, item.Value);
        Assert.Equal(3, item.Height);
    }

    [Fact]
    public void ReadPackTileData_RejectsANameOutsideTheTable()
    {
        using var pack = new TestClientPack();
        pack.WriteTileData((_, statics) => BitConverter.TryWriteBytes(statics[1].AsSpan(16), (ushort)5));
        pack.Use();

        Assert.Throws<InvalidDataException>(
            () => PackTileData.Read(ClientPack.GetFile("tiledata.bin"), new LandData[0x4000], new ItemData[0x10000])
        );
    }

    [Fact]
    public void ReadPackMultis()
    {
        using var pack = new TestClientPack();
        pack.WriteMultis(
            [(0x10, 0, 0, 0, 0), (0x11, 1, -1, 5, 1)],
            [],
            [(0x20, -2, 3, 0, 1)]
        );
        pack.Use();

        var (entries, index) = PackMultis.Read(ClientPack.GetFile("multis.bin"));

        Assert.Equal((0, 2), index[0]);
        Assert.Equal(0, index[1].Count);
        Assert.Equal((2, 1), index[2]);

        Assert.Equal(TileFlag.None, entries[0].Flags);
        Assert.Equal(0x11, entries[1].ItemId);
        Assert.Equal(-1, entries[1].OffsetY);
        Assert.Equal(5, entries[1].OffsetZ);
        Assert.Equal(TileFlag.Background, entries[1].Flags);
        Assert.Equal(-2, entries[2].OffsetX);
    }

    [Fact]
    public void Localization_PackOverridesWinOverEveryLanguage()
    {
        using var pack = new TestClientPack();
        pack.WriteClilocs(
            ("enu", 0, [(1000, "base"), (1001, "only base")]),
            ("deu", 0, [(1000, "basis")]),
            (null, 1, [(1000, "shard")])
        );
        pack.Use();
        Localization.Clear();
        try
        {
            Assert.Equal("shard", Localization.GetText(1000, "enu"));
            Assert.Equal("shard", Localization.GetText(1000, "deu"));
            Assert.Equal("only base", Localization.GetText(1001, "deu"));
        }
        finally
        {
            Localization.Clear();
        }
    }
}
