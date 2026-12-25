using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Marching
{
    private const float UsualRetreat = 40;

    private readonly GroupOrder _order;
    private List<ITroop> _troops = new();
    private March? _march;

    public Marching(GroupOrder order) => _order = order;

    public bool IsUnderWay => _march is not null;

    public bool IsOver => _march is null or { IsComplete: true };

    public bool? HasEnded => _march?.IsComplete;

    public bool HasReachedAPlace { get; private set; }

    private bool IsAwaitedByOthers => _order.WholePlan.Groups.Any(group => group != _order.Plan && group.Steps.Any(step => step.WaitFor is { Event: WaitEvent.Arrived }));

    public void Release(Predicate<ITroop> isReleased) => _troops.RemoveAll(isReleased);

    public void Stop() => _march = null;

    public void Tick(float now)
    {
        if (_march is null)
        {
            return;
        }

        if (_troops.Count == 0)
        {
            _march = null;
            return;
        }

        _march.Tick(now);
        if (_march.HasLostTarget)
        {
            _order.Abandon("the target is gone");
        }

        HasReachedAPlace |= _march.IsComplete;
    }

    public bool IsMovement(PlanStep step) => step.IsMovement || WalkOf(step) is not null || SiegeOrder.IsGuard(_order.Field.Siege, step);

    public float? WalkOf(PlanStep step) =>
        step switch
        {
            { Order: OrderKind.Advance or OrderKind.FallBack, Distance.Meters: { } meters } => meters,
            { Order: OrderKind.FallBack } when IsAwaitedByOthers => UsualRetreat,
            { Order: OrderKind.FallBack } when _order.Plan.Steps.SkipWhile(other => other != step).Skip(1).FirstOrDefault() is { WaitFor: null } next && next.Order.ChangesPosition() && !next.IsMovement => UsualRetreat,
            _ => null
        };

    public void ToPoint(GroundPoint point, float now)
    {
        _troops = _order.Troops.ToList();
        _march = March.ToPoint(_order.Field, _troops, point, now);
    }

    public void Walk(float meters, float now)
    {
        var enemies = _order.Field.EnemyTroops.OfKind(FormationKind.All);
        var facing = enemies.Count > 0 ? (enemies.NearestTo(_order.Troops.Center()).Position - _order.Troops.Center()).DirectionOr(_order.Troops.Facing()) : _order.Troops.Facing();
        _troops = _order.Troops.ToList();
        _march = March.ByDistance(_order.Field, _troops, facing * meters, facing, now);
    }

    public void ToTarget(PlanStep step, float now)
    {
        if (step.Target is not { } target)
        {
            _order.Abandon("it is not clear where to go");
            return;
        }

        if (target.Side == TargetSide.Player)
        {
            ToThePlayer(step, now);
            return;
        }

        var isEnemy = target.Side == TargetSide.Enemy;
        var candidates = isEnemy ? _order.Field.EnemyTroops.OfKind(target.Formation) : _order.Friends.Called(target.Formation);
        var targets = target.Formation == FormationKind.All ? candidates.Except(_order.Troops).ToList() : candidates;
        if (targets.Count == 0)
        {
            _order.Abandon(isEnemy ? GroupOrder.NoEnemy(target.Formation) : GroupOrder.NoOwnTroop(target.Formation));
            return;
        }

        var marching = _order.Troops.Except(targets).ToList();
        if (marching.Count == 0)
        {
            _order.Abandon("a troop cannot move relative to itself");
            return;
        }

        if (step.Distance is { NeedsMissiles: true } && marching.MissileRange() <= 0)
        {
            _order.Abandon("nothing to shoot with");
            return;
        }

        _troops = marching;
        _march = March.Along(
            _order.Field,
            _troops,
            isEnemy ? new RouteToEnemy(_order.Field, _troops, target.Formation, step.Approach, step.Distance) : new RouteToOwnTroop(_order.Field, _troops, step, targets),
            now);
    }

    private void ToThePlayer(PlanStep step, float now)
    {
        if (_order.Field.PlayerViewpoint is not { } player)
        {
            _order.Abandon("the player is not on the field");
            return;
        }

        _troops = _order.Troops.ToList();
        _march = March.Along(_order.Field, _troops, new RouteToPlayer(_order.Field, _troops, player, step), now);
    }
}
