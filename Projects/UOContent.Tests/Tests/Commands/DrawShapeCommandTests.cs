using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Commands;
using Server.Mobiles;
using Server.Network;
using Server.Shapes;
using Server.Tests;
using Server.Tests.Network;
using Xunit;

namespace UOContent.Tests.Commands;

[Collection("Sequential UOContent Tests")]
public class DrawShapeCommandTests : IDisposable
{
    private const int EffectPacket = 0xC0;

    private readonly NetState _ns;
    private readonly PlayerMobile _gm;

    public DrawShapeCommandTests()
    {
        _ns = PacketTestUtilities.CreateTestNetState();
        _gm = new PlayerMobile { Player = true, Body = 400, AccessLevel = AccessLevel.GameMaster };
        _gm.MoveToWorld(new Point3D(1000, 1000, 0), Map.Felucca);
        _ns.Mobile = _gm;
        _gm.NetState = _ns;
    }

    public void Dispose()
    {
        _gm.NetState = null;
        _ns.Mobile = null;
        _ns.Dispose();
        _gm.Delete();
    }

    // Runs the command to the end and returns where its effects appeared, in order.
    private List<Point3D> Run(params string[] args)
    {
        using var scope = new TimerWheelScope();
        var effects = new List<Point3D>();

        Drain();
        DrawShapeCommand.DrawShape_OnCommand(new CommandEventArgs(_gm, "DrawShape", string.Join(' ', args), args));

        for (var i = 0; i < 100; i++)
        {
            TimerWheelScope.RunFor(100);
            effects.AddRange(Drain());
        }

        return effects;
    }

    private List<Point3D> Drain()
    {
        var effects = new List<Point3D>();
        var span = _ns.SendBuffer.GetReadSpan();

        for (var i = 0; i + OutgoingEffectPackets.HuedEffectLength <= span.Length;)
        {
            if (span[i] != EffectPacket)
            {
                i++;
                continue;
            }

            effects.Add(
                new Point3D(
                    BinaryPrimitives.ReadInt16BigEndian(span[(i + 12)..]),
                    BinaryPrimitives.ReadInt16BigEndian(span[(i + 14)..]),
                    (sbyte)span[i + 16]
                )
            );

            i += OutgoingEffectPackets.HuedEffectLength;
        }

        _ns.SendBuffer.CommitRead(_ns.SendBuffer.ReadableBytes);
        return effects;
    }

    [Theory]
    [InlineData("line")]
    [InlineData("wedge")]
    [InlineData("circle")]
    [InlineData("diamond")]
    [InlineData("spiral")]
    [InlineData("helix")]
    [InlineData("rose")]
    [InlineData("burst")]
    [InlineData("plane")]
    [InlineData("disc")]
    [InlineData("ring")]
    [InlineData("cube")]
    [InlineData("cylinder")]
    [InlineData("Sphere")]
    public void EveryShape_Draws(string shape) => Assert.NotEmpty(Run(shape));

    [Fact]
    public void Trace_DrawsEveryTileInOrder()
    {
        var expected = new List<Point2D>();

        foreach (var tile in new Spiral2D(new Point2D(_gm.Location), 5))
        {
            expected.Add(tile);
        }

        Assert.Equal(expected, Run("spiral", "5").Select(p => new Point2D(p)));
    }

    [Theory]
    [InlineData("up")]
    [InlineData("down")]
    [InlineData("out")]
    [InlineData("in")]
    [InlineData("north")]
    [InlineData("south")]
    [InlineData("east")]
    [InlineData("west")]
    [InlineData("sweep")]
    public void EveryOrder_DrawsTheWholeShape(string order)
    {
        var expected = new HashSet<Point3D>();

        foreach (var point in new Sphere3D(new Point3D(1000, 1000, _gm.Z + 10), 2, order is not ("out" or "in")))
        {
            expected.Add(point);
        }

        var drawn = Run("sphere", "2", order);

        Assert.Equal(expected.Count, drawn.Count);
        Assert.Equal(expected, drawn.ToHashSet());

        if (order is "up" or "down")
        {
            var heights = drawn.Select(p => p.Z).ToList();
            Assert.Equal(order == "up" ? heights.Order() : heights.OrderDescending(), heights);
        }
    }

    [Fact]
    public void UnknownShapeOrOrder_DrawsNothing()
    {
        Assert.Empty(Run("teapot"));
        Assert.Empty(Run("sphere", "3", "sideways"));
    }
}
