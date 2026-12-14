using System;
using Server;
using Server.Ethics;
using Server.Ethics.Hero;
using Server.Items;
using Server.Mobiles;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class EthicsTests
{
    [Fact]
    public void EnsureEthics_RegistersEachEthicOnce()
    {
        Ethic.EnsureEthics();

        var hero = Ethic.Hero;
        Assert.IsType<HeroEthic>(hero);
        Assert.NotNull(Ethic.Evil);

        var duplicate = new HeroEthic();

        Assert.True(duplicate.Deleted);
        Assert.Same(hero, Ethic.Hero);
    }

    // Pre-codegen EthicsPersistence payload, per ethic:
    //   [encoded version][encoded player count] then per player
    //   [encoded version][mobile][encoded power][encoded history][steed][familiar][delta time]
    private static void WriteLegacyPlayer(BufferWriter writer, int power, int history)
    {
        writer.WriteEncodedInt(0);
        writer.Write((Mobile)null);
        writer.WriteEncodedInt(power);
        writer.WriteEncodedInt(history);
        writer.Write((Mobile)null);
        writer.Write((Mobile)null);
#pragma warning disable CS0618 // The legacy layout is delta time by definition.
        writer.WriteDeltaTime(DateTime.MinValue);
#pragma warning restore CS0618
    }

    private static byte[] ToArray(BufferWriter writer)
    {
        var buffer = new byte[writer.Position];
        writer.Buffer.AsSpan(0, (int)writer.Position).CopyTo(buffer);
        return buffer;
    }

    [Fact]
    public void LegacyPlayer_ReadsVersionAndFields()
    {
        Ethic.EnsureEthics();

        var writer = new BufferWriter(true);
        WriteLegacyPlayer(writer, 7, 9);
        var buffer = ToArray(writer);

        var player = new Player(Ethic.Hero, null);
        var reader = new BufferReader(buffer);
        player.DeserializeLegacy(reader);

        Assert.Equal(7, player.Power);
        Assert.Equal(9, player.History);
        Assert.Equal(buffer.Length, reader.Position);

        player.Delete();
    }

    [Fact]
    public void LegacyEthic_ConsumesEntirePayload()
    {
        Ethic.EnsureEthics();

        var writer = new BufferWriter(true);
        writer.WriteEncodedInt(0);
        writer.WriteEncodedInt(2);
        WriteLegacyPlayer(writer, 5, 5);
        WriteLegacyPlayer(writer, 3, 1);
        var buffer = ToArray(writer);

        var reader = new BufferReader(buffer);
        Ethic.Evil.DeserializeLegacy(reader);

        // The item loader validates exact byte length; any drift fails the whole load.
        Assert.Equal(buffer.Length, reader.Position);
    }

    [Fact]
    public void Disable_DetachesMembersAndGatesLookups_RemoveDeletesMembership()
    {
        Ethic.Enable();

        try
        {
            var pm = new PlayerMobile(World.NewMobile);
            pm.DefaultMobileInit();

            var pl = new Player(Ethic.Hero, pm);
            pl.Attach();

            var item = new Robe { Hue = Ethic.Hero.Definition.PrimaryHue };
            item.SavedFlags |= 0x100;

            Assert.Same(Ethic.Hero, Ethic.Find(item));

            Ethic.Disable();

            Assert.Null(pm.EthicPlayer);
            Assert.DoesNotContain(pl, Ethic.Hero.Players);
            Assert.Null(Ethic.Find(item));
            Assert.Null(Player.Find(pm));
            Assert.Same(pl, Player.FindMembership(pm));

            pl.Remove();

            Assert.True(pl.Deleted);
            Assert.Null(Player.FindMembership(pm));

            item.Delete();
            pm.Delete();
        }
        finally
        {
            Ethic.Disable();
        }
    }
}
