using System;
using System.Buffers;
using Server;
using Server.Accounting;
using Server.Mobiles;
using Server.Network;
using Server.Tests;
using Server.Tests.Network;
using Xunit;

namespace UOContent.Tests.Mobiles;

// Clients see 18 tiles (GlobalUpdateRange) but the server walks clients out to 24 (GlobalMaxUpdateRange),
// so a mobile moving 19-24 tiles from a viewer must send that viewer nothing.
[Collection("Sequential UOContent Tests")]
public class UpdateRangeEdgeTests : IDisposable
{
    private static readonly Point3D _loc = new(1800, 1800, 0);

    private readonly MobileTestHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    private PlayerMobile NewViewer(NetState ns)
    {
        var pm = _harness.NewPlayer();
        pm.Player = true;
        ns.Account = new MockAccount();
        ns.Mobile = pm;
        pm.NetState = ns;
        pm.MoveToWorld(_loc, Map.Felucca);
        pm.ProcessDelta();
        return pm;
    }

    private TestCreature NewCreatureAt(int dx)
    {
        var creature = _harness.NewCreature();
        creature.MoveToWorld(new Point3D(_loc.X + dx, _loc.Y, 0), Map.Felucca);
        creature.ProcessDelta();
        return creature;
    }

    private static int CountSent(NetState ns, byte packetId, int serialOffset, Serial serial)
    {
        Span<byte> bytes = stackalloc byte[4];
        new SpanWriter(bytes).Write(serial);

        var span = ns.SendBuffer.GetReadSpan();
        var count = 0;

        for (var i = 0; i <= span.Length - serialOffset - 4; i++)
        {
            if (span[i] == packetId && span.Slice(i + serialOffset, 4).SequenceEqual(bytes))
            {
                count++;
            }
        }

        return count;
    }

    private static int Incoming(NetState ns, Mobile m) => CountSent(ns, 0x78, 3, m.Serial);

    private static int Removes(NetState ns, IEntity e) => CountSent(ns, 0x1D, 1, e.Serial);

    private static void ClearSent(NetState ns) => ns.SendBuffer.CommitRead(ns.SendBuffer.ReadableBytes);

    private void Run(Action<NetState, PlayerMobile> test)
    {
        var ns = PacketTestUtilities.CreateTestNetState();

        try
        {
            test(ns, NewViewer(ns));
        }
        finally
        {
            ns.Mobile = null;
            ns.Dispose();
        }
    }

    [Theory]
    [InlineData(19, 20)]
    [InlineData(20, 19)]
    [InlineData(23, 24)]
    public void StepBeyondUpdateRange_SendsNothing(int fromDx, int toDx) => Run((ns, _) =>
    {
        var creature = NewCreatureAt(fromDx);
        ClearSent(ns);

        creature.SetLocation(new Point3D(_loc.X + toDx, _loc.Y, 0), false);

        Assert.Equal(0, Incoming(ns, creature));
        Assert.Equal(0, Removes(ns, creature));
    });

    [Fact]
    public void TeleportBeyondUpdateRange_SendsNothing() => Run((ns, _) =>
    {
        var creature = NewCreatureAt(20);
        ClearSent(ns);

        creature.SetLocation(new Point3D(_loc.X + 22, _loc.Y, 0), true);

        Assert.Equal(0, Incoming(ns, creature));
        Assert.Equal(0, Removes(ns, creature));
    });

    [Fact]
    public void StepOutOfUpdateRange_SendsOneRemove() => Run((ns, _) =>
    {
        var creature = NewCreatureAt(18);
        ClearSent(ns);

        creature.SetLocation(new Point3D(_loc.X + 19, _loc.Y, 0), false);

        Assert.Equal(0, Incoming(ns, creature));
        Assert.Equal(1, Removes(ns, creature));
    });

    [Fact]
    public void StepIntoUpdateRange_SendsOneIncoming() => Run((ns, _) =>
    {
        var creature = NewCreatureAt(19);
        ClearSent(ns);

        creature.SetLocation(new Point3D(_loc.X + 18, _loc.Y, 0), false);

        Assert.Equal(1, Incoming(ns, creature));
        Assert.Equal(0, Removes(ns, creature));
    });

    [Fact]
    public void TeleportWithinUpdateRange_ResendsIncoming() => Run((ns, _) =>
    {
        var creature = NewCreatureAt(5);
        ClearSent(ns);

        creature.SetLocation(new Point3D(_loc.X + 6, _loc.Y, 0), true);

        Assert.Equal(1, Incoming(ns, creature));
        Assert.Equal(0, Removes(ns, creature));
    });

    [Theory]
    [InlineData(10, 1)]
    [InlineData(20, 0)]
    public void HueChange_SendsIncomingOnlyWithinUpdateRange(int dx, int expected) => Run((ns, _) =>
    {
        var creature = NewCreatureAt(dx);
        ClearSent(ns);

        creature.Hue = 0x21;
        creature.ProcessDelta();

        Assert.Equal(expected, Incoming(ns, creature));
        Assert.Equal(expected, Removes(ns, creature));
    });

    [Theory]
    [InlineData(10, 1)]
    [InlineData(20, 0)]
    public void HidingAndRevealing_SendsOnlyWithinUpdateRange(int dx, int expected) => Run((ns, _) =>
    {
        var creature = NewCreatureAt(dx);
        ClearSent(ns);

        creature.Hidden = true;
        Assert.Equal(expected, Removes(ns, creature));

        creature.Hidden = false;
        Assert.Equal(expected, Incoming(ns, creature));
    });

    [Theory]
    [InlineData(10, 1)]
    [InlineData(20, 0)]
    public void SendIncomingPacket_SendsOnlyWithinUpdateRange(int dx, int expected) => Run((ns, _) =>
    {
        var creature = NewCreatureAt(dx);
        ClearSent(ns);

        creature.SendIncomingPacket();

        Assert.Equal(expected, Incoming(ns, creature));
    });

    // The horse's removal goes out at once, so the rider's mount equip must be in the same flush or an
    // event-driven client draws a frame with the horse gone and the rider on foot.
    [Fact]
    public void MountingAHorse_SendsTheEquipWithTheHorseRemoval() => Run((ns, viewer) =>
    {
        var horse = _harness.Track(new Horse());
        horse.MoveToWorld(new Point3D(_loc.X + 1, _loc.Y, 0), Map.Felucca);
        horse.ProcessDelta();
        ClearSent(ns);

        horse.Rider = viewer;

        var mountItem = viewer.FindItemOnLayer(Layer.Mount);
        Assert.NotNull(mountItem);
        Assert.Equal(1, Removes(ns, horse));
        Assert.Equal(1, CountSent(ns, 0x2E, 1, mountItem.Serial));
    });
}
