using System;

namespace Server.Shapes;

/// <summary>
///     Decides when each point of a shape is drawn. Implement it on a struct to add a new order.
/// </summary>
public interface IDrawOrder
{
    /// <summary>
    ///     The step a point is drawn on. Lower steps come first, points with the same step are drawn together, and steps
    ///     may be negative. The result must depend only on the arguments.
    /// </summary>
    /// <param name="x">Tiles from the center, east being positive.</param>
    /// <param name="y">Tiles from the center, south being positive.</param>
    /// <param name="layer">Layers from the center, up being positive.</param>
    int GetStep(int x, int y, int layer);
}

/// <summary>Bottom layer to top layer.</summary>
public readonly struct LayerOrder : IDrawOrder
{
    public int GetStep(int x, int y, int layer) => layer;
}

/// <summary>
///     From one side to the other. (1, 0) goes west to east, (0, 1) north to south, and (1, 1) corner to corner.
/// </summary>
public readonly record struct SideOrder(int TowardX, int TowardY) : IDrawOrder
{
    public int GetStep(int x, int y, int layer) => x * TowardX + y * TowardY;
}

/// <summary>From the center outward, in shells.</summary>
public readonly struct DistanceOrder : IDrawOrder
{
    public int GetStep(int x, int y, int layer) => (int)Math.Sqrt(x * x + y * y + layer * layer);
}

/// <summary>
///     Around the center like a clock hand, starting from north, clockwise as seen on the map.
/// </summary>
public readonly record struct SweepOrder(int Steps) : IDrawOrder
{
    public int GetStep(int x, int y, int layer)
    {
        var turn = Math.Atan2(x, -y) / (2 * Math.PI);

        if (turn < 0)
        {
            turn++;
        }

        return Math.Min((int)(turn * Steps), Steps - 1);
    }
}

/// <summary>Another order, backward: top down, outside in, and so on.</summary>
public readonly record struct ReverseOrder<TOrder>(TOrder Order) : IDrawOrder where TOrder : struct, IDrawOrder
{
    public int GetStep(int x, int y, int layer) => -Order.GetStep(x, y, layer);
}

public interface IShape3D
{
    Shape3DEnumerator GetEnumerator();
}

public static class DrawOrders
{
    public static ShapeDrawing<TOrder> DrawBy<TShape, TOrder>(this TShape shape, TOrder order)
        where TShape : struct, IShape3D
        where TOrder : struct, IDrawOrder
    {
        return new ShapeDrawing<TOrder>(shape.GetEnumerator(), order);
    }

    public static ReverseOrder<TOrder> Reverse<TOrder>(this TOrder order)
        where TOrder : struct, IDrawOrder
    {
        return new ReverseOrder<TOrder>(order);
    }
}

/// <summary>
///     A shape split into steps, to be drawn one at a time:
///     <code>
///     ShapeDrawing&lt;DistanceOrder&gt; drawing = new Sphere3D(center, 5).DrawBy(new DistanceOrder());
///
///     for (int step = drawing.FirstStep; step &lt;= drawing.LastStep; step++)
///     {
///         foreach (Point3D point in drawing.GetStep(step))
///     </code>
/// </summary>
/// <remarks>
///     It holds no list of points, so it can sit in a timer between steps without allocating or needing to be disposed.
///     In exchange, every step walks the whole shape and skips the points that belong to other steps.
/// </remarks>
public readonly struct ShapeDrawing<TOrder> where TOrder : struct, IDrawOrder
{
    private readonly Shape3DEnumerator _shape;
    private readonly TOrder _order;

    public int FirstStep { get; }

    /// <summary>Below <see cref="FirstStep" /> when the shape is empty.</summary>
    public int LastStep { get; }

    internal ShapeDrawing(Shape3DEnumerator shape, TOrder order)
    {
        _shape = shape;
        _order = order;

        var first = int.MaxValue;
        var last = int.MinValue;

        while (shape.MoveNext())
        {
            var step = order.GetStep(shape.X, shape.Y, shape.Layer);

            first = Math.Min(first, step);
            last = Math.Max(last, step);
        }

        FirstStep = first <= last ? first : 0;
        LastStep = first <= last ? last : -1;
    }

    public StepPoints GetStep(int step) => new StepPoints(_shape, _order, step);

    public struct StepPoints
    {
        private readonly TOrder _order;
        private readonly int _step;
        private Shape3DEnumerator _shape;

        internal StepPoints(Shape3DEnumerator shape, TOrder order, int step)
        {
            _shape = shape;
            _order = order;
            _step = step;
        }

        public readonly Point3D Current => _shape.Current;

        public readonly StepPoints GetEnumerator() => this;

        public bool MoveNext()
        {
            while (_shape.MoveNext())
            {
                if (_order.GetStep(_shape.X, _shape.Y, _shape.Layer) == _step)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
