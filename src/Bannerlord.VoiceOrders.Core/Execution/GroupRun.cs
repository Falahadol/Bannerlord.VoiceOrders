using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class GroupRun
{
    private const float AttackDistance = 100;
    private const float UsualRetreat = 40;

    private readonly IBattlefield _field;
    private readonly FriendlyTroops _friends;
    private readonly Crews _crews;
    private readonly Gunnery _guns;
    private readonly VoicePlan _wholePlan;
    private readonly GroupPlan _plan;
    private readonly GroundPoint? _pointedAt;
    private readonly ISiegeObject? _pointedObject;
    private readonly List<ITroop> _troops;
    private readonly Func<ITroop, bool> _isHeadingOut;
    private readonly Action<string> _report;
    private readonly List<SiegeWork> _works = new();
    private readonly List<ISiegeObject> _restToDestroy = new();
    private readonly Dictionary<ITroop, Standstill> _standstills = new();
    private readonly List<(IDuty Duty, List<ITroop> Troops)> _duties = new();
    private List<ITroop> _marchingTroops = new();
    private March? _march;
    private Strike? _strike;
    private PlayerHalt? _playerHalt;
    private int _nextStep;
    private float _previousStepAt;
    private bool _hasReachedAPlace;
    private bool _isAnyWorkDone;
    private bool _isAbandoned;
    private bool _isAttackingTheGateNext;

    public GroupRun(IBattlefield field, FriendlyTroops friends, Crews crews, Gunnery guns, VoicePlan wholePlan, GroupPlan plan, GroundPoint? pointedAt, ISiegeObject? pointedObject, IEnumerable<ITroop> troops, Func<ITroop, bool> isHeadingOut, Action<string> report, float now)
    {
        _field = field;
        _friends = friends;
        _crews = crews;
        _guns = guns;
        _wholePlan = wholePlan;
        _plan = plan;
        _pointedAt = pointedAt;
        _pointedObject = pointedObject;
        _troops = troops.ToList();
        _isHeadingOut = isHeadingOut;
        _report = report;
        _previousStepAt = now;
    }

    public bool IsFinished =>
        _isAbandoned
        || _troops.Count == 0
        || (_nextStep == _plan.Steps.Count && _restToDestroy.Count == 0 && _duties.Count == 0 && !_works.Any(work => work.EndsWithCharge || work.IsBreakingTheGate) && _march is null or { IsComplete: true });

    public bool IsHeadingOut(ITroop troop) =>
        !IsFinished
        && !_hasReachedAPlace
        && _troops.Contains(troop)
        && (_march is not null || _plan.Steps.Skip(_nextStep).Any(IsMovement));

    public void Release(IReadOnlyCollection<ITroop> troops)
    {
        _troops.RemoveAll(troops.Contains);
        _marchingTroops.RemoveAll(troops.Contains);
        ReleaseFromDuties(troops.Contains);
    }

    public void Tick(float now)
    {
        _troops.RemoveAll(IsEmpty);
        _marchingTroops.RemoveAll(IsEmpty);
        ReleaseFromDuties(IsEmpty);
        KeepMarching(now);
        ContinueDuties(now);
        ContinueWorks(now);

        while (!IsFinished && _nextStep < _plan.Steps.Count && IsReady(_plan.Steps[_nextStep], now))
        {
            Perform(_plan.Steps[_nextStep], now);
            _nextStep++;
            _previousStepAt = now;
        }
    }

    private static bool IsEmpty(ITroop troop) => troop.UnitCount == 0;

    private void ReleaseFromDuties(Predicate<ITroop> isReleased)
    {
        foreach (var (_, troops) in _duties)
        {
            troops.RemoveAll(isReleased);
        }

        _duties.RemoveAll(duty => duty.Troops.Count == 0);
    }

    private void ContinueDuties(float now)
    {
        foreach (var (duty, _) in _duties)
        {
            duty.Tick(now);
        }

        if (_duties.Count > 0 && _duties.All(duty => duty.Duty.HasLostTarget))
        {
            _duties.Clear();
            Abandon("the target is gone");
        }
    }

    private bool IsMovement(PlanStep step) => step.IsMovement || WalkOf(step) is not null || SiegeOrder.IsGuard(_field.Siege, step);

    private bool IsAwaitedByOthers => _wholePlan.Groups.Any(group => group != _plan && group.Steps.Any(step => step.WaitFor is { Event: WaitEvent.Arrived }));

    private float? WalkOf(PlanStep step) =>
        step switch
        {
            { Order: OrderKind.Advance or OrderKind.FallBack, Distance.Meters: { } meters } => meters,
            { Order: OrderKind.FallBack } when IsAwaitedByOthers => UsualRetreat,
            { Order: OrderKind.FallBack } when _plan.Steps.SkipWhile(other => other != step).Skip(1).FirstOrDefault() is { WaitFor: null } next && next.Order.ChangesPosition() && !next.IsMovement => UsualRetreat,
            _ => null
        };

    private void KeepMarching(float now)
    {
        if (_march is null)
        {
            return;
        }

        if (_marchingTroops.Count == 0)
        {
            _march = null;
            return;
        }

        _march.Tick(now);
        if (_march.HasLostTarget)
        {
            Abandon("the target is gone");
        }

        _hasReachedAPlace |= _march.IsComplete;
    }

    private bool IsReady(PlanStep step, float now) =>
        _isAttackingTheGateNext
        || (step.WaitFor is { } wait
            ? IsMet(wait, now)
            : _works.Count == 0 && !IsWaitingForTheVolley && !IsStillShootingAtThePreviousTarget(step) && (!step.Order.ChangesPosition() || IsPreviousTaskDone(step, now)) && (_nextStep == 0 || !IsMovement(_plan.Steps[_nextStep - 1]) || _march is null or { IsComplete: true }));

    private bool IsWaitingForTheVolley => _nextStep > 0 && _plan.Steps[_nextStep - 1].Order == OrderKind.Volley && _troops.Any(troop => troop.IsShotPending);

    private bool IsPreviousTaskDone(PlanStep next, float now) =>
        _duties.All(duty => duty.Duty.IsBegun)
        && (_strike is null || (IsAtOneKind(next) ? _strike.IsAtAnyone || _strike.HasNobodyToStrike : _strike.IsOver(now)));

    private bool IsStillShootingAtThePreviousTarget(PlanStep next) =>
        _nextStep > 0
        && ShootingTarget(next) is not null
        && ShootingTarget(_plan.Steps[_nextStep - 1]) is { } previous
        && _field.EnemyTroops.OfKind(previous).Count > 0;

    private static FormationKind? ShootingTarget(PlanStep step) =>
        step is { Order: OrderKind.FireAtWill, Target: { Side: TargetSide.Enemy, Formation: not FormationKind.All and var kind } } ? kind : null;

    private static bool IsAtOneKind(PlanStep step) =>
        step.Order.IsCharge() && step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All };

    private bool IsMet(WaitCondition wait, float now)
    {
        switch (wait.Event)
        {
            case WaitEvent.Elapsed when wait.Seconds is { } seconds:
                return now - _previousStepAt >= seconds;
            case WaitEvent.EnemyWithin when wait.Meters is { } meters:
                return IsEnemyWithin(wait.Formation ?? FormationKind.All, meters);
            case WaitEvent.Arrived:
                return HasArrived(wait.Formation, now);
            case WaitEvent.Engaged when wait.Formation is { } formation:
                return FindAwaited(formation).Any(troop => troop.IsInMelee);
            case WaitEvent.Attacked when wait.Formation is { } formation:
                return IsAttacked(FindAwaited(formation), wait.By ?? FormationKind.All);
            case WaitEvent.NoArrows when wait.Formation is { } formation:
                return FindAwaited(formation) is { Count: > 0 } archers && archers.All(troop => !troop.HasMissiles);
            case WaitEvent.PlayerStopped:
                return HasPlayerStopped(now);
            default:
                Abandon($"{wait.Event} has no value to wait for");
                return false;
        }
    }

    private bool IsAttacked(IReadOnlyList<ITroop> troops, FormationKind kind) =>
        _field.EnemyTroops.OfKind(kind).Any(enemy => troops.Any(troop => TroopArea.Of(troop).DistanceTo(enemy.Position) <= AttackDistance && (enemy.IsAttacking(troop) || (enemy.IsInMelee && troop.IsInMelee))));

    private bool HasPlayerStopped(float now)
    {
        if (_field.PlayerPosition is not { } here)
        {
            return false;
        }

        _playerHalt ??= new PlayerHalt(here, now);
        return _playerHalt.HasHappened(here, now);
    }

    private bool IsEnemyWithin(FormationKind kind, float meters)
    {
        var enemies = _field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            Abandon(NoEnemy(kind));
            return false;
        }

        return enemies.Select(TroopArea.Of).Any(enemy => _troops.Any(troop => enemy.DistanceTo(troop.Position) <= meters));
    }

    private bool HasArrived(FormationKind? kind, float now)
    {
        if (kind is null)
        {
            return HasOwnMarchEnded(now);
        }

        var awaited = FindAwaited(kind.Value);
        var stopped = StoppedAmong(awaited, now);
        return awaited.Count > 0 && awaited.All(troop => _troops.Contains(troop) ? HasOwnMarchEnded(now) : !_isHeadingOut(troop) && stopped.Contains(troop));
    }

    private IReadOnlyCollection<ITroop> StoppedAmong(IReadOnlyList<ITroop> troops, float now)
    {
        var stopped = new List<ITroop>();
        foreach (var troop in troops)
        {
            if (!_standstills.TryGetValue(troop, out var standstill))
            {
                standstill = new Standstill(troop.Position, now);
                _standstills.Add(troop, standstill);
            }

            if (standstill.IsLong(troop.Position, now) || troop.HasArrived)
            {
                stopped.Add(troop);
            }
        }

        return stopped;
    }

    private IReadOnlyList<ITroop> FindAwaited(FormationKind formation)
    {
        var awaited = _friends.Called(formation);
        if (awaited.Count == 0)
        {
            Abandon(NoOwnTroop(formation));
        }

        return awaited;
    }

    private bool HasOwnMarchEnded(float now) => _march?.IsComplete ?? StoppedAmong(_troops, now).Count == _troops.Count;

    private void Perform(PlanStep step, float now)
    {
        _isAttackingTheGateNext = false;
        if (step.Order.ChangesPosition())
        {
            _works.Clear();
            _restToDestroy.Clear();
            _isAnyWorkDone = false;
            _duties.Clear();
            _strike = null;
        }

        _playerHalt = null;

        switch (step.Order)
        {
            case OrderKind.Move when _pointedAt is { } point:
                StartMarchToPoint(point, now);
                break;
            case OrderKind.LookAtDirection when _pointedAt is { } point:
                _field.LookAt(_troops, point);
                break;
            case OrderKind.Move or OrderKind.LookAtDirection:
                Abandon("there is no ground under the crosshair");
                break;
            case OrderKind.MoveTo:
                StartMarchToTarget(step, now);
                break;
            case OrderKind.Circle:
                Circle(step, now);
                break;
            case OrderKind.Surround:
                Surround(step, now);
                break;
            case OrderKind.Skirmish:
                Skirmish(step, now);
                break;
            case OrderKind.Split:
                Split();
                break;
            case OrderKind.Unite:
                Unite();
                break;
            case OrderKind.Protect:
                Protect(step, now);
                break;
            case OrderKind.Advance or OrderKind.FallBack when WalkOf(step) is { } meters:
                Walk(step.Order == OrderKind.Advance ? meters : -meters, now);
                break;
            case OrderKind.FireAtWill or OrderKind.TakeAim or OrderKind.Volley or OrderKind.FireInVolleys when step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All } target:
                ShootAt(step.Order, target.Formation);
                break;
            case OrderKind.Charge or OrderKind.Melee or OrderKind.Advance when step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All } target:
                Engage(step.Order, target.Formation);
                break;
            case OrderKind.ShootAt:
                Aim(step);
                break;
            case OrderKind.Charge or OrderKind.Melee:
                ChargeThroughTheGates(step.Order);
                break;
            case var order when order.ConcernsSiege():
                Besiege(step, now);
                break;
            default:
                if (step.Order.ChangesPosition())
                {
                    _march = null;
                }

                if (step.Order == OrderKind.StandYourGround && !_plan.IsForEveryone)
                {
                    _crews.Dismiss(_wholePlan, _troops);
                }

                _field.Issue(_troops, step.Order);
                break;
        }
    }

    private void Besiege(PlanStep step, float now)
    {
        var order = SiegeOrder.For(_field.Siege, step, _troops, _pointedObject);
        if (order.Refusal is { } refusal)
        {
            if (!order.IsAlreadyDone || _nextStep == _plan.Steps.Count - 1)
            {
                Abandon(refusal);
            }

            return;
        }

        if (LeadsStraightToTheInnerGate(step))
        {
            _march = null;
            _isAttackingTheGateNext = true;
            return;
        }

        if (order.Order == OrderKind.Guard)
        {
            StartMarchToPoint(order.Assignments.Single().Object.GuardPoint, now);
            return;
        }

        _march = null;
        if (order.Order == OrderKind.Destroy && !IsEveryoneCalled && order.Assignments.Any(assignment => assignment.Object == _field.Siege!.ClosedInnerGate))
        {
            BreakThrough(_field.Siege!.ClosedInnerGate!, _troops.ToList(), false);
            return;
        }

        foreach (var (siegeObject, troops) in order.Assignments)
        {
            Give(order.Order, troops, siegeObject);
        }

        foreach (var (siegeObject, troops) in order.Additional)
        {
            _crews.ManAlso(_wholePlan, troops, siegeObject);
            Follow(OrderKind.Man, troops, siegeObject);
        }

        _restToDestroy.AddRange(order.Rest);
    }

    private bool IsEveryoneCalled => _plan.Formations.Contains(FormationKind.All);

    private bool LeadsStraightToTheInnerGate(PlanStep step) =>
        _field.Siege is { ClosedInnerGate: not null }
        && IsGuardOfTheGate(step)
        && _nextStep + 1 < _plan.Steps.Count
        && _plan.Steps[_nextStep + 1] is { WaitFor: null or { Event: WaitEvent.Arrived, Formation: null } } next
        && (IsPlainCharge(next) || next is { Order: OrderKind.Destroy, Object.Kind: SiegeObjectKind.Gate });

    private bool IsGuardOfTheGate(PlanStep step) => step.Object?.Kind == SiegeObjectKind.Gate && SiegeOrder.IsGuard(_field.Siege, step);

    private static bool IsPlainCharge(PlanStep step) =>
        step.Order.IsCharge() && step.Target is not { Side: TargetSide.Enemy, Formation: not FormationKind.All };

    private void Aim(PlanStep step)
    {
        var order = SiegeOrder.ForGuns(_field.Siege, step, _plan, _troops, _pointedObject);
        if (order.Refusal is { } refusal)
        {
            Report(refusal);
        }
        else if (order.Targets.Count == 0)
        {
            _guns.ShootAtWill();
        }
        else
        {
            _guns.ShootAt(_wholePlan, order.Targets);
        }
    }

    private void ChargeThroughTheGates(OrderKind order)
    {
        _march = null;
        _strike = new Strike(_field, _troops, FormationKind.All);
        var stopped = _troops.Where(IsStoppedByTheInnerGate).ToList();
        var free = _troops.Except(stopped).ToList();
        if (stopped.Count > 0)
        {
            BreakThrough(_field.Siege!.ClosedInnerGate!, stopped, true);
        }

        if (free.Count > 0)
        {
            _field.Issue(free, order);
        }
    }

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
        _crews.FreeFromFinishedWork(troops);
        _field.Siege!.Destroy(troops, siegeObject);
    }

    private void StandWithinRange(IReadOnlyList<ITroop> shooters, FieldVector target)
    {
        var here = shooters.Center();
        var range = shooters.MissileRange();
        if (here.DistanceTo(target) <= range)
        {
            _field.Issue(shooters, OrderKind.StandYourGround);
            return;
        }

        var facing = (target - here).DirectionOr(shooters.Facing());
        var fromLeftToRight = shooters.OrderBy(troop => troop.Position.Dot(facing.Right)).ToList();
        _field.FormUp(fromLeftToRight, target - facing * (range * RouteToEnemy.ShareOfMissileRange), facing, false);
    }

    private bool IsStoppedByTheInnerGate(ITroop troop) =>
        _field.Siege is { ClosedInnerGate: not null } siege
        && !siege.IsInside(troop)
        && (HasBeenSentToTheGate || siege.Objects.Where(siegeObject => IsWayIn(siegeObject, troop)).NearestTo(troop.Position).Kind == SiegeObjectKind.Gate);

    private bool HasBeenSentToTheGate => _nextStep > 0 && IsGuardOfTheGate(_plan.Steps[_nextStep - 1]);

    private static bool IsWayIn(ISiegeObject siegeObject, ITroop troop) =>
        siegeObject.Kind switch
        {
            SiegeObjectKind.Gate => true,
            SiegeObjectKind.Ladder => siegeObject.State != SiegeObjectState.Destroyed,
            SiegeObjectKind.SiegeTower => siegeObject.State == SiegeObjectState.Climbable || (siegeObject.State == SiegeObjectState.Ready && siegeObject.IsMannedBy(troop)),
            _ => false
        };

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
                _field.Issue(troops, OrderKind.Charge);
                break;
            case OrderKind.Man:
                _crews.Man(_wholePlan, troops, siegeObject);
                Follow(order, troops, siegeObject);
                break;
            case OrderKind.Leave:
                _crews.Leave(troops, siegeObject);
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
            _field.Siege!.SwitchGate(troops, gate);
        }
    }

    private void ContinueWorks(float now)
    {
        (SiegeWork Work, string Reason)? failed = null;
        foreach (var work in _works.ToList())
        {
            var troops = work.Troops.Intersect(_troops).ToList();
            var shooters = work.Shooters.Intersect(_troops).ToList();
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
                _crews.FreeFromFinishedWork(idle);
                _field.Siege!.DestroyAnew(idle, work.Object);
            }
        }

        if (_works.Count > 0)
        {
            return;
        }

        _restToDestroy.Clear();
        if (failed is { } failure && !_isAnyWorkDone && IsAwaited(failure.Work))
        {
            Abandon(failure.Reason);
        }
    }

    private bool IsAwaited(SiegeWork work) => _nextStep < _plan.Steps.Count ? _plan.Steps[_nextStep].WaitFor is null : work.EndsWithCharge;

    private void GoOnAfter(SiegeWork work, IReadOnlyList<ITroop> troops)
    {
        if (troops.Count == 0)
        {
            return;
        }

        if (work.EndsWithCharge)
        {
            _field.Issue(troops, OrderKind.Charge);
            return;
        }

        var rest = _restToDestroy.Where(siegeObject => !SiegeWork.IsDoneAt(OrderKind.Destroy, siegeObject)).ToList();
        if (rest.Count > 0)
        {
            var next = rest.NearestTo(troops.Center());
            _restToDestroy.Remove(next);
            Give(OrderKind.Destroy, troops, next);
        }
        else if (work.IsBreakingTheGate && !IsNextStepDue && _field.Siege?.ClosedInnerGate is { } innerGate)
        {
            GoOnToTheInnerGate(troops, innerGate);
        }
    }

    private bool IsNextStepDue => _nextStep < _plan.Steps.Count && _plan.Steps[_nextStep].WaitFor is null or { Event: WaitEvent.Arrived, Formation: null };

    private void GoOnToTheInnerGate(IReadOnlyList<ITroop> troops, ISiegeObject innerGate)
    {
        if (IsEveryoneCalled)
        {
            Give(OrderKind.Destroy, troops, innerGate);
        }
        else
        {
            BreakThrough(innerGate, troops, false);
        }
    }

    private void StartMarchToPoint(GroundPoint point, float now)
    {
        _marchingTroops = _troops.ToList();
        _march = March.ToPoint(_field, _marchingTroops, point, now);
    }

    private void Engage(OrderKind order, FormationKind kind)
    {
        var enemies = _field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            Abandon(NoEnemy(kind));
            return;
        }

        _march = null;
        _strike = order.IsCharge() ? new Strike(_field, _troops, kind) : null;
        _field.Engage(_troops, order, enemies.NearestTo(_troops.Center()));
    }

    private void ShootAt(OrderKind order, FormationKind kind)
    {
        var enemies = _field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            Report(NoEnemy(kind));
            _field.Issue(_troops, order);
            return;
        }

        _field.Engage(_troops, order, enemies.NearestTo(_troops.Center()));
    }

    private void Walk(float meters, float now)
    {
        var enemies = _field.EnemyTroops.OfKind(FormationKind.All);
        var facing = enemies.Count > 0 ? (enemies.NearestTo(_troops.Center()).Position - _troops.Center()).DirectionOr(_troops.Facing()) : _troops.Facing();
        _marchingTroops = _troops.ToList();
        _march = March.ByDistance(_field, _marchingTroops, facing * meters, facing, now);
    }

    private void Circle(PlanStep step, float now)
    {
        var target = step.Target ?? PlanTarget.OfEnemy(FormationKind.All);
        if (FindTargets(target).Count == 0)
        {
            Abandon(target.Side == TargetSide.Enemy ? NoEnemy(target.Formation) : NoOwnTroop(target.Formation));
            return;
        }

        if (target.Side == TargetSide.Enemy && IsCirclingLeftToTheRiders(step))
        {
            _field.Issue(_troops, OrderKind.FireAtWill);
            if (target.Formation == FormationKind.All)
            {
                ChargeThroughTheGates(OrderKind.Charge);
            }
            else
            {
                Engage(OrderKind.Charge, target.Formation);
            }

            return;
        }

        _march = null;
        if (target.Side == TargetSide.Enemy && _troops.MissileRange() > 0 && _plan.Steps.All(other => other.Order != OrderKind.HoldFire))
        {
            _field.Issue(_troops, OrderKind.FireAtWill);
        }

        foreach (var troop in _troops)
        {
            var circling = new List<ITroop> { troop };
            _duties.Add((new Circling(_field, circling, () => FindTargets(target), step.Distance, now), circling));
        }

        ContinueDuties(now);
    }

    private bool IsCirclingLeftToTheRiders(PlanStep step) =>
        step.Distance is null
        && _troops.All(troop => troop.Kind == FormationKind.HorseArcher && troop.HasMissiles)
        && _plan.Steps.All(other => other.Order != OrderKind.HoldFire)
        && !_plan.Steps.Skip(_nextStep + 1).Any(next => next.Order.ChangesPosition() && next.WaitFor is null);

    private void Surround(PlanStep step, float now)
    {
        var enemy = step.Target is { Side: TargetSide.Enemy } target ? target.Formation : FormationKind.All;
        if (_field.EnemyTroops.OfKind(enemy).Count == 0)
        {
            Abandon(NoEnemy(enemy));
            return;
        }

        _march = null;
        _duties.AddRange(Surrounding.Of(_field, _troops, enemy, step.Distance, now));
    }

    private void Skirmish(PlanStep step, float now)
    {
        var enemy = step.Target is { Side: TargetSide.Enemy } target ? target.Formation : FormationKind.All;
        if (_field.EnemyTroops.OfKind(enemy).Count == 0)
        {
            Abandon(NoEnemy(enemy));
            return;
        }

        if (_troops.MissileRange() <= 0)
        {
            Abandon("nothing to shoot with");
            return;
        }

        _march = null;
        if (_plan.Steps.All(other => !other.Order.IsAboutVolleys()))
        {
            _field.Issue(_troops, OrderKind.FireAtWill);
        }

        _duties.AddRange(_troops.Select(troop => ((IDuty)new Skirmishing(_field, troop, enemy, step.Distance), new List<ITroop> { troop })));
        ContinueDuties(now);
    }

    private void Split()
    {
        _march = null;
        foreach (var troop in _troops.ToList())
        {
            var frontCenter = troop.Position + troop.Facing * (troop.Depth / 2);
            var facing = troop.Facing;
            if (_field.SeparateRightHalf(troop) is not { } separated)
            {
                Report($"group {troop.Number} cannot be divided");
                continue;
            }

            _troops.Add(separated);
            _field.FormUp([troop, separated], frontCenter, facing, false);
        }
    }

    private void Unite()
    {
        var kinds = _troops.OrderBy(troop => troop.Number).GroupBy(troop => troop.Kind).Select(kind => kind.ToList()).Where(kind => kind.Count > 1).ToList();
        if (kinds.Count == 0)
        {
            Report("there is nobody to unite with");
            return;
        }

        foreach (var troops in kinds)
        {
            var others = troops.Skip(1).ToList();
            _field.Unite(troops[0], others);
            Release(others);
        }
    }

    private IReadOnlyList<ITroop> FindTargets(PlanTarget target) =>
        target.Side == TargetSide.Enemy ? _field.EnemyTroops.OfKind(target.Formation) : _friends.Called(target.Formation).Except(_troops).ToList();

    private void Protect(PlanStep step, float now)
    {
        if (step.Target is not { Side: TargetSide.Own } target)
        {
            Abandon("it is not clear whom to protect");
            return;
        }

        var wards = FindTargets(target);
        if (target.Formation != FormationKind.All)
        {
            wards = _friends.Called(target.Formation);
        }

        var guards = _troops.Except(wards).ToList();
        if (wards.Count == 0 || guards.Count == 0)
        {
            Abandon(wards.Count == 0 ? NoOwnTroop(target.Formation) : "a troop cannot protect itself");
            return;
        }

        _march = null;
        foreach (var troops in guards.GroupBy(troop => troop.Kind).Select(kind => kind.ToList()))
        {
            _duties.Add((new Protection(_field, troops, step, wards), troops));
        }

        ContinueDuties(now);
    }

    private void StartMarchToTarget(PlanStep step, float now)
    {
        if (step.Target is not { } target)
        {
            Abandon("it is not clear where to go");
            return;
        }

        if (target.Side == TargetSide.Player)
        {
            StartMarchToThePlayer(step, now);
            return;
        }

        var isEnemy = target.Side == TargetSide.Enemy;
        var candidates = isEnemy ? _field.EnemyTroops.OfKind(target.Formation) : _friends.Called(target.Formation);
        var targets = target.Formation == FormationKind.All ? candidates.Except(_troops).ToList() : candidates;
        if (targets.Count == 0)
        {
            Abandon(isEnemy ? NoEnemy(target.Formation) : NoOwnTroop(target.Formation));
            return;
        }

        var marching = _troops.Except(targets).ToList();
        if (marching.Count == 0)
        {
            Abandon("a troop cannot move relative to itself");
            return;
        }

        if (step.Distance is { NeedsMissiles: true } && marching.MissileRange() <= 0)
        {
            Abandon("nothing to shoot with");
            return;
        }

        _marchingTroops = marching;
        _march = March.Along(
            _field,
            _marchingTroops,
            isEnemy ? new RouteToEnemy(_field, _marchingTroops, target.Formation, step.Approach, step.Distance) : new RouteToOwnTroop(_field, _marchingTroops, step, targets),
            now);
    }

    private void StartMarchToThePlayer(PlanStep step, float now)
    {
        if (_field.PlayerViewpoint is not { } player)
        {
            Abandon("the player is not on the field");
            return;
        }

        _marchingTroops = _troops.ToList();
        _march = March.Along(_field, _marchingTroops, new RouteToPlayer(_field, _marchingTroops, player, step), now);
    }

    private void Abandon(string reason)
    {
        _isAbandoned = true;
        Report(reason);
    }

    private void Report(string reason) => _report($"{_plan.Addressee()}: {reason}");

    private static string NoEnemy(FormationKind kind) => kind == FormationKind.All ? "there are no enemies" : $"the enemy has no {kind}";

    private static string NoOwnTroop(FormationKind kind) => kind == FormationKind.All ? "there are no other troops" : $"we have no {kind}";
}
