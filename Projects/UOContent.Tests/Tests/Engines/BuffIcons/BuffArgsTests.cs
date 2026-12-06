using System;
using System.Runtime.CompilerServices;
using Server;
using Server.Engines.BuffIcons;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Tests.Network;
using Xunit;

namespace UOContent.Tests.Engines.BuffIcons;

[Collection("Sequential UOContent Tests")]
public class BuffArgsTests : IDisposable
{
    private readonly bool _wasEnabled = BuffInfo.Enabled;
    private readonly PlayerMobile _player;
    private readonly NetState _ns;
    private int _evaluations;

    public BuffArgsTests()
    {
        BuffInfo.Enabled = true;

        _player = new PlayerMobile { Player = true, Body = 400 };
        _player.AddItem(new Backpack());
        _player.MoveToWorld(new Point3D(1000, 1000, 0), Map.Felucca);

        _ns = PacketTestUtilities.CreateTestNetState();
        _ns.Mobile = _player;
        _player.NetState = _ns;
    }

    public void Dispose()
    {
        _player.NetState = null;
        _player.Delete();
        _ns.Dispose();
        BuffInfo.Enabled = _wasEnabled;
    }

    private int Evaluate() => ++_evaluations;

    [Theory]
    [InlineData("7.0.29.2", true, true)]
    [InlineData("7.0.27.9", true, false)]
    [InlineData("7.0.29.2", false, false)]
    public void TestBuffArgsOnlyBuiltWhenShown(string version, bool enabled, bool shown)
    {
        _ns.Version = new ClientVersion(version);
        BuffInfo.Enabled = enabled;

        _player.AddBuff(BuffIcon.LichForm, 1060515, 1153767, $"{Evaluate()}\t{Evaluate()}", TimeSpan.FromSeconds(10));

        Assert.Equal(shown ? 2 : 0, _evaluations);

        // A buff the client can't show is never stored, so removing it sends nothing.
        _ns.SendBuffer.CommitRead(_ns.SendBuffer.ReadableBytes);
        _player.RemoveBuff(BuffIcon.LichForm);
        Assert.Equal(shown, _ns.SendBuffer.ReadableBytes > 0);
    }

    private static string Build(
        PlayerMobile player, BuffIcon icon,
        [InterpolatedStringHandlerArgument("player", "icon")] ref BuffArgsInterpolatedStringHandler args
    ) => args.ToStringAndClear();

    [Fact]
    public void TestClilocArgumentFormat()
    {
        _ns.Version = new ClientVersion("7.0.29.2");
        var number = 1075655;
        var zero = 0;
        var amount = 6;
        var ratio = 1.5;

        Assert.Equal("#1075655\t#0\t6\t2", Build(_player, BuffIcon.LichForm, $"{number:#}\t{zero:#}\t{amount}\t{ratio:#}"));
    }
}
