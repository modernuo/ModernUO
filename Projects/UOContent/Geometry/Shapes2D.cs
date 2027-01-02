using System;

namespace Server.Shapes;

// Each 2D shape is a small value that lists its tiles as it is enumerated, without allocating.

/// <summary>
///     Lets one timer or effect play any 2D shape without boxing its enumerator.
/// </summary>
public interface ITileEnumerator
{
    Point2D Current { get; }

    bool MoveNext();
}

/// <summary>
///     Every tile whose distance from the center, rounded down, is between the two radii.
///     Use an inner radius of 0 for a filled disc.
/// </summary>
public readonly record struct Ring2D(Point2D Center, int RadiusMin, int RadiusMax)
{
    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly Point2D _center;
        private TileScan _scan;

        internal Enumerator(Ring2D ring)
        {
            var inner = Math.Max(0, Math.Min(ring.RadiusMin, ring.RadiusMax));
            var outer = Math.Max(ring.RadiusMin, ring.RadiusMax);

            _center = ring.Center;
            _scan = outer < 0 ? default : TileScan.Circle(inner * inner, (outer + 1) * (outer + 1));
        }

        public readonly Point2D Current => new(_center.X + _scan.X, _center.Y + _scan.Y);

        public bool MoveNext() => _scan.MoveNext();
    }
}

/// <summary>
///     A Bresenham line, both ends included, in order from start to end. A line covers the same tiles in either
///     direction.
/// </summary>
public readonly record struct Line2D(Point2D Start, Point2D End)
{
    public int Count => Math.Max(Math.Abs(End.X - Start.X), Math.Abs(End.Y - Start.Y)) + 1;

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator : ITileEnumerator
    {
        private readonly int _stepX;
        private readonly int _stepY;
        private readonly int _long;
        private readonly int _short;
        private readonly bool _steep;

        private int _x;
        private int _y;
        private int _error;
        private int _left;

        internal Enumerator(Line2D line)
        {
            var deltaX = line.End.X - line.Start.X;
            var deltaY = line.End.Y - line.Start.Y;

            _stepX = Math.Sign(deltaX);
            _stepY = Math.Sign(deltaY);
            _steep = Math.Abs(deltaY) > Math.Abs(deltaX);
            _long = Math.Abs(_steep ? deltaY : deltaX);
            _short = Math.Abs(_steep ? deltaX : deltaY);

            // Ties round the same way from both ends, so a line and its reverse cover the same tiles.
            var backward = (_steep ? deltaY : deltaX) < 0;

            _error = backward ? _long / 2 : _long - 1 - _long / 2;
            _left = _long + 1;
            _x = line.Start.X;
            _y = line.Start.Y;
        }

        public readonly Point2D Current => new(_x, _y);

        public bool MoveNext()
        {
            if (_left <= 0)
            {
                return false;
            }

            if (_left-- > _long)
            {
                return true;
            }

            _error += _short;

            var sidestep = _error >= _long;

            if (sidestep)
            {
                _error -= _long;
            }

            if (sidestep || !_steep)
            {
                _x += _stepX;
            }

            if (sidestep || _steep)
            {
                _y += _stepY;
            }

            return true;
        }
    }
}
