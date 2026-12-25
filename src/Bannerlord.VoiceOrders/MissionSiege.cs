using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class MissionSiege : ISiege
{
    private readonly Mission _mission;
    private readonly Action<IReadOnlyList<ITroop>, bool, Action<OrderController>> _command;
    private readonly Func<IEnumerable<Formation>, IReadOnlyList<ITroop>> _troopsOf;
    private readonly Dictionary<UsableMachine, SiegeMachine> _machines = new();

    public MissionSiege(Mission mission, Func<IEnumerable<Formation>, IReadOnlyList<ITroop>> troopsOf, Action<IReadOnlyList<ITroop>, bool, Action<OrderController>> command)
    {
        _mission = mission;
        _command = command;
        _troopsOf = troopsOf;
    }

    public bool IsDefense => Side == BattleSideEnum.Defender;

    public FieldVector? EnemyDirection => AttackDirection is { } attack ? IsDefense ? -attack : attack : null;

    public IReadOnlyList<ISiegeObject> Objects => Machines;

    public BattleSideEnum Side => _mission.PlayerTeam.Side;

    public FieldVector? AttackDirection
    {
        get
        {
            if (TeamAISiegeComponent.QuerySystem is not { } lanes)
            {
                return null;
            }

            var attack = lanes.MidDefenderOrigin.AsVec2 - lanes.MiddleAttackerOrigin.AsVec2;
            return lanes.MidDefenderOrigin.AsVec2.IsNonZero() && lanes.MiddleAttackerOrigin.AsVec2.IsNonZero() && attack.IsNonZero()
                ? attack.Normalized().ToField()
                : null;
        }
    }

    private IReadOnlyList<SiegeMachine> Machines =>
        _mission.ActiveMissionObjects
            .OfType<UsableMachine>()
            .Where(machine => SiegeMachine.KindOf(machine) is not null && !machine.IsDisabled && machine.GameEntity.IsVisibleIncludeParents())
            .Select(MachineOf)
            .ToList();

    public IReadOnlyList<ITroop> Helpers =>
        _troopsOf(_mission.Teams.Where(team => team.Side == Side).SelectMany(team => team.FormationsIncludingSpecialAndEmpty).Where(CanHelp));

    public ISiegeObject? ClosedInnerGate =>
        !IsDefense && _mission.PlayerTeam.TeamAI is TeamAISiegeComponent { OuterGate: { IsGateOpen: true }, InnerGate: { IsGateOpen: false } inner } ? MachineOf(inner) : null;

    public bool IsInside(ITroop troop) => TeamAISiegeComponent.IsFormationInsideCastle(FormationOf(troop), includeOnlyPositionedUnits: false);

    public void Reserve(ISiegeObject siegeObject) => ((SiegeMachine)siegeObject).Reserve();

    public void Release(ISiegeObject siegeObject) => ((SiegeMachine)siegeObject).Release();

    public void Man(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        GiveOnce(troops, siegeObject, true);
        if (((SiegeMachine)siegeObject).IsLed)
        {
            foreach (var troop in troops)
            {
                Reinforce(troop, siegeObject);
            }
        }

        GiveOnce(troops, siegeObject, false);
    }

    public void Reinforce(ITroop troop, ISiegeObject siegeObject)
    {
        var (formation, machine) = (FormationOf(troop), ((SiegeMachine)siegeObject).Machine);
        if (!machine.IsUsedByFormation(formation))
        {
            formation.StartUsingMachine(machine, isPlayerOrder: true);
        }
    }

    public void Leave(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) => TakeAway(troops, siegeObject, true);

    public void Relieve(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) => TakeAway(troops, siegeObject, false);

    private void TakeAway(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject, bool isVoiced)
    {
        var machine = (SiegeMachine)siegeObject;
        foreach (var formation in troops.Select(FormationOf).Where(machine.Machine.IsUsedByFormation))
        {
            formation.StopUsingMachine(machine.Machine, isPlayerOrder: true);
        }

        var followers = troops.Where(troop => machine.IsFollowedBy(FormationOf(troop))).ToList();
        if (followers.Count > 0)
        {
            _command(followers, isVoiced, orders => orders.SetOrder(OrderType.StandYourGround));
        }
    }

    public void Destroy(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject)
    {
        var machine = (SiegeMachine)siegeObject;
        var attacking = troops.Where(troop => machine.IsAttackedBy(FormationOf(troop))).ToList();
        if (attacking.Count > 0)
        {
            _command(attacking, false, orders => orders.SetOrder(OrderType.StandYourGround));
        }

        _command(troops, true, orders => orders.SetOrderWithOrderableObject(machine.Machine));
    }

    public void DestroyAnew(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject) =>
        _command(troops, false, orders =>
        {
            orders.SetOrder(OrderType.StandYourGround);
            orders.SetOrderWithOrderableObject(((SiegeMachine)siegeObject).Machine);
        });

    public void SwitchGate(IReadOnlyList<ITroop> troops, ISiegeObject gate) => GiveOnce(troops, gate, true);

    public IReadOnlyCollection<ISiegeObject> GunsReaching(ISiegeObject target)
    {
        if (((SiegeMachine)target).Machine is not ITargetable targetable)
        {
            return Array.Empty<ISiegeObject>();
        }

        var threat = new Threat { TargetableObject = targetable };
        return Machines
            .Where(machine => machine.IsOurs && machine.Machine is RangedSiegeWeapon { IsDestroyed: false, AmmoCount: > 0, PilotAgent.IsAIControlled: true } gun && gun.CanShootAtThreat(threat))
            .ToList();
    }

    public void Mark(ISiegeObject target) => ((SiegeMachine)target).Machine.GameEntity.AddTag(RangedSiegeWeaponAi.ForceTargetEntityTag);

    public void Unmark(ISiegeObject target)
    {
        if (((SiegeMachine)target).Machine.GameEntity is { IsValid: true } entity)
        {
            entity.RemoveTag(RangedSiegeWeaponAi.ForceTargetEntityTag);
        }
    }

    public ISiegeObject? Find(WeakGameEntity entity, GroundPoint? ground)
    {
        var machines = Machines;
        for (var part = entity; part.IsValid; part = part.Parent)
        {
            if (machines.FirstOrDefault(machine => machine.Machine.GameEntity == part) is { } found)
            {
                return found;
            }
        }

        return ground is { } point ? machines.FirstOrDefault(machine => machine.IsMeantBy(point)) : null;
    }

    private static bool CanHelp(Formation formation) =>
        formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.Retreat
        && (formation.Arrangement.UnitCount > 1 || (formation.Arrangement.UnitCount > 0 && !formation.HasPlayerControlledTroop));

    private static Formation FormationOf(ITroop troop) => ((FormationTroop)troop).Formation;

    private void GiveOnce(IReadOnlyList<ITroop> troops, ISiegeObject siegeObject, bool isVoiced)
    {
        var free = troops.Where(troop => !siegeObject.IsAssignedTo(troop)).ToList();
        if (free.Count > 0)
        {
            _command(free, isVoiced, orders => orders.SetOrderWithOrderableObject(((SiegeMachine)siegeObject).Machine));
        }
    }

    private SiegeMachine MachineOf(UsableMachine machine)
    {
        if (!_machines.TryGetValue(machine, out var known))
        {
            known = new SiegeMachine(machine, this);
            _machines.Add(machine, known);
        }

        return known;
    }
}
