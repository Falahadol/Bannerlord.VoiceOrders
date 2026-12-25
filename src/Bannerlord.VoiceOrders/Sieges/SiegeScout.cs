using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Sieges;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders.Sieges;

internal sealed class SiegeScout
{
    private const float FightLastsAfterHit = 3;

    private readonly Mission _mission;
    private readonly Func<UsableMachine, bool> _isAbandonedByOrder;
    private readonly IReadOnlyList<WatchedPassage> _passages;
    private readonly IReadOnlyList<WatchedEngine> _engines;
    private readonly IReadOnlyList<CastleGate> _gates;
    private readonly Dictionary<Formation, float> _orderTimes = new();
    private readonly List<WatchedPassage> _passagesInUse = new();

    public SiegeScout(Mission mission, Func<UsableMachine, bool> isAbandonedByOrder)
    {
        _mission = mission;
        _isAbandonedByOrder = isAbandonedByOrder;
        var isAssault = mission.PlayerTeam.Side == BattleSideEnum.Attacker;
        var ladders = isAssault ? Named<SiegeLadder>("ladder") : [];
        var towers = isAssault ? Named<SiegeTower>("tower") : [];
        var rams = isAssault ? Named<BatteringRam>("ram") : [];
        _passages = ladders.Select(ladder => WatchedPassage.Of(ladder.Name, ladder.Machine))
            .Concat(towers.Select(tower => WatchedPassage.Of($"{tower.Name} ladders", tower.Machine)).OfType<WatchedPassage>())
            .ToList();
        _engines = towers.Select(tower => WatchedEngine.Of(tower.Name, tower.Machine))
            .Concat(rams.Select(ram => WatchedEngine.Of(ram.Name, ram.Machine)))
            .ToList();
        _gates = mission.ActiveMissionObjects.OfType<CastleGate>().ToList();
        Description = $"{mission.SceneName}, {mission.PlayerTeam.Side}, ladders {ladders.Count}, towers {towers.Count}, rams {rams.Count}";
    }

    public string Description { get; }

    public void NoteOrder(IEnumerable<Formation> formations)
    {
        foreach (var formation in formations)
        {
            _orderTimes[formation] = _mission.CurrentTime;
        }
    }

    public SiegeMoment Look()
    {
        _passagesInUse.Clear();
        _passagesInUse.AddRange(_passages.Where(passage => passage.Look()));
        var engines = _engines.Where(engine => engine.IsStanding).Select(engine => (Watched: engine, Seen: engine.Look(_isAbandonedByOrder))).ToList();
        var troops = new List<SiegeTroop>();
        foreach (var formation in OwnFormations())
        {
            var troop = Look(formation);
            troops.Add(troop);
            foreach (var passage in _passagesInUse.Where(passage => passage.IsAssigned(formation)))
            {
                passage.Current.Troops.Add(troop.Number);
            }

            foreach (var engine in engines.Where(engine => engine.Watched.IsAssigned(formation, troop, engine.Seen)))
            {
                engine.Seen.Troops.Add(troop.Number);
            }
        }

        var castle = _mission.PlayerTeam.TeamAI as TeamAISiegeComponent;
        return new SiegeMoment
        {
            Time = _mission.CurrentTime,
            IsWayInsideOpen = castle is not null && castle.CalculateIsAnyLaneOpenToGetInside(),
            IsOnlyInnerGateLeft = castle is { OuterGate.IsGateOpen: true, InnerGate.IsGateOpen: false },
            Troops = troops,
            Passages = _passagesInUse.Select(passage => passage.Current).ToList(),
            Engines = engines.Select(engine => engine.Seen).ToList()
        };
    }

    private static GateToBreak Describe(CastleGate gate) =>
        new() { Position = gate.GameEntity.GlobalPosition.AsVec2.ToField(), Strength = gate.DestructionComponent?.HitPoint ?? 0 };

