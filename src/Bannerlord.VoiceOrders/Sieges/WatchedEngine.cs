using System;
using Bannerlord.VoiceOrders.Core.Sieges;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Sieges;

internal sealed class WatchedEngine
{
    private const float NearbyTroopRadius = 20;

    private readonly string _name;
    private readonly SiegeWeapon _machine;
    private readonly SiegeWeaponMovementComponent _movement;
    private readonly Func<bool> _isWorkDone;

    private WatchedEngine(string name, SiegeWeapon machine, SiegeWeaponMovementComponent movement, Func<bool> isWorkDone)
    {
        _name = name;
        _machine = machine;
        _movement = movement;
        _isWorkDone = isWorkDone;
    }

    public bool IsStanding => _machine.IsStanding();

    public static WatchedEngine Of(string name, SiegeTower tower) => new(name, tower, tower.MovementComponent, tower.HasCompletedAction);

    public static WatchedEngine Of(string name, BatteringRam ram) => new(name, ram, ram.MovementComponent, ram.HasCompletedAction);

    public SiegeEngine Look(Func<UsableMachine, bool> isAbandonedByOrder) =>
        new()
        {
            Name = _name,
            Position = _machine.GameEntity.GlobalPosition.AsVec2.ToField(),
            IsTower = _machine is SiegeTower,
            HasArrived = _movement.HasArrivedAtTarget,
            IsWorkDone = _isWorkDone(),
            IsEnemyNear = _machine.IsDisabledForBattleSideAI(BattleSideEnum.Attacker),
            IsAbandonedByOrder = isAbandonedByOrder(_machine),
            Crew = _machine.UserCountNotInStruckAction
        };

    public bool IsAssigned(Formation formation, SiegeTroop troop, SiegeEngine engine) =>
        _machine.IsUsedByFormation(formation)
        || IsFollowedBy(formation)
        || (troop.Task == TroopTask.Attack && troop.Position.DistanceTo(engine.Position) <= NearbyTroopRadius);

    private bool IsFollowedBy(Formation formation)
    {
        var order = formation.GetReadonlyMovementOrderReference();
        return order.OrderEnum == MovementOrder.MovementOrderEnum.FollowEntity && _machine.HasWaitFrame && order.TargetEntity == _machine.WaitEntity;
    }
}
