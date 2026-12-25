using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Waiting
{
    private const float AttackDistance = 100;

    private readonly GroupOrder _order;
    private readonly Marching _marching;
    private readonly Func<ITroop, bool> _isHeadingOut;
    private readonly Dictionary<ITroop, Standstill> _standstills = new();
    private PlayerHalt? _playerHalt;

    public Waiting(GroupOrder order, Marching marching, Func<ITroop, bool> isHeadingOut)
    {
        _order = order;
        _marching = marching;
        _isHeadingOut = isHeadingOut;
    }

    public void ForgetWhereThePlayerWas() => _playerHalt = null;

    public bool IsMet(WaitCondition wait, float now)
    {
        switch (wait.Event)
        {
            case WaitEvent.Elapsed when wait.Seconds is { } seconds:
                return now - _order.PreviousStepAt >= seconds;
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
                _order.Abandon($"{wait.Event} has no value to wait for");
                return false;
        }
    }

    private bool IsAttacked(IReadOnlyList<ITroop> troops, FormationKind kind) =>
        _order.Field.EnemyTroops.OfKind(kind).Any(enemy => troops.Any(troop => TroopArea.Of(troop).DistanceTo(enemy.Position) <= AttackDistance && (enemy.IsAttacking(troop) || (enemy.IsInMelee && troop.IsInMelee))));

    private bool HasPlayerStopped(float now)
    {
        if (_order.Field.PlayerPosition is not { } here)
        {
            return false;
        }

        _playerHalt ??= new PlayerHalt(here, now);
        return _playerHalt.HasHappened(here, now);
    }

    private bool IsEnemyWithin(FormationKind kind, float meters)
    {
        var enemies = _order.Field.EnemyTroops.OfKind(kind);
        if (enemies.Count == 0)
        {
            _order.Abandon(GroupOrder.NoEnemy(kind));
            return false;
        }

        return enemies.Select(TroopArea.Of).Any(enemy => _order.Troops.Any(troop => enemy.DistanceTo(troop.Position) <= meters));
    }

    private bool HasArrived(FormationKind? kind, float now)
    {
        if (kind is null)
        {
            return HasOwnMarchEnded(now);
        }

        var awaited = FindAwaited(kind.Value);
        var stopped = StoppedAmong(awaited, now);
        return awaited.Count > 0 && awaited.All(troop => _order.Troops.Contains(troop) ? HasOwnMarchEnded(now) : !_isHeadingOut(troop) && stopped.Contains(troop));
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
        var awaited = _order.Friends.Called(formation);
        if (awaited.Count == 0)
        {
            _order.Abandon(GroupOrder.NoOwnTroop(formation));
        }

        return awaited;
    }

    private bool HasOwnMarchEnded(float now) => _marching.HasEnded ?? StoppedAmong(_order.Troops, now).Count == _order.Troops.Count;
}
