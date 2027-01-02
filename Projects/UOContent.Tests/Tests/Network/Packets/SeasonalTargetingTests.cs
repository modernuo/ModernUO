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
    [InlineData(4, 0x0CE9, 0x0ED7, true)]  // a sapling shown as a gravestone
    [InlineData(4, 0x0CE9, 0x0CE9, false)] // not what the client shows
    [InlineData(1, 0x0CE9, 0x0CE9, true)]
    [InlineData(1, 0x0CE9, 0x0ED7, false)]
    [InlineData(2, 0x0CCE, 0x0CCF, true)]  // leaves; the tests have no client version, so the list before 7.0.114
    [InlineData(3, 0x0CE9, 0x0CE9, true)]
    public void TargetIsTheGraphicTheSeasonShows(int season, int onMap, int sent, bool valid)
    {
        using var terrain = TestTerrain.Scope();
        TestTerrain.ClearStatics(X, Y);
        TestTerrain.AddStatic(X, Y, (ushort)onMap, 0);

        var hit = Send(season, sent, out var canceled);

        Assert.Equal(valid ? sent : 0, hit?.ItemID ?? 0);
        Assert.Equal(!valid, canceled);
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
