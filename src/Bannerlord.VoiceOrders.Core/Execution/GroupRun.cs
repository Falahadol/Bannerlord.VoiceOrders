using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class GroupRun
{
    private readonly IBattlefield _field;
    private readonly FriendlyTroops _friends;
    private readonly GroupPlan _plan;
    private readonly GroundPoint? _pointedAt;
    private readonly List<ITroop> _troops;
    private readonly Func<ITroop, bool> _isHeadingOut;
    private readonly Action<string> _report;
    private List<ITroop> _marchingTroops = new();
    private March? _march;
    private int _nextStep;
    private float _previousStepAt;
    private bool _hasReachedAPlace;
    private bool _isAbandoned;

    public GroupRun(IBattlefield field, FriendlyTroops friends, GroupPlan plan, GroundPoint? pointedAt, IEnumerable<ITroop> troops, Func<ITroop, bool> isHeadingOut, Action<string> report, float now)
    {
        _field = field;
        _friends = friends;
        _plan = plan;
        _pointedAt = pointedAt;
        _troops = troops.ToList();
        _isHeadingOut = isHeadingOut;
        _report = report;
        _previousStepAt = now;
    }

    public bool IsFinished =>
        _isAbandoned
        || _troops.Count == 0
        || (_nextStep == _plan.Steps.Count && _march is null or { IsComplete: true });

    public bool IsHeadingOut(ITroop troop) =>
        !IsFinished
        && !_hasReachedAPlace
        && _troops.Contains(troop)
        && (_march is not null || _plan.Steps.Skip(_nextStep).Any(step => step.IsMovement));

    public void Release(IReadOnlyCollection<ITroop> troops)
    {
        _troops.RemoveAll(troops.Contains);
        _marchingTroops.RemoveAll(troops.Contains);
    }

    public void Tick(float now)
    {
        _troops.RemoveAll(IsEmpty);
        _marchingTroops.RemoveAll(IsEmpty);
        KeepMarching(now);

        while (!IsFinished && _nextStep < _plan.Steps.Count && IsReady(_plan.Steps[_nextStep], now))
        {
            Perform(_plan.Steps[_nextStep], now);
            _nextStep++;
            _previousStepAt = now;
        }
    }

    private static bool IsEmpty(ITroop troop) => troop.UnitCount == 0;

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
        step.WaitFor is { } wait
            ? IsMet(wait, now)
            : _nextStep == 0 || !_plan.Steps[_nextStep - 1].IsMovement || _march is null or { IsComplete: true };

    private bool IsMet(WaitCondition wait, float now)
    {
        switch (wait.Event)
        {
            case WaitEvent.Elapsed when wait.Seconds is { } seconds:
                return now - _previousStepAt >= seconds;
            case WaitEvent.EnemyWithin when wait.Meters is { } meters:
                return IsEnemyWithin(wait.Formation ?? FormationKind.All, meters);
            case WaitEvent.Arrived:
                return HasArrived(wait.Formation);
            case WaitEvent.Engaged when wait.Formation is { } formation:
                return FindAwaited(formation).Any(troop => troop.IsInMelee);
            default:
                Abandon($"{wait.Event} has no value to wait for");
                return false;
        }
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

    private bool HasArrived(FormationKind? kind)
    {
        if (kind is null)
        {
            return HasOwnMarchEnded();
        }

        var awaited = FindAwaited(kind.Value);
        return awaited.Count > 0 && awaited.All(troop => _troops.Contains(troop) ? HasOwnMarchEnded() : !_isHeadingOut(troop) && troop.HasArrived);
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

    private bool HasOwnMarchEnded() => _march?.IsComplete ?? _troops.All(troop => troop.HasArrived);

    private void Perform(PlanStep step, float now)
    {
        switch (step.Order)
        {
            case OrderKind.Move when _pointedAt is { } point:
                _marchingTroops = _troops.ToList();
                _march = March.ToPoint(_field, _marchingTroops, point, now);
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
            case OrderKind.Charge or OrderKind.Advance when step.Target is { Side: TargetSide.Enemy, Formation: not FormationKind.All } target:
                Engage(step.Order, target.Formation);
                break;
            default:
                if (step.Order.ChangesPosition())
                {
                    _march = null;
                }

                _field.Issue(_troops, step.Order);
                break;
        }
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
        _field.Engage(_troops, order, enemies.NearestTo(_troops.Center()));
    }

    private void StartMarchToTarget(PlanStep step, float now)
    {
        if (step.Target is not { } target)
        {
            Abandon("it is not clear where to go");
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
            isEnemy ? new RouteToEnemy(_field, _marchingTroops, step, targets) : new RouteToOwnTroop(_field, _marchingTroops, step, targets),
            now);
    }

    private void Abandon(string reason)
    {
        _isAbandoned = true;
        _report($"{_plan.Addressee()}: {reason}");
    }

    private static string NoEnemy(FormationKind kind) => kind == FormationKind.All ? "there are no enemies" : $"the enemy has no {kind}";

    private static string NoOwnTroop(FormationKind kind) => kind == FormationKind.All ? "there are no other troops" : $"we have no {kind}";
}
