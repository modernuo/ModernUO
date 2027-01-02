/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: Map.StaticTileEnumerator.cs                                     *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program.  If not, see <http://www.gnu.org/licenses/>. *
 *************************************************************************/

using System.Runtime.CompilerServices;
using Server.Items;

namespace Server;

public partial class Map
{
    public readonly ref struct StaticTileEnumerable
    {
        public static StaticTileEnumerable Empty
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new();
        }

        private readonly Map _map;
        private readonly Point2D _location;
        private readonly bool _includeStatics;
        private readonly bool _includeMultis;
        private readonly bool _seasonal;

        /// <param name="seasonal">Map statics have the graphic the season shows, which decides what blocks; false: the map's.</param>
        public StaticTileEnumerable(
            Map map, Point2D loc, bool includeStatics = true, bool includeMultis = true, bool seasonal = true
        )
        {
            _seasonal = seasonal;
            _map = map;
            _location = loc;
            _includeStatics = includeStatics;
            _includeMultis = includeMultis;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public StaticTileEnumerator GetEnumerator() =>
            new(_map, _location, _includeStatics, _includeMultis, _seasonal);
    }

    public ref struct StaticTileEnumerator
    {
        private readonly Map _map;
        private readonly Point2D _point;

        private StaticTile[] _tiles;
        private MultiSectorEnumerator<BaseMulti> _multis;
        private BaseMulti _currentMulti;
        private readonly ushort[] _blocking;

        private int _index;
        private int _end;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public StaticTileEnumerator(Map map, Point2D p, bool includeStatics, bool includeMultis, bool seasonal = true)
        {
            _map = map;
            _point = p;

            if (_map == null)
            {
                return;
            }

            if (includeStatics)
            {
                _tiles = map.Tiles.GetStaticCell(p.X, p.Y, out var start, out _end);
                _index = start - 1;
                _blocking = seasonal ? SeasonalStatics.GetBlocking(map.Season, p.X) : null;
            }

            _multis = includeMultis
                ? _map.GetMultisInSector(p).GetEnumerator()
                : MultiSectorEnumerable<BaseMulti>.Empty.GetEnumerator();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool SetMulti()
        {
            ref var multis = ref _multis;
            ref readonly var p = ref _point;

            while (multis.MoveNext())
            {
                var multi = multis.Current;
                _currentMulti = multi;
                var components = multi!.Components;
                var location = multi!.Location;

                var offsetX = p.X - location.X - components.Min.X;
                var offsetY = p.Y - location.Y - components.Min.Y;

                if (offsetX >= 0 && offsetY >= 0 && offsetX < components.Width && offsetY < components.Height)
                {
                    _tiles = multi.Components.Tiles[offsetX][offsetY];
                    _index = -1;
                    _end = _tiles.Length;

                    // A multi can have no tile at this cell; later multis in the sector still may
                    if (SetTile())
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool SetTile() => _tiles != null && ++_index < _end;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext() => _map != null && (SetTile() || SetMulti());

        public StaticTile Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (_currentMulti == null)
                {
                    var current = _tiles[_index];
                    if (_blocking != null && current.m_ID < _blocking.Length)
                    {
                        current.m_ID = _blocking[current.m_ID];
                    }

                    return current;
                }

                var location = _currentMulti.Location;
                ref readonly var tile = ref _tiles[_index];
                return new StaticTile
                {
                    m_ID = tile.m_ID,
                    X = tile.m_X,
                    Y = tile.m_Y,
                    Z = tile.m_Z + location.Z,
                    m_Hue = tile.m_Hue
                };
            }
        }
    }
}
