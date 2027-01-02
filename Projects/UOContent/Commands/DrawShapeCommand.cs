using System;
using Server.Shapes;

namespace Server.Commands;

public static class DrawShapeCommand
{
    private const int EffectId = 0x37CC;
    private const int EffectDuration = 40;

    private const int DefaultTraceSize = 12;
    private const int MaxTraceSize = 24;

    // Nearby clients are sent one effect per point, and a shape's surface grows with the square of its size.
    private const int DefaultShapeSize = 4;
    private const int MaxShapeSize = 6;

    private const int TraceTicks = 20;
    private const int SweepSteps = 24;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(100);

    public static void Configure()
    {
        CommandSystem.Register("DrawShape", AccessLevel.GameMaster, DrawShape_OnCommand);
    }

    [Usage("DrawShape <shape> [size] [order]")]
    [Description(
        "Draws a shape around you with effects. " +
        "Flat traces: line, wedge, circle, diamond, spiral, helix, rose, burst. " +
        "3D shapes: plane, disc, ring, cube, cylinder, sphere, drawn in order: " +
        "up, down, out, in, north, south, east, west, sweep."
    )]
    internal static void DrawShape_OnCommand(CommandEventArgs e)
    {
        var from = e.Mobile;
        var size = e.GetInt32(1);

        if (from.Map == null)
        {
            return;
        }

        if (!TryTrace(from, e.GetString(0), size) && !TryShape(from, e.GetString(0), size, e.GetString(2)))
        {
            from.SendMessage("Usage: [DrawShape <shape> [size] [order]");
            from.SendMessage("Traces: line, wedge, circle, diamond, spiral, helix, rose, burst.");
            from.SendMessage("3D shapes: plane, disc, ring, cube, cylinder, sphere.");
            from.SendMessage("3D orders: up, down, out, in, north, south, east, west, sweep.");
        }
    }

    private static bool TryTrace(Mobile from, string name, int size)
    {
        size = size <= 0 ? DefaultTraceSize : Math.Min(size, MaxTraceSize);

        var center = new Point2D(from.Location);

        switch (name.ToLowerInvariant())
        {
            case "line":
                {
                    var end = from.Location;
                    Movement.Movement.Offset(from.Direction, ref end, size);
                    return Trace(from.Map, new Line2D(center, new Point2D(end)).GetEnumerator());
                }
            case "wedge":
                {
                    return Trace(from.Map, new Wedge2D(center, from.Direction, size).GetEnumerator());
                }
            case "circle":
                {
                    return Trace(from.Map, new Circle2D(center, size).GetEnumerator());
                }
            case "diamond":
                {
                    return Trace(from.Map, new Diamond2D(center, size).GetEnumerator());
                }
            case "spiral":
                {
                    return Trace(from.Map, new Spiral2D(center, size).GetEnumerator());
                }
            case "helix":
                {
                    return Trace(from.Map, new Helix2D(center, from.Direction, size).GetEnumerator());
                }
            case "rose":
                {
                    return Trace(from.Map, new Rose2D(center, size).GetEnumerator());
                }
            case "burst":
                {
                    return Trace(from.Map, new Burst2D(center, size).GetEnumerator());
                }
        }

        return false;
    }

    private static bool TryShape(Mobile from, string name, int size, string order)
    {
        size = size <= 0 ? DefaultShapeSize : Math.Min(size, MaxShapeSize);

        var ground = from.Location;

        // Lift the tall shapes so that they stand on the ground.
        var middle = new Point3D(ground.X, ground.Y, ground.Z + size * Shape3DEnumerator.LayerHeight);

        // All of a hollow sphere is the same distance from its center, so it would appear at once.
        var hollow = !order.InsensitiveEquals("out") && !order.InsensitiveEquals("in");

        return name.ToLowerInvariant() switch
        {
            "plane"    => Draw(from.Map, new Plane3D(ground, size), order),
            "disc"     => Draw(from.Map, new Disc3D(ground, size), order),
            "ring"     => Draw(from.Map, new Ring3D(ground, size / 2, size), order),
            "cube"     => Draw(from.Map, new Cube3D(middle, size, hollow), order),
            "cylinder" => Draw(from.Map, new Cylinder3D(middle, size, hollow), order),
            "sphere"   => Draw(from.Map, new Sphere3D(middle, size, hollow), order),
            _          => false
        };
    }

    private static bool Draw<TShape>(Map map, TShape shape, string order) where TShape : struct, IShape3D =>
        order.ToLowerInvariant() switch
        {
            "" or "up" => Draw(map, shape.DrawBy(new LayerOrder())),
            "down"     => Draw(map, shape.DrawBy(new LayerOrder().Reverse())),
            "out"      => Draw(map, shape.DrawBy(new DistanceOrder())),
            "in"       => Draw(map, shape.DrawBy(new DistanceOrder().Reverse())),
            "north"    => Draw(map, shape.DrawBy(new SideOrder(0, -1))),
            "south"    => Draw(map, shape.DrawBy(new SideOrder(0, 1))),
            "east"     => Draw(map, shape.DrawBy(new SideOrder(1, 0))),
            "west"     => Draw(map, shape.DrawBy(new SideOrder(-1, 0))),
            "sweep"    => Draw(map, shape.DrawBy(new SweepOrder(SweepSteps))),
            _          => false
        };

    private static bool Draw<TOrder>(Map map, ShapeDrawing<TOrder> drawing) where TOrder : struct, IDrawOrder
    {
        new DrawTimer<TOrder>(map, drawing).Start();
        return true;
    }

    private static bool Trace<TTiles>(Map map, TTiles tiles) where TTiles : struct, ITileEnumerator
    {
        new TraceTimer<TTiles>(map, tiles).Start();
        return true;
    }

    private static void Emit(Map map, Point3D p, int hue) =>
        Effects.SendLocationEffect(p, map, EffectId, EffectDuration, hue: hue);

    private sealed class TraceTimer<TTiles> : Timer where TTiles : struct, ITileEnumerator
    {
        private readonly Map _map;
        private readonly int _perTick;
        private TTiles _tiles;
        private int _hue;

        public TraceTimer(Map map, TTiles tiles) : base(TimeSpan.Zero, TickInterval)
        {
            _map = map;
            _tiles = tiles;

            var count = 0;
            while (tiles.MoveNext())
            {
                count++;
            }

            _perTick = (count + TraceTicks - 1) / TraceTicks;
        }

        protected override void OnTick()
        {
            for (var i = 0; i < _perTick; i++)
            {
                if (!_tiles.MoveNext())
                {
                    Stop();
                    return;
                }

                var tile = _tiles.Current;
                Emit(_map, new Point3D(tile.X, tile.Y, _map.GetAverageZ(tile.X, tile.Y)), ++_hue);
            }
        }
    }

    private sealed class DrawTimer<TOrder> : Timer where TOrder : struct, IDrawOrder
    {
        private readonly Map _map;
        private readonly ShapeDrawing<TOrder> _drawing;
        private int _step;

        public DrawTimer(Map map, ShapeDrawing<TOrder> drawing) : base(
            TimeSpan.Zero,
            TickInterval,
            drawing.LastStep - drawing.FirstStep + 1
        )
        {
            _map = map;
            _drawing = drawing;
            _step = drawing.FirstStep;
        }

        protected override void OnTick()
        {
            // Spread the steps across the bright hues, so that the order is easy to see.
            var hue = 2 + (_step - _drawing.FirstStep) * 5;

            foreach (var point in _drawing.GetStep(_step))
            {
                Emit(_map, point, hue);
            }

            _step++;
        }
    }
}
