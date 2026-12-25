using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class RouteToEnemy : IRoute
{
    public const float ShareOfMissileRange = 0.9f;
    private const float DefaultGap = 40;
    private const float DefaultRunBeyond = 100;
    private const float NoReturnDistance = 40;

    private readonly IBattlefield _field;
    private readonly IReadOnlyList<ITroop> _troops;
    private readonly FormationKind _enemy;
    private readonly Approach _approach;
    private readonly StepDistance? _distance;
    private readonly FieldVector _initialAxis;
    private bool? _isClosingIn;
    private ITroop? _pierced;
    private Destination? _beyond;

    public RouteToEnemy(IBattlefield field, IReadOnlyList<ITroop> troops, FormationKind enemy, Approach? approach, StepDistance? distance)
    {
        _field = field;
        _troops = troops;
        _enemy = enemy;
        _approach = approach ?? Approach.Front;
        _distance = distance;
        _initialAxis = (field.EnemyTroops.OfKind(enemy).Center() - troops.Center()).DirectionOr(troops.Facing());
    }

    public bool IsTargetSettled => true;

    public bool IsBreakingThrough => _beyond is not null;

    public bool HasBrokenThrough =>
        _beyond is { } beyond
        && (_pierced is not { UnitCount: > 0 } pierced || (_troops.Center() - pierced.Position).Dot(beyond.Facing) > TroopArea.Around([pierced], beyond.Facing).HalfDepth);

    public Destination? Next()
    {
        if (_beyond is not null)
        {
            return _beyond;
        }

        var enemies = _field.EnemyTroops.OfKind(_enemy);
        if (enemies.Count == 0)
        {
            return null;
        }

        return _approach switch
        {
            Approach.Left => Flank(enemies, _initialAxis.Left),
            Approach.Right => Flank(enemies, _initialAxis.Right),
            Approach.Rear => Rear(enemies),
            Approach.Through => Through(enemies),
            _ => Front(enemies)
        };
    }

    private Destination Front(IReadOnlyList<ITroop> enemies)
    {
        var here = _troops.Center();
        var nearest = TroopArea.Of(enemies.NearestTo(here)).NearestPointTo(here);
        var range = _troops.MissileRange();
        var gap = Gap(range);
        var distance = nearest.DistanceTo(here);
        var isCloseEnough = _isClosingIn is { } isClosingIn ? isClosingIn && distance <= gap : IsCloseEnoughToStay(distance, gap, range);
        _isClosingIn ??= distance > gap;
        if (isCloseEnough)
        {
            return Destination.Here(here);
        }

        var towardsUs = (here - nearest).DirectionOr(-_initialAxis);
        return Destination.Final(_field.KeepInside(nearest + towardsUs * gap), -towardsUs);
    }

    private bool IsCloseEnoughToStay(float distance, float gap, float range) =>
        _distance switch
        {
            null => distance <= gap,
            { NeedsMissiles: true } => distance <= range,
            _ => false
        };

    private Destination Flank(IReadOnlyList<ITroop> enemies, FieldVector side)
    {
        var area = TroopArea.Around(enemies, _initialAxis);
        var gap = Gap(_troops.MissileRange());
        return GoAround(area, area.Center + side * (area.HalfWidth + gap), -side, gap);
    }

    private Destination Rear(IReadOnlyList<ITroop> enemies)
    {
        var facing = enemies.Facing();
        var area = TroopArea.Around(enemies, facing);
        var gap = Gap(_troops.MissileRange());
        return GoAround(area, area.Center - facing * (area.HalfDepth + gap), facing, gap);
    }

    private Destination Through(IReadOnlyList<ITroop> enemies)
    {
        var here = _troops.Center();
        if (_pierced is not { UnitCount: > 0 })
        {
            _pierced = enemies.NearestTo(here);
        }

        var axis = (_pierced.Position - here).DirectionOr(_initialAxis);
        var area = TroopArea.Around([_pierced], axis);
        var run = _distance is { Meters: { } meters } ? meters : DefaultRunBeyond;
        var goal = Destination.Final(_field.KeepInside(area.Center + axis * (area.HalfDepth + run)), axis);
        if (area.DistanceTo(here) <= NoReturnDistance)
        {
            _beyond = goal;
        }

        return goal;
    }

    private Destination GoAround(TroopArea target, FieldVector end, FieldVector facing, float gap)
    {
        var here = _troops.Center();
        var goal = _field.KeepInside(end);
        var army = TroopArea.Around(_field.EnemyTroops.OfKind(FormationKind.All), facing);
        var next = NextPoint(army, here, goal, gap) ?? NextPoint(target, here, goal, gap) ?? goal;
        return next.Equals(goal)
            ? Destination.Final(goal, facing)
            : Destination.Waypoint(next, (next - here).DirectionOr(facing));
    }

    private FieldVector? NextPoint(TroopArea obstacle, FieldVector here, FieldVector goal, float gap)
    {
        var corners = obstacle.CornersWithMargin(gap).Where(corner => _field.KeepInside(corner).Equals(corner)).ToList();
        var paths = new List<FieldVector[]> { new[] { here, goal } };
        paths.AddRange(corners.Select(corner => new[] { here, corner, goal }));
        paths.AddRange(corners.SelectMany(first => corners.Where(second => !second.Equals(first)).Select(second => new[] { here, first, second, goal })));

        return paths
            .Where(path => Legs(path).All(leg => !obstacle.IsCrossedBy(leg.From, leg.To)))
            .OrderBy(path => Legs(path).Sum(leg => leg.From.DistanceTo(leg.To)))
            .Select(path => (FieldVector?)path[1])
            .FirstOrDefault();
    }

    private static IEnumerable<(FieldVector From, FieldVector To)> Legs(FieldVector[] path) =>
        path.Zip(path.Skip(1), (from, to) => (from, to));

    private float Gap(float missileRange) => _distance?.Resolve(missileRange * ShareOfMissileRange) ?? DefaultGap;
}