    private static TroopTask TaskOf(Formation formation) =>
        formation.GetReadonlyMovementOrderReference().OrderEnum switch
        {
            MovementOrder.MovementOrderEnum.Charge or MovementOrder.MovementOrderEnum.ChargeToTarget or MovementOrder.MovementOrderEnum.Advance => TroopTask.Attack,
            MovementOrder.MovementOrderEnum.Move or MovementOrder.MovementOrderEnum.FallBack => TroopTask.Go,
            MovementOrder.MovementOrderEnum.Follow or MovementOrder.MovementOrderEnum.FollowEntity or MovementOrder.MovementOrderEnum.AttackEntity => TroopTask.Follow,
            MovementOrder.MovementOrderEnum.Retreat => TroopTask.Flee,
            _ => TroopTask.Hold
        };

    private static bool IsAttacking(Agent man) =>
        man.GetCurrentActionType(1) is
            Agent.ActionCodeType.ReadyMelee
            or Agent.ActionCodeType.ReleaseMelee
            or Agent.ActionCodeType.ParriedMelee
            or Agent.ActionCodeType.BlockedMelee
            or Agent.ActionCodeType.ReadyRanged
            or Agent.ActionCodeType.ReleaseRanged
            or Agent.ActionCodeType.ReleaseThrowing
            or Agent.ActionCodeType.Reload;

    private IReadOnlyList<(string Name, T Machine)> Named<T>(string kind)
        where T : UsableMachine, IPrimarySiegeWeapon =>
        _mission.ActiveMissionObjects
            .OfType<T>()
            .GroupBy(machine => machine.WeaponSide)
            .SelectMany(side => side.Select((machine, index) => ($"{side.Key} {kind} {index + 1}", machine)))
            .ToList();

    private IEnumerable<Formation> OwnFormations()
    {
        var orders = _mission.PlayerTeam.PlayerOrderController;
        return _mission.PlayerTeam.FormationsIncludingEmpty.Where(formation =>
            formation.CountOfUnits > 0 && formation.CachedAveragePosition.IsValid && orders.IsFormationSelectable(formation));
    }

    private CastleGate? GateToBreak(Formation formation)
    {
        var order = formation.GetReadonlyMovementOrderReference();
        return order.OrderEnum == MovementOrder.MovementOrderEnum.AttackEntity ? _gates.FirstOrDefault(gate => order.TargetEntity == gate.GameEntity) : null;
    }

    private SiegeTroop Look(Formation formation)
    {
        var body = new FormationTroop(formation);
        var gate = GateToBreak(formation);
        var troop = new SiegeTroop
        {
            Number = body.Number,
            Name = $"{formation.LogicalClass} (group {body.Number})",
            Task = gate is null ? TaskOf(formation) : TroopTask.BreakGate,
            Gate = gate is null ? null : Describe(gate),
            HasArrived = body.HasArrived,
            Position = body.Position,
            Men = body.UnitCount,
            MenInside = formation.QuerySystem.InsideCastleUnitCountIncludingUnpositioned,
            MenAtMachines = formation.CountOfDetachedUnits,
            IsLedByAi = formation.IsAIControlled,
            IsSentToLadder = _passagesInUse.Any(passage => passage.IsAssigned(formation)),
            OrderedAt = _orderTimes.TryGetValue(formation, out var orderedAt) ? orderedAt : float.MinValue
        };
        formation.ApplyActionOnEachUnit(man => Count(man, troop));
        return troop;
    }

    private void Count(Agent man, SiegeTroop troop)
    {
        if (!man.IsAIControlled || !man.IsActive())
        {
            return;
        }

        var isFighting = _mission.CurrentTime - Math.Max(man.LastMeleeHitTime, man.LastRangedHitTime) < FightLastsAfterHit || IsAttacking(man);
        troop.MenFighting += isFighting ? 1 : 0;
        if (_passagesInUse.Count == 0)
        {
            return;
        }

        var position = man.Position;
        if (man.IsInLadderQueue)
        {
            var nearest = _passagesInUse[0];
            foreach (var passage in _passagesInUse)
            {
                nearest = passage.SquaredDistanceTo(position) < nearest.SquaredDistanceTo(position) ? passage : nearest;
            }

            nearest.Queue(troop);
            return;
        }

        foreach (var passage in _passagesInUse)
        {
            passage.Count(man, position, isFighting, troop);
        }
    }
}
