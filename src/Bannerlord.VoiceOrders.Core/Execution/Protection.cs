using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;

namespace Bannerlord.VoiceOrders.Core.Execution;

internal sealed class Protection : IDuty
{
    private const float RefreshSeconds = 1;
    private const float ReachOnFoot = 40;
    private const float ReachOnHorse = 80;
    private const float Persistence = 1.5f;

    private readonly IBattlefield _field;
    private readonly List<ITroop> _troops;
    private readonly PlanStep _step;
    private readonly IReadOnlyList<ITroop> _wards;
    private readonly FormationKind _enemy;
    private readonly bool _isShooting;
    private readonly float _reach;
    private March? _march;
    private ITroop? _threat;
    private float? _checkedAt;

    public Protection(IBattlefield field, List<ITroop> troops, PlanStep step, IReadOnlyList<ITroop> wards)
    {
        _field = field;
        _troops = troops;
        _step = step;
        _wards = wards;
        _enemy = step.Against ?? FormationKind.All;
        _isShooting = troops.All(troop => troop.IsShooter());
        _reach = troops.All(troop => troop.Kind.IsMounted()) ? ReachOnHorse : ReachOnFoot;
    }

    public bool IsBegun { get; private set; }

    public bool HasLostTarget { get; private set; }

    public void Tick(float now)
    {
        if (HasLostTarget)
        {
            return;
        }

        if (now - _checkedAt < RefreshSeconds)
        {
            _march?.Tick(now);
            return;
        }

        _checkedAt = now;
        var wards = _wards.OfKind(FormationKind.All);
        if (wards.Count == 0)
        {
            HasLostTarget = true;
            return;
        }

        var threat = _isShooting ? null : FindThreat(wards);
        if (threat is not null && threat != _threat)
        {
            _march = null;
            _field.Engage(_troops, OrderKind.Charge, threat);
        }

        _threat = threat;
        if (threat is null)
        {
            _march ??= March.Along(_field, _troops, new RouteToOwnTroop(_field, _troops, _step, _wards, UsualPlace), now);
            _march.Tick(now);
            IsBegun |= _march.IsComplete;
            if (_march.IsComplete && !_wards.All(ward => ward.HasArrived && !ward.IsMoving))
            {
                _march = null;
            }
        }
    }

    private Approach? UsualPlace =>
        _isShooting ? Approach.Rear
        : _troops.All(troop => troop.Kind.IsMounted()) ? null
        : Approach.Front;

    private ITroop? FindThreat(IReadOnlyList<ITroop> wards)
    {
        var enemies = _field.EnemyTroops.OfKind(_enemy);
        if (_threat is { } current && enemies.Contains(current) && DistanceToWards(current) <= _reach * Persistence)
        {
            return current;
        }

        return enemies
            .Where(enemy => DistanceToWards(enemy) <= _reach && (enemy.IsInMelee || wards.Any(enemy.IsAttacking)))
            .OrderBy(DistanceToWards)
            .FirstOrDefault();

        float DistanceToWards(ITroop enemy) => wards.Min(ward => TroopArea.Of(ward).DistanceTo(enemy.Position));
    }
}
