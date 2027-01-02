using System.Buffers;
using Server.Network;
using Server.Targeting;
using Server.Tests.Network;
using Server.Tests.Terrain;
using Xunit;

namespace Server.Tests;

[Collection("Sequential UOContent Tests")]
public class SeasonalTargetingTests
{
    private const int X = 1203;
    private const int Y = 1205;

    private sealed class RecordingTarget() : Target(-1, true, TargetFlags.None)
    {
        public StaticTarget Hit;
        public bool Canceled;

        protected override void OnTarget(Mobile from, object targeted) => Hit = targeted as StaticTarget;

        protected override void OnTargetCancel(Mobile from, TargetCancelType cancelType) => Canceled = true;
    }

    [Theory]
    [InlineData(2, 0x0CCE, 0x0CCF, 0x0CCE)] // leaves, sent as fall shows them
    [InlineData(2, 0x0CCE, 0x0CCE, 0x0CCE)] // the map's own graphic is always accepted
    [InlineData(4, 0x0CE9, 0x0ED7, 0x0CE9)] // a sapling shown as a gravestone
    [InlineData(1, 0x0CCE, 0x0CCF, 0)]      // summer shows no other graphic
    [InlineData(2, 0x0CCE, 0x0CCD, 0)]      // not what fall shows
    public void TargetIsTheMapsStatic(int season, int onMap, int sent, int expected)
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.ClearStatics(X, Y);
        TestTerrain.AddStatic(X, Y, (ushort)onMap, 0);

        var hit = Send(season, sent, out var canceled);

        Assert.Equal(expected, hit?.ItemID ?? 0);
        Assert.Equal(expected == 0, canceled);
    }

    [Fact]
    public void ExactGraphicWinsOverTheSeasons()
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.ClearStatics(X, Y);
        TestTerrain.AddStatic(X, Y, 0x0CCE, 0); // shown as 0x0CCF in fall
        TestTerrain.AddStatic(X, Y, 0x0CCF, 0);

        Assert.Equal(0x0CCF, Send(2, 0x0CCF, out _).ItemID);
    }

    private static StaticTarget Send(int season, int graphic, out bool canceled)
    {
        var map = Map.Felucca;
        var oldSeason = map.Season;
        map.Season = season;

        using var ns = PacketTestUtilities.CreateTestNetState();
        var from = new Mobile((Serial)0x1);
        from.DefaultMobileInit();

        try
        {
            from.MoveToWorld(new Point3D(X + 1, Y, 0), map);
            ns.Mobile = from;
            var target = new RecordingTarget { CheckLOS = false };
            from.Target = target;

            var writer = new SpanWriter(stackalloc byte[18]);
            writer.Write((byte)1);
            writer.Write(target.TargetID);
            writer.Write((byte)0);
            writer.Write(0);
            writer.Write((short)X);
            writer.Write((short)Y);
            writer.Write((byte)0);
            writer.Write((sbyte)0);
            writer.Write((ushort)graphic);

            IncomingTargetingPackets.TargetResponse(ns, new SpanReader(writer.Span));

            canceled = target.Canceled;
            return target.Hit;
        }
        finally
        {
            ns.Mobile = null;
            from.Delete();
            map.Season = oldSeason;
        }
    }
}
