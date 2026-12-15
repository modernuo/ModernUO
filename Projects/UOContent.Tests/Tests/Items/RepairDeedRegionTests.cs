using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Regions;
using Xunit;

namespace UOContent.Tests.Items;

[Collection("Sequential UOContent Tests")]
public class RepairDeedRegionTests : IDisposable
{
    // Town 2200..2299, shop 2210..2229, guild hall 2240..2259 on Trammel.
    private readonly TownRegion _town;
    private readonly ShopRegion _shop;
    private readonly GuildHallRegion _guildHall;
    private readonly PlayerMobile _player;
    private readonly RepairDeed _deed;
    private readonly List<Mobile> _vendors = [];

    public RepairDeedRegionTests()
    {
        _town = new TownRegion("RepairDeedTests Town", Map.Trammel, 50, new Rectangle3D(2200, 2200, -128, 100, 100, 256));
        _town.Register();

        _shop = new ShopRegion(
            "RepairDeedTests Smithy",
            Map.Trammel,
            _town,
            new Rectangle3D(2210, 2210, -128, 20, 20, 256)
        ) { Kind = ShopKind.Blacksmith };
        _shop.Register();

        _guildHall = new GuildHallRegion(
            "RepairDeedTests Guild Hall",
            Map.Trammel,
            _town,
            new Rectangle3D(2240, 2240, -128, 20, 20, 256)
        );
        _guildHall.Register();

        _player = new PlayerMobile(World.NewMobile);
        _player.DefaultMobileInit();
        _player.AddItem(new Backpack());

        _deed = new RepairDeed();
        _player.Backpack.DropItem(_deed);
    }

    public void Dispose()
    {
        foreach (var vendor in _vendors)
        {
            vendor.Delete();
        }

        _deed.Delete();
        _player.Delete();
        _guildHall.Unregister();
        _shop.Unregister();
        _town.Unregister();
    }

    private T Spawn<T>(T vendor, int x, int y, int z = 0) where T : Mobile
    {
        _vendors.Add(vendor);
        vendor.MoveToWorld(new Point3D(x, y, z), Map.Trammel);
        return vendor;
    }

    private void PlacePlayer(int x, int y) => _player.MoveToWorld(new Point3D(x, y, 0), Map.Trammel);

    [Fact]
    public void InsideShop_BlacksmithFarSide_Accepted()
    {
        Spawn(new Blacksmith(), 2228, 2228);
        PlacePlayer(2211, 2211);

        Assert.True(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideShop_BlacksmithOnUpperFloor_Accepted()
    {
        Spawn(new Blacksmith(), 2228, 2211, 20);
        PlacePlayer(2211, 2211);

        Assert.True(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideShop_NoSmithInShop_NoneWithin6_Rejected()
    {
        Spawn(new Blacksmith(), 2290, 2290);
        PlacePlayer(2211, 2211);

        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideShop_SmithJustOutsideWall_Within6_Rejected()
    {
        Spawn(new Blacksmith(), 2232, 2215);
        PlacePlayer(2228, 2215);

        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideShop_SmithDeleted_Rejected()
    {
        var smith = Spawn(new Blacksmith(), 2228, 2228);
        smith.Delete();
        PlacePlayer(2211, 2211);

        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideShop_WrongVendorType_Rejected()
    {
        Spawn(new Tailor(), 2228, 2228);
        PlacePlayer(2211, 2211);

        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void OutsideShops_InTown_Within6_Accepted_Beyond6_Rejected()
    {
        Spawn(new Blacksmith(), 2260, 2260);

        PlacePlayer(2265, 2260);
        Assert.True(_deed.VerifyRegion(_player));

        PlacePlayer(2270, 2260);
        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideGuildHall_SmithWithin6_Accepted_Beyond6_Rejected()
    {
        // A guild hall is not a shop, so its vendors count under the town's range rule.
        Spawn(new Blacksmith(), 2250, 2250);

        PlacePlayer(2245, 2250);
        Assert.True(_deed.VerifyRegion(_player));

        PlacePlayer(2241, 2241);
        Assert.False(_deed.VerifyRegion(_player));
    }

    [Fact]
    public void InsideGuildHall_IsNotAShop()
    {
        PlacePlayer(2245, 2250);

        Assert.Null(ShopRegion.Find(_player.Location, _player.Map));
        Assert.Same(_guildHall, _player.Region);
    }
}
