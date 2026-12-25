using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class SiegeAssault
{
    private readonly GroupOrder _order;
    private readonly Marching _marching;
    private readonly ISiegeObject? _pointedObject;
    private readonly List<SiegeWork> _works = new();
    private readonly List<ISiegeObject> _restToDestroy = new();
    private bool _isAnyWorkDone;

    public SiegeAssault(GroupOrder order, Marching marching, ISiegeObject? pointedObject)
    {
        _order = order;
        _marching = marching;
        _pointedObject = pointedObject;
    }

    public bool IsWorking => _works.Count > 0;

    public bool IsOver => _restToDestroy.Count == 0 && !_works.Any(work => work.EndsWithCharge || work.IsBreakingTheGate);

    public bool LeadsToTheInnerGate { get; private set; }

    private bool HasBeenSentToTheGate => _order.NextStep > 0 && IsGuardOfTheGate(_order.Plan.Steps[_order.NextStep - 1]);

    private bool IsNextStepDue => _order.HasStepsLeft && _order.Plan.Steps[_order.NextStep].WaitFor is null or { Event: WaitEvent.Arrived, Formation: null };

    public void BeginStep(PlanStep step)
    {
        LeadsToTheInnerGate = false;
        if (step.Order.ChangesPosition())
        {
            _works.Clear();
            _restToDestroy.Clear();
            _isAnyWorkDone = false;
        }
    }

    public void Besiege(PlanStep step, float now)
    {
        var order = SiegeOrder.For(_order.Field.Siege, step, _order.Troops, _pointedObject);
        if (order.Refusal is { } refusal)
        {
            if (!order.IsAlreadyDone || _order.NextStep == _order.Plan.Steps.Count - 1)
            {
                _order.Abandon(refusal);
            }

            return;
        }

        if (LeadsStraightToTheInnerGate(step))
        {
            _marching.Stop();
            LeadsToTheInnerGate = true;
            return;
        }

        if (order.Order == OrderKind.Guard)
        {
            _marching.ToPoint(order.Assignments.Single().Object.GuardPoint, now);
            return;
        }

        _marching.Stop();
        if (order.Order == OrderKind.Destroy && !_order.IsEveryoneCalled && order.Assignments.Any(assignment => assignment.Object == _order.Field.Siege!.ClosedInnerGate))
        {
            BreakThrough(_order.Field.Siege!.ClosedInnerGate!, _order.Troops.ToList(), false);
            return;
        }

        foreach (var (siegeObject, troops) in order.Assignments)
        {
            Give(order.Order, troops, siegeObject);
        }

        foreach (var (siegeObject, troops) in order.Additional)
        {
            _order.Crews.ManAlso(_order.WholePlan, troops, siegeObject);
            Follow(OrderKind.Man, troops, siegeObject);
        }

        _restToDestroy.AddRange(order.Rest);
    }

    public IReadOnlyList<ITroop> SendToTheInnerGate()
    {
        var stopped = _order.Troops.Where(IsStoppedByTheInnerGate).ToList();
        if (stopped.Count > 0)
        {
            BreakThrough(_order.Field.Siege!.ClosedInnerGate!, stopped, true);
        }

        return _order.Troops.Except(stopped).ToList();
    }

    public void Tick(float now)
    {
        (SiegeWork Work, string Reason)? failed = null;
        foreach (var work in _works.ToList())
        {
            var troops = work.Troops.Intersect(_order.Troops).ToList();
            var shooters = work.Shooters.Intersect(_order.Troops).ToList();
            if (work.IsDone)
            {
                _works.Remove(work);
                _isAnyWorkDone = true;
                GoOnAfter(work, troops.Concat(shooters).ToList());
            }
            else if (troops.Count == 0 && shooters.Count > 0)
            {
                _works.Remove(work);
                BreakThrough(work.Object, shooters, work.EndsWithCharge);
            }
            else if (troops.Count == 0)
            {
                _works.Remove(work);
            }
            else if (work.Failure is { } reason)
            {
                _works.Remove(work);
                failed = (work, reason);
            }
            else if (work.IsBreakingTheGate && work.FindIdle(troops, now) is { Count: > 0 } idle)
            {
                _order.Crews.FreeFromFinishedWork(idle);
                _order.Field.Siege!.DestroyAnew(idle, work.Object);
            }
        }

        if (_works.Count > 0)
        {
            return;
        }

        _restToDestroy.Clear();
        if (failed is { } failure && !_isAnyWorkDone && IsAwaited(failure.Work))
        {
            _order.Abandon(failure.Reason);
        }
    }

    private static bool IsWayIn(ISiegeObject siegeObject, ITroop troop) =>
        siegeObject.Kind switch
        {
            SiegeObjectKind.Gate => true,
            SiegeObjectKind.Ladder => siegeObject.State != SiegeObjectState.Destroyed,
            SiegeObjectKind.SiegeTower => siegeObject.State == SiegeObjectState.Climbable || (siegeObject.State == SiegeObjectState.Ready && siegeObject.IsMannedBy(troop)),
            _ => false
        };

    private static bool IsPlainCharge(PlanStep step) =>
        step.Order.IsCharge() && step.Target is not { Side: TargetSide.Enemy, Formation: not FormationKind.All };

    private bool LeadsStraightToTheInnerGate(PlanStep step) =>
        _order.Field.Siege is { ClosedInnerGate: not null }
        && IsGuardOfTheGate(step)
        && _order.NextStep + 1 < _order.Plan.Steps.Count
        && _order.Plan.Steps[_order.NextStep + 1] is { WaitFor: null or { Event: WaitEvent.Arrived, Formation: null } } next
        && (IsPlainCharge(next) || next is { Order: OrderKind.Destroy, Object.Kind: SiegeObjectKind.Gate });

    private bool IsGuardOfTheGate(PlanStep step) => step.Object?.Kind == SiegeObjectKind.Gate && SiegeOrder.IsGuard(_order.Field.Siege, step);

    private bool IsStoppedByTheInnerGate(ITroop troop) =>
        _order.Field.Siege is { ClosedInnerGate: not null } siege
        && !siege.IsInside(troop)
        && (HasBeenSentToTheGate || siege.Objects.Where(siegeObject => IsWayIn(siegeObject, troop)).NearestTo(troop.Position).Kind == SiegeObjectKind.Gate);

    private void BreakThrough(ISiegeObject gate, IReadOnlyList<ITroop> troops, bool endsWithCharge)
    {
        var shooters = troops.Where(troop => troop.IsShooter()).ToList();
        var breakers = troops.Except(shooters).ToList();
        if (breakers.Count == 0)
        {
            (breakers, shooters) = (shooters, breakers);
        }

        Destroy(breakers, gate);
        _works.Add(new SiegeWork(OrderKind.Destroy, gate, breakers, endsWithCharge, shooters));
        if (shooters.Count > 0)
        {
            StandWithinRange(shooters, gate.Position);
        }
    }

    private void Destroy(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        _order.Crews.FreeFromFinishedWork(troops);
        _order.Field.Siege!.Destroy(troops, siegeObject);
    }

    private void StandWithinRange(IReadOnlyList<ITroop> shooters, FieldVector target)
    {
        var here = shooters.Center();
        var range = shooters.MissileRange();
        if (here.DistanceTo(target) <= range)
        {
            _order.Field.Issue(shooters, OrderKind.StandYourGround);
            return;
        }

        var facing = (target - here).DirectionOr(shooters.Facing());
        var fromLeftToRight = shooters.OrderBy(troop => troop.Position.Dot(facing.Right)).ToList();
        _order.Field.FormUp(fromLeftToRight, target - facing * (range * RouteToEnemy.ShareOfMissileRange), facing, false);
    }

    private void Follow(OrderKind order, IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        if (SiegeWork.HasAnEnd(order, siegeObject.Kind))
        {
            _works.Add(new SiegeWork(order, siegeObject, troops, order == OrderKind.Man && siegeObject.Kind == SiegeObjectKind.Ladder));
        }
    }

    private void Give(OrderKind order, IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        switch (order)
        {
            case OrderKind.Man when siegeObject.State == SiegeObjectState.Climbable:
                _order.Field.Issue(troops, OrderKind.Charge);
                break;
            case OrderKind.Man:
                _order.Crews.Man(_order.WholePlan, troops, siegeObject);
                Follow(order, troops, siegeObject);
                break;
            case OrderKind.Leave:
                _order.Crews.Leave(troops, siegeObject);
                break;
            case OrderKind.Destroy:
                Destroy(troops, siegeObject);
                Follow(order, troops, siegeObject);
                break;
            default:
                SwitchGate(troops.Where(troop => !siegeObject.IsAssignedTo(troop)).ToList(), siegeObject);
                Follow(order, troops, siegeObject);
                break;
        }
    }

    private void SwitchGate(IReadOnlyList<ITroop> troops, ISiegeObject gate)
    {
        if (troops.Count > 0)
        {
            _order.Field.Siege!.SwitchGate(troops, gate);
        }
    }

    private bool IsAwaited(SiegeWork work) => _order.NextStep < _order.Plan.Steps.Count ? _order.Plan.Steps[_order.NextStep].WaitFor is null : work.EndsWithCharge;

    private void GoOnAfter(SiegeWork work, IReadOnlyList<ITroop> troops)
    {
        if (troops.Count == 0)
        {
            return;
        }

        if (work.EndsWithCharge)
        {
            _order.Field.Issue(troops, OrderKind.Charge);
            return;
        }

        var rest = _restToDestroy.Where(siegeObject => !SiegeWork.IsDoneAt(OrderKind.Destroy, siegeObject)).ToList();
        if (rest.Count > 0)
        {
            var next = rest.NearestTo(troops.Center());
            _restToDestroy.Remove(next);
            Give(OrderKind.Destroy, troops, next);
        }
        else if (work.IsBreakingTheGate && !IsNextStepDue && _order.Field.Siege?.ClosedInnerGate is { } innerGate)
        {
            GoOnToTheInnerGate(troops, innerGate);
        }
    }

    private void GoOnToTheInnerGate(IReadOnlyList<ITroop> troops, ISiegeObject innerGate)
    {
        if (_order.IsEveryoneCalled)
        {
            Give(OrderKind.Destroy, troops, innerGate);
        }
        else
        {
            BreakThrough(innerGate, troops, false);
        }
    }
}
