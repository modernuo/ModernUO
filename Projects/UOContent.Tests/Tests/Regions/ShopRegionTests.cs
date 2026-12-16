using System;
using System.IO;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Regions;

[Collection("Sequential UOContent Tests")]
public class ShopRegionTests : IDisposable
{
    // Town 2000..2059, shop 2010..2029 on Trammel, far from anything the other tests use.
    private readonly TestTown _town;
    private readonly ShopRegion _shop;
    private PlayerMobile _player;

    public ShopRegionTests()
    {
        _town = new TestTown("ShopRegionTests Town", new Rectangle3D(2000, 2000, -128, 60, 60, 256)) { Music = MusicName.Britain1 };
        _town.Register();

        _shop = new ShopRegion(
            "ShopRegionTests Smithy",
            Map.Trammel,
            _town,
            new Rectangle3D(2010, 2010, -128, 20, 20, 256)
        ) { Kind = ShopKind.Blacksmith };
        _shop.Register();
    }

    public void Dispose()
    {
        _player?.Delete();
        _shop.Unregister();
        _town.Unregister();
    }

    private PlayerMobile CreatePlayer(Point3D location)
    {
        _player = new PlayerMobile(World.NewMobile);
        _player.DefaultMobileInit();
        _player.AddItem(new Backpack());
        _player.MoveToWorld(location, Map.Trammel);
        return _player;
    }

    [Fact]
    public void Find_InsideShop_ReturnsShop_AndParentIsTown()
    {
        var found = Region.Find(new Point3D(2015, 2015, 0), Map.Trammel).GetRegion<ShopRegion>();

        Assert.Same(_shop, found);
        Assert.Same(_town, found.Parent);
        Assert.Same(_shop, Region.Find(new Point3D(2015, 2015, 0), Map.Trammel));
    }

    [Fact]
    public void Find_OutsideShop_InsideTown_ReturnsNull()
    {
        Assert.Null(Region.Find(new Point3D(2050, 2050, 0), Map.Trammel).GetRegion<ShopRegion>());
        Assert.Same(_town, Region.Find(new Point3D(2050, 2050, 0), Map.Trammel));
    }

    [Fact]
    public void LogoutDelay_DefersToParent_WhenNoLogoutDelayUnset()
    {
        var player = CreatePlayer(new Point3D(2015, 2015, 0));

        _town.NoLogoutDelay = false;
        Assert.Equal(_town.GetLogoutDelay(player), _shop.GetLogoutDelay(player));
        Assert.NotEqual(TimeSpan.Zero, _shop.GetLogoutDelay(player));

        _town.NoLogoutDelay = true;
        Assert.Equal(TimeSpan.Zero, _shop.GetLogoutDelay(player));
    }

    [Fact]
    public void LogoutDelay_ExplicitNoLogoutDelay_IsZeroForCleanPlayer_NotForCriminal()
    {
        var player = CreatePlayer(new Point3D(2015, 2015, 0));
        _shop.NoLogoutDelay = true;

        Assert.Equal(TimeSpan.Zero, _shop.GetLogoutDelay(player));

        player.Criminal = true;
        Assert.NotEqual(TimeSpan.Zero, _shop.GetLogoutDelay(player));
    }

    [Fact]
    public void AllowHousing_AllowSpawn_DeferToParent()
    {
        var player = CreatePlayer(new Point3D(2015, 2015, 0));
        var p = new Point3D(2015, 2015, 0);

        _town.Housing = false;
        _town.Spawning = false;
        Assert.False(_shop.AllowHousing(player, p));
        Assert.False(_shop.AllowSpawn());

        _town.Housing = true;
        _town.Spawning = true;
        Assert.True(_shop.AllowHousing(player, p));
        Assert.True(_shop.AllowSpawn());
    }

    [Fact]
    public void BaseRegionFlags_DeferToParent()
    {
        _town.Flags = false;

        Assert.False(_shop.YoungProtected);
        Assert.False(_shop.YoungMayEnter);
        Assert.False(_shop.MountsAllowed);
        Assert.False(_shop.DeadMayEnter);
        Assert.False(_shop.ResurrectionAllowed);
        Assert.False(_shop.LogoutAllowed);

        _town.Flags = true;

        Assert.True(_shop.YoungProtected);
        Assert.True(_shop.MountsAllowed);
    }

