using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Skirmishing : IDuty
{
    private const float ShareOfMissileRange = 0.6f;
    private const float ShortestGap = 40;
    private const float StepOnFoot = 35;
    private const float StepOnHorse = 70;
    private const float ShortestStep = 10;
    private const float SecondsToShoot = 6;

    private readonly IBattlefield _field;
    private readonly ITroop _troop;
    private readonly FormationKind _enemy;
    private readonly StepDistance? _distance;
    private March? _withdrawal;
    private float? _stoppedAt;

    public Skirmishing(IBattlefield field, ITroop troop, FormationKind enemy, StepDistance? distance)
    {
        _field = field;
        _troop = troop;
        _enemy = enemy;
        _distance = distance;
    }

    public bool IsBegun { get; private set; }

    public bool HasLostTarget { get; private set; }

    public void Tick(float now)
    {
        if (HasLostTarget)
        {
            return;
        }

        var enemies = _field.EnemyTroops.OfKind(_enemy);
        if (enemies.Count == 0)
        {
            HasLostTarget = true;
            return;
        }

        if (_withdrawal is { } withdrawal)
        {
            withdrawal.Tick(now);
            if (!withdrawal.IsComplete)
            {
                return;
            }

            _withdrawal = null;
            _stoppedAt = now;
        }

        if (_troop.IsInMelee || now - _stoppedAt < SecondsToShoot || FindThreat(enemies) is not { } threat)
        {
            return;
        }

        Withdraw(threat, now);
    }

    private ITroop? FindThreat(IEnumerable<ITroop> enemies)
    {
        var gap = _distance?.Resolve(UsualGap) ?? UsualGap;
        return enemies
            .Where(enemy => !enemy.IsInMelee && enemy.IsAttacking(_troop) && TroopArea.Of(enemy).DistanceTo(_troop.Position) <= gap)
            .OrderBy(enemy => TroopArea.Of(enemy).DistanceTo(_troop.Position))
            .FirstOrDefault();
    }

    private void Withdraw(ITroop threat, float now)
    {
        var towardsTheEnemy = (threat.Position - _troop.Position).DirectionOr(_troop.Facing);
        var way = -towardsTheEnemy * (_troop.Kind.IsMounted() ? StepOnHorse : StepOnFoot);
        if (_field.KeepInside(_troop.Position + way).DistanceTo(_troop.Position) < ShortestStep)
        {
            return;
        }

        IsBegun = true;
        _withdrawal = March.ByDistance(_field, [_troop], way, towardsTheEnemy, now, isCorrection: true);
    }

    private float UsualGap => Math.Max(ShortestGap, _troop.MissileRange * ShareOfMissileRange);
}
