using System;

namespace Server.Shapes;

// Each shape is a small value that lists its points as it is enumerated, without allocating:
//
//     foreach (Point3D point in new Sphere3D(center, 5, true))
//
// Use `shape with { Radius = 6 }` to change one. Points come out from the bottom layer up, then by X, then by Y.
// To draw a shape in another order, or a step at a time, see DrawOrder.cs.
// Every shape is an odd number of tiles across, so the center is always a tile.

/// <summary>A flat square.</summary>
public readonly record struct Plane3D(Point3D Center, int Radius, bool Hollow = false) : IShape3D
{
    public Shape3DEnumerator GetEnumerator() => Shape3DEnumerator.Flat(Center, Shape3DProfile.Square, Hollow ? Radius : 0, Radius);
}

/// <summary>A flat circle.</summary>
public readonly record struct Disc3D(Point3D Center, int Radius, bool Hollow = false) : IShape3D
{
    public Shape3DEnumerator GetEnumerator() => Shape3DEnumerator.Flat(Center, Shape3DProfile.Circle, Hollow ? Radius : 0, Radius);
}

/// <summary>A flat circle with a round hole.</summary>
public readonly record struct Ring3D(Point3D Center, int RadiusMin, int RadiusMax) : IShape3D
{
    public Ring3D(Point3D center, int radius)
        : this(center, radius, radius)
    {
    }

    public Shape3DEnumerator GetEnumerator()
    {
        return Shape3DEnumerator.Flat(
            Center,
            Shape3DProfile.Circle,
            Math.Min(RadiusMin, RadiusMax),
            Math.Max(RadiusMin, RadiusMax));
    }
}

/// <summary>A cube. A hollow one is closed on all six sides.</summary>
public readonly record struct Cube3D(Point3D Center, int Radius, bool Hollow = false) : IShape3D
{
    public Shape3DEnumerator GetEnumerator() => new Shape3DEnumerator(Center, Shape3DProfile.Square, Hollow ? Radius : 0, Radius, Radius, true);
}

/// <summary>
///     An upright cylinder. A hollow one is closed at both ends; without end caps it loses its top and bottom layers.
/// </summary>
public readonly record struct Cylinder3D(Point3D Center, int Radius, bool Hollow = false, bool EndCaps = true) : IShape3D
{
    public Shape3DEnumerator GetEnumerator()
    {
        var layers = Hollow && !EndCaps ? Radius - 1 : Radius;

        return new Shape3DEnumerator(Center, Shape3DProfile.Circle, Hollow ? Radius : 0, Radius, layers, true);
    }
}

/// <summary>A sphere. A hollow one is a closed shell.</summary>
public readonly record struct Sphere3D(Point3D Center, int Radius, bool Hollow = false) : IShape3D
{
    public Shape3DEnumerator GetEnumerator() => new Shape3DEnumerator(Center, Shape3DProfile.Sphere, Hollow ? Radius : 0, Radius, Radius, false);
}

internal enum Shape3DProfile
{
    Square,
    Circle,
    Sphere
}

public struct Shape3DEnumerator
{
    /// <summary>Z between one layer and the next.</summary>
    public const int LayerHeight = 5;

    private readonly Point3D _center;
    private readonly Shape3DProfile _profile;
    private readonly int _inner;
    private readonly int _outer;
    private readonly int _lastLayer;
    private readonly bool _solidEnds;

    private int _layer;
    private TileScan _scan;

    /// <param name="layers">Number of layers above, and below, the center.</param>
    /// <param name="solidEnds">Whether the layers at the full radius are filled in.</param>
    internal Shape3DEnumerator(
        Point3D center, Shape3DProfile profile, int inner, int outer, int layers, bool solidEnds)
    {
        _center = center;
        _profile = profile;
        _inner = Math.Max(0, inner);
        _outer = outer;
        _solidEnds = solidEnds;

        if (outer < 0 || layers < 0)
        {
            _layer = _lastLayer = 0;
        }
        else
        {
            _layer = -layers - 1;
            _lastLayer = layers;
        }
    }

    internal static Shape3DEnumerator Flat(Point3D center, Shape3DProfile profile, int inner, int outer) => new Shape3DEnumerator(center, profile, inner, outer, 0, false);

    /// <summary>Tiles from the center.</summary>
    internal readonly int X => _scan.X;

    /// <summary>Tiles from the center.</summary>
    internal readonly int Y => _scan.Y;

    /// <summary>Layers from the center.</summary>
    internal readonly int Layer => _layer;

    public readonly Point3D Current => new(
        _center.X + _scan.X,
        _center.Y + _scan.Y,
        _center.Z + _layer * LayerHeight
    );

    public bool MoveNext()
    {
        while (!_scan.MoveNext())
        {
            if (_layer >= _lastLayer)
            {
                return false;
            }

            _layer++;
            _scan = ScanLayer();
        }

        return true;
    }

    private readonly TileScan ScanLayer()
    {
        var inner = _solidEnds && Math.Abs(_layer) == _outer ? 0 : _inner;

        if (_profile == Shape3DProfile.Square)
        {
            return TileScan.Square(inner, _outer);
        }

        var drop = _profile == Shape3DProfile.Sphere ? _layer * _layer : 0;

        return TileScan.Circle(inner * inner - drop, (_outer + 1) * (_outer + 1) - drop);
    }
}