    [Fact]
    public void Json_Load_PlainBuilding_FollowsItsTown()
    {
        var path = Path.Combine(Path.GetTempPath(), $"muo-building-{Guid.NewGuid():N}.json");
        File.WriteAllText(
            path,
            """
            [
              {
                "$type": "BuildingRegion",
                "Map": "Trammel",
                "Parent": {"Name": "ShopRegionTests Town", "Map": "Trammel"},
                "Name": "ShopRegionTests Hall",
                "Priority": 50,
                "Area": [{"x1": 2040, "y1": 2040, "x2": 2050, "y2": 2050}]
              }
            ]
            """
        );

        try
        {
            Assert.Equal(1, RegionJsonSerializer.LoadRegionFile(path));

            var hall = Assert.IsType<BuildingRegion>(Region.Find("ShopRegionTests Hall", Map.Trammel));
            Assert.Same(_town, hall.Parent);
            Assert.Equal(MusicName.Britain1, hall.Music);
            Assert.Null(Region.Find(new Point3D(2045, 2045, 0), Map.Trammel).GetRegion<ShopRegion>());
            hall.Unregister();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Json_Load_KindByName_ParentResolved()
    {
        var path = Path.Combine(Path.GetTempPath(), $"muo-shop-{Guid.NewGuid():N}.json");
        File.WriteAllText(
            path,
            """
            [
              {
                "$type": "ShopRegion",
                "Kind": "Inn",
                "NoLogoutDelay": true,
                "Map": "Trammel",
                "Parent": {"Name": "ShopRegionTests Town", "Map": "Trammel"},
                "Name": "ShopRegionTests Inn",
                "Priority": 50,
                "Area": [{"x1": 2040, "y1": 2040, "x2": 2050, "y2": 2050}]
              }
            ]
            """
        );

        try
        {
            Assert.Equal(1, RegionJsonSerializer.LoadRegionFile(path));

            var inn = Assert.IsType<ShopRegion>(Region.Find("ShopRegionTests Inn", Map.Trammel));
            Assert.Equal(ShopKind.Inn, inn.Kind);
            Assert.True(inn.NoLogoutDelay);
            Assert.Same(_town, inn.Parent);
            Assert.Equal(MusicName.Britain1, inn.Music);
            Assert.Same(inn, Region.Find(new Point3D(2045, 2045, 0), Map.Trammel).GetRegion<ShopRegion>());
            inn.Unregister();
        }
        finally
        {
            File.Delete(path);
        }
    }

    private class TestTown : BaseRegion
    {
        public TestTown(string name, Rectangle3D area) : base(name, Map.Trammel, 50, area)
        {
        }

        public bool Housing { get; set; } = true;
        public bool Spawning { get; set; } = true;
        public bool Flags { get; set; } = true;

        public override bool AllowHousing(Mobile from, Point3D p) => Housing;
        public override bool AllowSpawn() => Spawning;
        public override bool YoungProtected => Flags;
        public override bool YoungMayEnter => Flags;
        public override bool MountsAllowed => Flags;
        public override bool DeadMayEnter => Flags;
        public override bool ResurrectionAllowed => Flags;
        public override bool LogoutAllowed => Flags;
    }

    [Fact]
    public void HasMobileOfType_LShapedShopAcrossSectors_OnlyItsOwnTiles()
    {
        // An L across a sector line (x 2048): the notch at (2042, 2050) is inside the bounding box but not the shop.
        var shop = new ShopRegion(
            "ShopRegionTests L Smithy",
            Map.Trammel,
            _town,
            new Rectangle3D(2040, 2040, -128, 16, 4, 256),
            new Rectangle3D(2052, 2044, -128, 4, 12, 256)
        ) { Kind = ShopKind.Blacksmith };
        shop.Register();
        var smith = new Blacksmith();

        try
        {
            smith.MoveToWorld(new Point3D(2042, 2050, 0), Map.Trammel);
            Assert.False(shop.HasMobileOfType([typeof(Blacksmith)]));

            smith.MoveToWorld(new Point3D(2054, 2054, 0), Map.Trammel);
            Assert.True(shop.HasMobileOfType([typeof(Blacksmith)]));
            Assert.False(shop.HasMobileOfType([typeof(Tailor)]));
        }
        finally
        {
            smith.Delete();
            shop.Unregister();
        }
    }
}
