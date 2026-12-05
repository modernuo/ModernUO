/*************************************************************************
 * ModernUO                                                              *
 * Copyright 2019-2026 - ModernUO Development Team                       *
 * Email: hi@modernuo.com                                                *
 * File: AIGroupMovement.cs                                              *
 *                                                                       *
 * This program is free software: you can redistribute it and/or modify  *
 * it under the terms of the GNU General Public License as published by  *
 * the Free Software Foundation, either version 3 of the License, or     *
 * (at your option) any later version.                                   *
 *                                                                       *
 * You should have received a copy of the GNU General Public License     *
 * along with this program. If not, see <http://www.gnu.org/licenses/>.  *
 ************************************************************************/

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Server.Collections;

namespace Server.Mobiles;

public abstract partial class BaseAI
{
    private readonly record struct Reservation(Point3D Position, Mobile Target, long Tick);

    // Sparse: only creatures in group movement within the last ReservationLifetime hold an entry, so
    // the table lives here rather than as fields on every BaseAI. An entry counts only while fresh and
    // naming the same target; the periodic prune and OnAfterDelete are what remove it.
    private const int ReservationLifetime = 1000;

    private static readonly Dictionary<BaseCreature, Reservation> _reservations = new();
    private static long _nextReservationPrune = Core.TickCount;

    internal static void ReleaseReservation(BaseCreature creature) => _reservations.Remove(creature);

    private static void PruneReservations()
    {
        var now = Core.TickCount;

        if (now - _nextReservationPrune < 0)
        {
            return;
        }

        _nextReservationPrune = now + ReservationLifetime;

        foreach (var (creature, reservation) in _reservations)
        {
            if (creature.Deleted || now - reservation.Tick >= ReservationLifetime)
            {
                _reservations.Remove(creature);
            }
        }
    }

    private static PooledRefList<Point3D> GetAllyReservations(scoped ref PooledRefList<BaseCreature> allies, Mobile target)
    {
        var reserved = PooledRefList<Point3D>.Create();

        if (_reservations.Count == 0)
        {
            return reserved;
        }

        var now = Core.TickCount;

        for (var i = 0; i < allies.Count; i++)
        {
            if (_reservations.TryGetValue(allies[i], out var reservation) && reservation.Target == target &&
                now - reservation.Tick < ReservationLifetime)
            {
                reserved.Add(reservation.Position);
            }
        }

        return reserved;
    }

    /// <summary>
    /// Crowding refinement for the final approach: engages only near the target when allies
    /// contest the ring, so creatures spread instead of stacking. Chasing any real distance
    /// always uses the pathfinding approach primitive.
    /// </summary>
    private bool UseGroupMovement(Mobile target, int range) =>
        Mobile.Combatant == target
        && !Mobile.Controlled
        && Mobile.InRange(target, range + 2)
        && CountCrowdingAllies(target, range) > 0;

    private int CountCrowdingAllies(Mobile target, int range)
    {
        var crowding = 0;

        foreach (var m in target.GetMobilesInRange(range + 1))
        {
            if (m != Mobile && m.Combatant == target && m is BaseCreature { Controlled: false } bc
                && bc.Team == Mobile.Team)
            {
                crowding++;
            }
        }

        return crowding;
    }

    public static bool MoveToWithGroup(BaseAI ai, Mobile target, int range)
    {
        PruneReservations();

        var mobile = ai.Mobile;
        var allies = ai.GetNearbyAllies(target);
        var reserved = GetAllyReservations(ref allies, target);
        var optimalPosition = ai.CalculateOptimalPosition(target, ref allies, ref reserved, range);
        try
        {
            if (optimalPosition == Point3D.Zero)
            {
                _reservations.Remove(mobile);
                return ai.MoveToWithCollisionAvoidance(target, range);
            }

            _reservations[mobile] = new Reservation(optimalPosition, target, Core.TickCount);

            var direction = mobile.GetDirectionTo(optimalPosition);

            if (Utility.Random(3) == 0)
            {
                direction = GetAdjustedDirection(direction);
            }

            var res = ai.DoMoveImpl(direction, true);

            if (res is MoveResult.Success or MoveResult.BadState)
            {
                return true;
            }

            // A blocked or wall-slid step is not progress — route around the obstacle.
            return ai.ApproachTarget(target, range);
        }
        finally
        {
            reserved.Dispose();
            allies.Dispose();
        }
    }

    private PooledRefList<BaseCreature> GetNearbyAllies(Mobile target)
    {
        var allies = PooledRefList<BaseCreature>.Create();

        foreach (var m in Mobile.GetMobilesInRange(8))
        {
            if (m != Mobile && m.Combatant == target && m is BaseCreature { Controlled: false } bc
                && bc.Team == Mobile.Team)
            {
                allies.Add(bc);
            }
        }

        return allies;
    }

    private Point3D CalculateOptimalPosition(
        Mobile target, ref PooledRefList<BaseCreature> allies, ref PooledRefList<Point3D> reserved, int range
    )
    {
        var targetLoc = target.Location;
        var bestPosition = Point3D.Zero;
        var bestScore = -1.0;

        for (var x = -range; x <= range; x++)
        {
            for (var y = -range; y <= range; y++)
            {
                if (Math.Abs(x) + Math.Abs(y) != range)
                {
                    continue;
                }

                var testLoc = new Point3D(targetLoc.X + x, targetLoc.Y + y, targetLoc.Z);
                var distance = Mobile.GetDistanceToSqrt(testLoc);

                if (distance < range ||
                    distance > range + 3 || !CanMoveTo(testLoc))
                {
                    continue;
                }

                var score = ScorePosition(testLoc, distance, target, ref allies, ref reserved);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPosition = testLoc;

                    if (score > 20)
                    {
                        break;
                    }
                }
            }
        }

        return bestPosition;
    }

    private double ScorePosition(
        Point3D position, double currentDistance, Mobile target, ref PooledRefList<BaseCreature> allies,
        ref PooledRefList<Point3D> reserved
    )
    {
        var score = -(currentDistance * 2);

        for (var i = 0; i < allies.Count; i++)
        {
            var ally = allies[i];
            var allyDistance = ally.GetDistanceToSqrt(position);

            if (allyDistance < 2)
            {
                score -= 50;
            }
            else if (allyDistance < 3)
            {
                score -= 20;
            }
        }

        for (var i = 0; i < reserved.Count; i++)
        {
            if (reserved[i].GetDistanceToSqrt(position) < 2)
            {
                score -= 30;
            }
        }

        if (Mobile.Map != null && Mobile.Map.LineOfSight(position, target.Location))
        {
            score += 10;
        }

        return score + Utility.RandomDouble() * 5;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool CanMoveTo(Point3D location) =>
        Mobile.Map?.CanFit(location.X, location.Y, location.Z, 16, false, false) == true;

    private static Direction GetAdjustedDirection(Direction original)
    {
        var adjustment = Utility.Random(3) - 1;
        var newDir = (int)original + adjustment;

        if (newDir < 0)
        {
            return (Direction)(newDir + 8);
        }

        if (newDir >= 8)
        {
            return (Direction)(newDir - 8);
        }

        return (Direction)newDir;
    }
}
