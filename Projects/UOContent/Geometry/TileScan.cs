using System;

namespace Server.Shapes;

/// <summary>
///     Walks the offsets of a filled or hollow square or circle, by X then Y. Each row's span is worked out once,
///     so the hole in a hollow shape is skipped instead of tested tile by tile.
/// </summary>
/// <remarks>
///     A tile is in a circle when its distance, rounded down, is between the two radii.
///     For whole numbers that is the same as inner² &lt;= x² + y² &lt; (outer + 1)².
/// </remarks>
internal struct TileScan
{
    private readonly bool _round;
    private readonly int _inner;
    private readonly int _outer;
    private readonly int _extent;

    private int _rowInner;
    private int _rowOuter;

    public int X { get; private set; }
    public int Y { get; private set; }

    private TileScan(bool round, int inner, int outer, int extent)
    {
        _round = round;
        _inner = inner;
        _outer = outer;
        _extent = extent;
        X = -extent - 1;
    }

    public static TileScan Square(int inner, int outer) =>
        new(false, inner, outer, outer);

    /// <param name="innerSquared">Smallest squared distance included.</param>
    /// <param name="outerSquared">First squared distance past the edge; must be above zero.</param>
    public static TileScan Circle(int innerSquared, int outerSquared) =>
        new(true, innerSquared, outerSquared, (int)Math.Sqrt(outerSquared - 1));

    public bool MoveNext()
    {
        if (Y < _rowOuter)
        {
            Y++;

            if (Y > -_rowInner && Y < _rowInner)
            {
                Y = _rowInner;
            }

            return true;
        }

        if (X >= _extent)
        {
            return false;
        }

        X++;

        if (_round)
        {
            var xSquared = X * X;
            var hole = _inner - xSquared;

            _rowOuter = (int)Math.Sqrt(_outer - 1 - xSquared);
            _rowInner = hole > 0 ? (int)Math.Sqrt(hole - 1) + 1 : 0;
        }
        else
        {
            _rowOuter = _outer;
            _rowInner = Math.Abs(X) == _extent ? 0 : _inner;
        }

        Y = -_rowOuter;
        return true;
    }
}
