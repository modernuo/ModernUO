// Shapes that follow a path, so drawing them a few tiles at a time looks like a pen tracing them.
// Spiritual successor to Joe Kraska's 2006 "Searches" lookup tables, worked out as they go instead of looked up.

using System;
using static Server.Movement.Movement;

namespace Server.Shapes;

/// <summary>
///     A 90-degree cone opening in a direction, from the nearest row to the farthest. The center is left out.
/// </summary>
public readonly record struct Wedge2D(Point2D Center, Direction Facing, int Range)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private readonly int _range;
        private readonly int _forwardX;
        private readonly int _forwardY;

        private int _row;
        private int _side;

        internal Enumerator(Wedge2D wedge)
        {
            _center = wedge.Center;
            _range = wedge.Range;
            Offset(wedge.Facing, ref _forwardX, ref _forwardY);
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            while (true)
            {
                if (++_side > _row)
                {
                    if (_row >= _range)
                    {
                        return false;
                    }

                    _row++;
                    _side = -_row;
                }

                int x;
                int y;

                if (_forwardX != 0 && _forwardY != 0)
                {
                    // A diagonal cone is a quarter of the map, and each row is the corner of a square.
                    x = _forwardX * Math.Min(_row, _row - _side);
                    y = _forwardY * Math.Min(_row, _row + _side);
                }
                else
                {
                    x = _forwardX * _row - _forwardY * _side;
                    y = _forwardY * _row + _forwardX * _side;
                }

                if (x * x + y * y <= _range * _range)
                {
                    Current = new Point2D(_center.X + x, _center.Y + y);
                    return true;
                }
            }
        }
    }
}

/// <summary>
///     The outline of a circle, one tile thick, traced once around from due east toward the south.
/// </summary>
public readonly record struct Circle2D(Point2D Center, int Radius)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private readonly int _radius;
        private readonly int _quarters;
        private readonly int _firstHalf; // tiles of each quarter before its diagonal
        private readonly int _perQuarter;

        private int _quarter;
        private int _index;

        internal Enumerator(Circle2D circle)
        {
            _center = circle.Center;
            _radius = circle.Radius;
            _index = -1;

            if (_radius <= 0)
            {
                _quarters = _radius == 0 ? 1 : 0;
                _firstHalf = 1;
                _perQuarter = 1;
                return;
            }

            var diagonal = Math.Min(_radius, (int)(_radius * 0.7072) + 1);

            while (Across(diagonal) < diagonal)
            {
                diagonal--;
            }

            _quarters = 4;
            _firstHalf = diagonal + 1;

            // The second half mirrors the first, without the axis tile, which starts the next quarter,
            // or the diagonal tile when both halves share it.
            _perQuarter = _firstHalf + (Across(diagonal) == diagonal ? diagonal - 1 : diagonal);
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            if (_quarter >= _quarters)
            {
                return false;
            }

            if (++_index >= _perQuarter)
            {
                _index = 0;

                if (++_quarter >= _quarters)
                {
                    return false;
                }
            }

            int x;
            int y;

            if (_index < _firstHalf)
            {
                x = Across(_index);
                y = _index;
            }
            else
            {
                x = _perQuarter - _index;
                y = Across(x);
            }

            Current = Quarters.Turn(_center, x, y, _quarter);
            return true;
        }

        private readonly int Across(int along) =>
            (int)Math.Round(Math.Sqrt(_radius * _radius - along * along));
    }
}

/// <summary>
///     The outline of a diamond, traced once around from due east toward the south.
/// </summary>
public readonly record struct Diamond2D(Point2D Center, int Radius)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly int _radius;

        private int _x;
        private int _y;
        private int _stepX;
        private int _stepY;
        private int _edgeLeft;
        private int _left;

        internal Enumerator(Diamond2D diamond)
        {
            _radius = diamond.Radius;
            _left = _radius == 0 ? 1 : _radius * 4;

            // One step before due east, on the edge that ends there.
            _stepX = _radius == 0 ? 0 : 1;
            _stepY = _stepX;
            _x = diamond.Center.X + _radius - _stepX;
            _y = diamond.Center.Y - _stepY;
            _edgeLeft = 1;
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            if (_left <= 0)
            {
                return false;
            }

            _left--;
            _x += _stepX;
            _y += _stepY;
            Current = new Point2D(_x, _y);

            if (--_edgeLeft == 0)
            {
                var stepX = -_stepY;
                _stepY = _stepX;
                _stepX = stepX;
                _edgeLeft = _radius;
            }

            return true;
        }
    }
}

/// <summary>
///     A square spiral winding outward to the given range, heading east first. The center is left out.
/// </summary>
public readonly record struct Spiral2D(Point2D Center, int Range)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private int _x;
        private int _y;
        private int _stepX;
        private int _stepY;
        private int _leg;
        private int _legLeft;
        private int _left;

        internal Enumerator(Spiral2D spiral)
        {
            var width = Math.Max(0, spiral.Range) * 2 + 1;

            _x = spiral.Center.X;
            _y = spiral.Center.Y;
            _stepX = 1;
            _legLeft = 1;
            _left = width * width - 1;
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            if (_left <= 0)
            {
                return false;
            }

            _left--;
            _x += _stepX;
            _y += _stepY;
            Current = new Point2D(_x, _y);

            if (--_legLeft == 0)
            {
                var stepX = _stepY;
                _stepY = -_stepX;
                _stepX = stepX;

                // Legs grow in pairs: 1, 1, 2, 2, 3, 3...
                _legLeft = ++_leg / 2 + 1;
            }

            return true;
        }
    }
}

