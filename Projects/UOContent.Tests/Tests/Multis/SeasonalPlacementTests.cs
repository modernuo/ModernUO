using System;
using System.Collections.Generic;
using Server.Multis;
using Server.Tests.Terrain;
using Xunit;

namespace Server.Tests.Multis;

/// <summary>Where a house or boat fits is a question to the map, and has the same answer in every season.</summary>
[Collection("Sequential Pathfinding Tests")]
public sealed class SeasonalPlacementTests : IDisposable
{
    private const int X = 1400, Y = 1400; // outside the areas that the newer art leaves alone
    private const int House = 0x64;
    private const ushort Sapling = 0x0CE9, Gravestone = 0x0ED7, SmallPalm = 0x0C99, Wood = 0x1B8D, NewWinterPalm = 0xA674;
    private const short Grass = 0x0003, Road = 0x0071, Water = 0x00A8;

    private readonly TerrainScope _terrain = TestTerrain.Scope();
    private readonly Map _map = Map.Felucca;
    private readonly int _season = Map.Felucca.Season;
    private readonly MultiComponentList _oldHouse = MultiData.GetComponents(House);
    private readonly Mobile _from = new();
    private readonly List<(int, ItemData)> _oldItems = [];

    public SeasonalPlacementTests()
    {
        // The synthetic tiledata has none of the vegetation's flags
        SetFlags(Sapling, TileFlag.None, 6);
        SetFlags(Gravestone, TileFlag.Impassable, 2);
        SetFlags(SmallPalm, TileFlag.Impassable, 5);
        SetFlags(Wood, TileFlag.None, 1);
        SetFlags(NewWinterPalm, TileFlag.None, 1);

        // 3 x 3, all of it foundation
        var walls = new List<MultiTileEntry>();
        for (short x = -1; x <= 1; x++)
        {
            for (short y = -1; y <= 1; y++)
            {
                walls.Add(new MultiTileEntry(TestTiles.Wall, x, y, 0, TileFlag.Background));
            }
        }

        MultiData.SetComponents(House, new MultiComponentList(walls));

        TestTerrain.FillLand(new Rectangle2D(X - 10, Y - 10, 21, 21), Grass, 0);
        for (var x = X - 10; x <= X + 10; x++)
        {
            for (var y = Y - 10; y <= Y + 10; y++)
            {
                TestTerrain.ClearStatics(x, y);
            }
        }

        _from.Map = _map;
    }

    public void Dispose()
    {
        _map.Season = _season;
        SeasonalStatics.Use(UOClient.ServerClientVersion, false, false);
        _from.Delete();
        MultiData.SetComponents(House, _oldHouse);
        foreach (var (id, data) in _oldItems)
        {
            TileData.ItemTable[id] = data;
        }

        _terrain.Dispose();
    }

    private void SetFlags(int id, TileFlag flags, int height)
    {
        _oldItems.Add((id, TileData.ItemTable[id]));
        TileData.ItemTable[id].Flags = flags;
        TileData.ItemTable[id].Height = height;
    }

    private void SetSeason(int season, bool newArt)
    {
        _map.Season = 1;
        SeasonalStatics.Use(newArt ? new ClientVersion("7.0.118.46") : UOClient.ServerClientVersion, newArt, false);
        _map.Season = season;
    }

    private HousePlacementResult PlaceHouse() => HousePlacement.Check(_from, House, new Point3D(X, Y, 0), out _);

    private int Shown(int x, int y)
    {
        foreach (var tile in _map.Tiles.GetStaticTiles(x, y))
        {
            return tile.ID;
        }

        return -1;
    }

    [Theory]
    [InlineData(0)] // under the house
    [InlineData(2)] // beside it
    public void AHouseGoesByTheStaticsOfTheMap(int offset)
    {
        foreach (var (graphic, expected) in new[] { (Sapling, HousePlacementResult.Valid), (SmallPalm, HousePlacementResult.BadStatic) })
        {
            TestTerrain.ClearStatics(X + offset, Y);
            TestTerrain.AddStatic(X + offset, Y, graphic, 0);

            foreach (var newArt in new[] { false, true })
            {
                for (var season = 0; season <= SeasonalStatics.Burnt; season++)
                {
                    SetSeason(season, newArt);
                    Assert.Equal(expected, PlaceHouse());
                }
            }

            // The season does change it for everything else
            SetSeason(4, false);
            Assert.Equal(graphic == Sapling ? Gravestone : Wood, Shown(X + offset, Y));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void SnowDoesNotHideARoadFromAHouse(int offset)
    {
        Assert.Equal(HousePlacementResult.Valid, PlaceHouse());
        TestTerrain.SetLand(X + offset, Y, Road, 0);

        SetSeason(1, true);
        Assert.Equal(HousePlacementResult.BadLand, PlaceHouse());

        SetSeason(3, true);
        Assert.NotEqual(Road, _map.Tiles.GetLandTile(X + offset, Y).ID);
        Assert.Equal(Road, _map.Tiles.GetMapLandTile(X + offset, Y).ID);
        Assert.Equal(HousePlacementResult.BadLand, PlaceHouse());
    }

    [Fact]
    public void ABoatGoesByTheWaterOfTheMap()
    {
        var size = MultiData.GetComponents(TestMultis.SmallBoatNorth);
        TestTerrain.FillLand(new Rectangle2D(X + size.Min.X, Y + size.Min.Y, size.Width, size.Height), Water, 0);

        var boat = new SmallBoat();
        try
        {
            var p = new Point3D(X, Y, 0);
            Assert.True(boat.CanFit(p, _map, TestMultis.SmallBoatNorth));

            SetSeason(3, true);
            var changed = false;
            for (var x = 0; x < size.Width; x++)
            {
                for (var y = 0; y < size.Height; y++)
                {
                    changed |= _map.Tiles.GetLandTile(X + size.Min.X + x, Y + size.Min.Y + y).ID != Water;
                }
            }

            Assert.True(changed); // snow on the shore
            Assert.True(boat.CanFit(p, _map, TestMultis.SmallBoatNorth));

            TestTerrain.SetLand(X, Y, Grass, 0);
            Assert.False(boat.CanFit(p, _map, TestMultis.SmallBoatNorth));
        }
        finally
        {
            boat.Delete();
        }
    }

    [Fact]
    public void TheMapsTilesIncludeMultis()
    {
        TestTerrain.AddStatic(X, Y, Sapling, 0);
        SetSeason(4, false);

        var boat = new SmallBoat();
        try
        {
            boat.MoveToWorld(new Point3D(X, Y, 3), _map);

            var ids = new List<(int, int)>();
            foreach (var tile in _map.Tiles.GetMapStaticAndMultiTiles(X, Y))
            {
                ids.Add((tile.ID, tile.Z));
            }

            Assert.Equal([(Sapling, 0), (TestTiles.Floor, 3)], ids);
        }
        finally
        {
            boat.Delete();
        }
    }
}
