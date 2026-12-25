using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class GroupRun
{
    private readonly GroupOrder _order;
    private readonly Marching _marching;
    private readonly Waiting _waiting;
    private readonly SiegeAssault _siege;
    private readonly Attack _attack;
    private readonly Duties _duties;
    private readonly Gunnery _guns;
    private readonly GroundPoint? _pointedAt;
    private readonly ISiegeObject? _pointedObject;

    public GroupRun(GroupOrder order, Gunnery guns, GroundPoint? pointedAt, ISiegeObject? pointedObject, Func<ITroop, bool> isHeadingOut)
    {
        _order = order;
        _guns = guns;
        _pointedAt = pointedAt;
        _pointedObject = pointedObject;
        _marching = new Marching(order);
        _waiting = new Waiting(order, _marching, isHeadingOut);
        _siege = new SiegeAssault(order, _marching, pointedObject);
        _attack = new Attack(order, _marching, _siege);
        _duties = new Duties(order, _marching, _attack);
    }

    public bool IsFinished =>
        _order.IsAbandoned
        || _order.Troops.Count == 0
        || (!_order.HasStepsLeft && _duties.AreOver && _siege.IsOver && _marching.IsOver);

    private bool IsWaitingForTheVolley => _order.NextStep > 0 && _order.Plan.Steps[_order.NextStep - 1].Order == OrderKind.Volley && _order.Troops.Any(troop => troop.IsShotPending);

    public bool IsHeadingOut(ITroop troop) =>
        !IsFinished
        && !_marching.HasReachedAPlace
        && _order.Troops.Contains(troop)
        && (_marching.IsUnderWay || _order.Plan.Steps.Skip(_order.NextStep).Any(_marching.IsMovement));

    public void Release(IReadOnlyCollection<ITroop> troops) => Release(troops.Contains);

    public void Tick(float now)
    {
        Release(troop => troop.UnitCount == 0);
        _marching.Tick(now);
        _duties.Tick(now);
        _siege.Tick(now);

        while (!IsFinished && _order.HasStepsLeft && IsReady(_order.Plan.Steps[_order.NextStep], now))
        {
            Perform(_order.Plan.Steps[_order.NextStep], now);
            _order.GoOn(now);
        }
    }

    private static FormationKind? ShootingTarget(PlanStep step) =>
        step is { Order: OrderKind.FireAtWill, Target: { Side: TargetSide.Enemy, Formation: not FormationKind.All and var kind } } ? kind : null;

    private void Release(Predicate<ITroop> isReleased)
    {
        _order.Troops.RemoveAll(isReleased);
        _marching.Release(isReleased);
        _duties.Release(isReleased);
    }

    private bool IsReady(PlanStep step, float now) =>
        _siege.LeadsToTheInnerGate
        || (step.WaitFor is { } wait ? _waiting.IsMet(wait, now) : IsPreviousStepDone(step, now));

    private bool IsPreviousStepDone(PlanStep next, float now) =>
        !_siege.IsWorking
        && !IsWaitingForTheVolley
        && !IsStillShootingAtThePreviousTarget(next)
        && (!next.Order.ChangesPosition() || (_duties.AreBegun && _attack.IsDoneBefore(next, now)))
        && (_order.NextStep == 0 || !_marching.IsMovement(_order.Plan.Steps[_order.NextStep - 1]) || _marching.IsOver);

    private bool IsStillShootingAtThePreviousTarget(PlanStep next) =>
        _order.NextStep > 0
        && ShootingTarget(next) is not null
        && ShootingTarget(_order.Plan.Steps[_order.NextStep - 1]) is { } previous
        && _order.Field.EnemyTroops.OfKind(previous).Count > 0;

    private void Perform(PlanStep step, float now)
    {
        _siege.BeginStep(step);
        if (step.Order.ChangesPosition())
        {
            _duties.Forget();
            _attack.Forget();
        }

        _waiting.ForgetWhereThePlayerWas();

        switch (step.Order)
        {
            case OrderKind.Move when _pointedAt is { } point:
                _marching.ToPoint(point, now);
                break;
            case OrderKind.LookAtDirection when _pointedAt is { } point:
                _order.Field.LookAt(_order.Troops, point);
                break;
            case OrderKind.Move or OrderKind.LookAtDirection:
                _order.Abandon("there is no ground under the crosshair");
                break;
            case OrderKind.MoveTo:
                _marching.ToTarget(step, now);
                break;
            case OrderKind.Circle:
                _duties.Circle(step, now);
                break;
            case OrderKind.Surround:
                _duties.Surround(step, now);
                break;
            case OrderKind.Skirmish:
                _duties.Skirmish(step, now);
                break;
            case OrderKind.Split:
                Split();
                break;
            case OrderKind.Unite:
                Unite();
                break;
            case OrderKind.Protect:
                _duties.Protect(step, now);
                break;
            case OrderKind.Advance or OrderKind.FallBack when _marching.WalkOf(step) is { } meters:
                _marching.Walk(step.Order == OrderKind.Advance ? meters : -meters, now);
                break;
            case OrderKind.FireAtWill or OrderKind.TakeAim or OrderKind.Volley or OrderKind.FireInVolleys when step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All } target:
                _attack.ShootAt(step.Order, target.Formation);
                break;
            case OrderKind.Charge or OrderKind.Melee or OrderKind.Advance when step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All } target:
                _attack.Engage(step.Order, target.Formation);
                break;
            case OrderKind.ShootAt:
                Aim(step);
                break;
            case OrderKind.Charge or OrderKind.Melee:
                _attack.Charge(step.Order);
                break;
            case var order when order.ConcernsSiege():
                _siege.Besiege(step, now);
                break;
            default:
                if (step.Order.ChangesPosition())
                {
                    _marching.Stop();
                }

                if (step.Order == OrderKind.StandYourGround && !_order.Plan.IsForEveryone)
                {
                    _order.Crews.Dismiss(_order.WholePlan, _order.Troops);
                }

                _order.Field.Issue(_order.Troops, step.Order);
                break;
        }
    }

    private void Aim(PlanStep step)
    {
        var order = SiegeOrder.ForGuns(_order.Field.Siege, step, _order.Plan, _order.Troops, _pointedObject);
        if (order.Refusal is { } refusal)
        {
            _order.Report(refusal);
        }
        else if (order.Targets.Count == 0)
        {
            _guns.ShootAtWill();
        }
        else
        {
            _guns.ShootAt(_order.WholePlan, order.Targets);
        }
    }

    private void Split()
    {
        _marching.Stop();
        foreach (var troop in _order.Troops.ToList())
        {
            var frontCenter = troop.Position + troop.Facing * (troop.Depth / 2);
            var facing = troop.Facing;
            if (_order.Field.SeparateRightHalf(troop) is not { } separated)
            {
                _order.Report($"group {troop.Number} cannot be divided");
                continue;
            }

            _order.Troops.Add(separated);
            _order.Field.FormUp([troop, separated], frontCenter, facing, false);
        }
    }

    private void Unite()
    {
        var kinds = _order.Troops.OrderBy(troop => troop.Number).GroupBy(troop => troop.Kind).Select(kind => kind.ToList()).Where(kind => kind.Count > 1).ToList();
        if (kinds.Count == 0)
        {
            _order.Report("there is nobody to unite with");
            return;
        }

        foreach (var troops in kinds)
        {
            var others = troops.Skip(1).ToList();
            _order.Field.Unite(troops[0], others);
            Release(others);
        }
    }
}