/// <summary>
///     Two strands weaving around each other in a direction, like DNA. The center is left out.
/// </summary>
/// <param name="Amplitude">How far the strands swing to each side, in tiles.</param>
/// <param name="Wavelength">Tiles for a strand to swing both ways and come back. The strands cross twice in that time.</param>
public readonly record struct Helix2D(
    Point2D Center, Direction Facing, int Range, double Amplitude = 3.0, double Wavelength = 8.0
)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private readonly int _range;
        private readonly int _forwardX;
        private readonly int _forwardY;
        private readonly double _amplitude;
        private readonly double _frequency;

        private int _distance;
        private int _swing;
        private bool _mirror;

        internal Enumerator(Helix2D helix)
        {
            _center = helix.Center;
            _range = helix.Range;
            _amplitude = helix.Amplitude;
            _frequency = helix.Wavelength <= 0 ? 0 : 2 * Math.PI / helix.Wavelength;
            Offset(helix.Facing, ref _forwardX, ref _forwardY);
        }

        public readonly Point2D Current => new(
            _center.X + _forwardX * _distance - _forwardY * _swing,
            _center.Y + _forwardY * _distance + _forwardX * _swing
        );

        public bool MoveNext()
        {
            if (_mirror)
            {
                _mirror = false;
                _swing = -_swing;
                return true;
            }

            if (_distance >= _range)
            {
                return false;
            }

            _distance++;
            _swing = (int)Math.Round(_amplitude * Math.Sin(_distance * _frequency));

            // The strands share a tile where they cross.
            _mirror = _swing != 0;
            return true;
        }
    }
}

/// <summary>
///     A flower drawn petal by petal. An odd count gives that many petals, an even count twice as many.
/// </summary>
public readonly record struct Rose2D(Point2D Center, int Radius, int Petals = 4)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private readonly int _radius;
        private readonly int _petals;
        private readonly int _steps;
        private readonly double _stepAngle;

        private int _step;
        private int _x;
        private int _y;

        internal Enumerator(Rose2D rose)
        {
            _center = rose.Center;
            _radius = rose.Radius;
            _petals = Math.Abs(rose.Petals);
            _step = -1;

            if (_radius < 0)
            {
                return;
            }

            // An odd rose closes after half a turn and would then draw over itself.
            var sweep = _petals % 2 == 1 ? Math.PI : 2 * Math.PI;

            // The pen moves at most radius * petals tiles per radian, so this never skips a tile.
            _steps = Math.Max(1, (int)Math.Ceiling(sweep * _radius * Math.Max(1, _petals)));
            _stepAngle = sweep / _steps;
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            while (_step + 1 < _steps)
            {
                _step++;

                var angle = _step * _stepAngle;
                var distance = _radius * Math.Cos(_petals * angle);
                var x = (int)Math.Round(distance * Math.Cos(angle));
                var y = (int)Math.Round(distance * Math.Sin(angle));

                // Many steps land on the same tile, and the last ones land back on the first tile.
                if (_step > 0 && (x == _x && y == _y || x == _radius && y == 0))
                {
                    continue;
                }

                _x = x;
                _y = y;
                Current = new Point2D(_center.X + x, _center.Y + y);
                return true;
            }

            return false;
        }
    }
}

/// <summary>
///     Evenly spaced spokes growing outward together. The center is left out.
/// </summary>
public readonly record struct Burst2D(Point2D Center, int Range, int Spokes = 8)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private readonly int _range;
        private readonly int _spokes;
        private readonly double _spokeAngle;

        private int _distance;
        private int _spoke;
        private int _x;
        private int _y;

        internal Enumerator(Burst2D burst)
        {
            _center = burst.Center;
            _range = burst.Spokes > 0 ? burst.Range : 0;
            _spokes = burst.Spokes;
            _spokeAngle = _range > 0 ? 2 * Math.PI / _spokes : 0;
            _spoke = _spokes;
        }

        public Point2D Current { get; private set; }

        public bool MoveNext()
        {
            while (true)
            {
                if (++_spoke >= _spokes)
                {
                    if (_distance >= _range)
                    {
                        return false;
                    }

                    _distance++;
                    _spoke = 0;
                }

                var angle = _spoke * _spokeAngle;
                var x = (int)Math.Round(_distance * Math.Cos(angle));
                var y = (int)Math.Round(_distance * Math.Sin(angle));

                // Near the center, neighboring spokes share tiles, and the last one can reach back to the first.
                if (_spoke > 0 && (x == _x && y == _y || x == _distance && y == 0))
                {
                    continue;
                }

                _x = x;
                _y = y;
                Current = new Point2D(_center.X + x, _center.Y + y);
                return true;
            }
        }
    }
}

internal static class Quarters
{
    public static Point2D Turn(Point2D center, int x, int y, int quarters) => quarters switch
    {
        0 => new Point2D(center.X + x, center.Y + y),
        1 => new Point2D(center.X - y, center.Y + x),
        2 => new Point2D(center.X - x, center.Y - y),
        _ => new Point2D(center.X + y, center.Y - x)
    };
}
