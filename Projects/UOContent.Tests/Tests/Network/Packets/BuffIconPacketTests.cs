using System;
using Server;
using Server.Engines.BuffIcons;
using Server.Network;
using Server.Tests;
using Server.Tests.Network;
using Xunit;

namespace UOContent.Tests;

[Collection("Sequential UOContent Tests")]
public class BuffIconPacketTests
{
    [Theory]
    [InlineData(0x1024u, BuffIcon.Clumsy, 500100, 300200, "123456", 8000)]
    [InlineData(0x2048u, BuffIcon.Disguised, 500102, 300203, null, 9000)]
    public void TestAddBuffIcon(uint mob, BuffIcon iconID, int titleCliloc, int secondaryCliloc, string args, int ts)
    {
        var timeSpan = new TimeSpan(ts);
        var expected = new AddBuffPacket(
            (Serial)mob, iconID, titleCliloc, secondaryCliloc, args, timeSpan
        ).Compile();

        using var ns = PacketTestUtilities.CreateTestNetState();
        ns.SendAddBuffPacket((Serial)mob, iconID, titleCliloc, secondaryCliloc, args, (int)timeSpan.TotalMilliseconds);

        var result = ns.SendBuffer.GetReadSpan();
        AssertThat.Equal(result, expected);
    }

    [Fact]
    public void TestRemoveBuffIcon()
    {
        var m = (Serial)0x1024;
        var buffIcon = BuffIcon.Disguised;
        var expected = new RemoveBuffPacket(m, buffIcon).Compile();

        using var ns = PacketTestUtilities.CreateTestNetState();
        ns.SendRemoveBuffPacket(m, buffIcon);

        var result = ns.SendBuffer.GetReadSpan();
        AssertThat.Equal(result, expected);
    }

    [Fact]
    public void TestBuffIconVersionRangesDoNotOverlap()
    {
        // Building the lookup throws when two ranges claim the same icon.
        Assert.Null(Record.Exception(() => BuffIconClientVersions.GetMinimumVersion(BuffIcon.Sleep)));
    }

    [Theory]
    [InlineData("5.0.2a", BuffIcon.NightSight, false)]
    [InlineData("5.0.2b", BuffIcon.NightSight, true)]
    [InlineData("6.0.14.3", BuffIcon.Fly, false)]
    [InlineData("7.0.0.0", BuffIcon.Fly, true)]
    [InlineData("7.0.8.2", BuffIcon.TalonStrike, false)]
    [InlineData("7.0.9.0", BuffIcon.TalonStrike, true)]
    [InlineData("7.0.9.0", BuffIcon.HitLowerAttack, false)]
    [InlineData("7.0.15.1", BuffIcon.ConsecrateWeapon, false)]
    [InlineData("7.0.16.0", BuffIcon.ConsecrateWeapon, true)]
    [InlineData("7.0.20.0", BuffIcon.GrapesOfWrath, false)]
    [InlineData("7.0.29.1", BuffIcon.LichForm, false)]
    [InlineData("7.0.29.2", BuffIcon.LichForm, true)]
    [InlineData("7.0.29.2", BuffIcon.CityTradeDeal, false)]
    [InlineData("7.0.29.97", BuffIcon.CityTradeDeal, true)]
    [InlineData("7.0.29.97", BuffIcon.Rampage, false)]
    [InlineData("7.0.45.82", BuffIcon.Rampage, true)]
    [InlineData("7.0.55.4", BuffIcon.BoneBreakerImmune, false)]
    [InlineData("7.0.55.27", BuffIcon.BoneBreakerImmune, true)]
    [InlineData("7.0.67.20", BuffIcon.PotionGloriousFortune, false)]
    [InlineData("7.0.68.1", BuffIcon.PotionGloriousFortune, true)]
    [InlineData("7.0.72.0", BuffIcon.MysticalPolymorphTotem, false)]
    [InlineData("7.0.73.12", BuffIcon.UnknownDebuff, true)]
    [InlineData("7.0.8.1", BuffIcon.Unknown425, false)]
    [InlineData("7.0.8.2", BuffIcon.Unknown425, true)]
    [InlineData("7.0.116.0", BuffIcon.LuckAccessory, false)]
    [InlineData("7.0.116.40", BuffIcon.LuckAccessory, true)]
    [InlineData("7.0.116.45", (BuffIcon)0x4B2, false)]
    [InlineData("7.0.117.0", (BuffIcon)0x4B2, true)]
    [InlineData("67.0.29.2", BuffIcon.LichForm, true)]
    [InlineData("67.0.20.0", BuffIcon.LichForm, false)]
    public void TestCanSendBuffIcon(string version, BuffIcon icon, bool expected)
    {
        using var ns = PacketTestUtilities.CreateTestNetState();
        ns.Version = new ClientVersion(version);

        Assert.Equal(expected, ns.CanSendBuffIcon(icon));
    }
}
