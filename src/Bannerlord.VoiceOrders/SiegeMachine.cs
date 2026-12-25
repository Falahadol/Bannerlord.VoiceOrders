using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class SiegeMachine : ISiegeObject
{
    private const float DistanceToTheGateOutside = 10;

    private readonly MissionSiege _siege;
    private bool? _isMannedByTheGame;

    public SiegeMachine(UsableMachine machine, MissionSiege siege)
    {
        Machine = machine;
        _siege = siege;
        Kind = KindOf(machine) ?? throw new ArgumentException($"{machine.GetType().Name} is not a siege object.", nameof(machine));
    }

    public UsableMachine Machine { get; }

    public SiegeObjectKind Kind { get; }

    public bool IsOurs => Owner == _siege.Side;

    public FieldVector Position => Machine.GameEntity.GlobalPosition.AsVec2.ToField();

    public GroundPoint GuardPoint =>
        Machine switch
        {
            CastleGate gate when _siege.IsDefense => ToPoint(gate.DefenseWaitFrame.Origin.GetGroundVec3()),
            CastleGate gate when _siege.AttackDirection is { } attack => new GroundPoint(Position - attack * DistanceToTheGateOutside, gate.GameEntity.GlobalPosition.z),
            IPrimarySiegeWeapon { TargetCastlePosition: WallSegment wall } when _siege.IsDefense => ToPoint(wall.MiddleFrame.Origin.GetGroundVec3()),
            { HasWaitFrame: true } => ToPoint(Machine.WaitEntity.GlobalPosition),
            _ => ToPoint(Machine.GameEntity.GlobalPosition)
        };

    public SiegeObjectState State =>
        Machine switch
        {
            { IsDestroyed: true } => SiegeObjectState.Destroyed,
            CastleGate gate => gate.IsGateOpen ? SiegeObjectState.Open : SiegeObjectState.Closed,
            BatteringRam ram when ram.HasCompletedAction() => SiegeObjectState.Finished,
            IPrimarySiegeWeapon road when road.HasCompletedAction() => SiegeObjectState.Climbable,
            StonePile { AmmoCount: 0 } => SiegeObjectState.Empty,
            _ => SiegeObjectState.Ready
        };

    public float Strength => Machine.DestructionComponent?.HitPoint ?? 0;

    public int CrewSize =>
        Machine switch
        {
            { IsDeactivated: true } => 0,
            BatteringRam or SiegeTower => Places,
            RangedSiegeWeapon { AmmoCount: > 0 } => 1,
            _ => 0
        };

    public int Places => Machine.StandingPoints.Count(place => !place.IsDeactivated);

    public bool IsLed => Machine.GetOrder(_siege.Side) == OrderType.FollowEntity;

    private BattleSideEnum Owner =>
        Machine switch
        {
            RangedSiegeWeapon weapon => weapon.Side,
            StonePile stones => stones.Side,
            CastleGate => BattleSideEnum.Defender,
            _ => BattleSideEnum.Attacker
        };

    public static SiegeObjectKind? KindOf(UsableMachine machine) =>
        machine switch
        {
            BatteringRam => SiegeObjectKind.Ram,
            SiegeTower => SiegeObjectKind.SiegeTower,
            SiegeLadder => SiegeObjectKind.Ladder,
            CastleGate => SiegeObjectKind.Gate,
            Ballista => SiegeObjectKind.Ballista,
            Mangonel => SiegeObjectKind.Catapult,
            Trebuchet => SiegeObjectKind.Trebuchet,
            StonePile => SiegeObjectKind.Stones,
            _ => null
        };

    public bool IsAssignedTo(ITroop troop)
    {
        var formation = ((FormationTroop)troop).Formation;
        return Machine.IsUsedByFormation(formation) && (!IsLed || !Machine.HasWaitFrame || IsFollowedBy(formation));
    }

    public void Reserve()
    {
        if (Machine is SiegeWeapon weapon and not SiegeLadder)
        {
            _isMannedByTheGame ??= weapon.ForcedUse;
            weapon.SetForcedUse(false);
        }
    }

    public void Release()
    {
        if (_isMannedByTheGame is { } isMannedByTheGame)
        {
            ((SiegeWeapon)Machine).SetForcedUse(isMannedByTheGame);
            _isMannedByTheGame = null;
        }
    }

    public bool IsMannedBy(ITroop troop)
    {
        var formation = ((FormationTroop)troop).Formation;
        return Machine.IsUsedByFormation(formation) || IsFollowedBy(formation);
    }

    public bool IsFollowedBy(Formation formation)
    {
        var order = formation.GetReadonlyMovementOrderReference();
        return Machine.HasWaitFrame && order.OrderEnum == MovementOrder.MovementOrderEnum.FollowEntity && order.TargetEntity == Machine.WaitEntity;
    }

    public bool IsAttackedBy(Formation formation)
    {
        var order = formation.GetReadonlyMovementOrderReference();
        return order.OrderEnum == MovementOrder.MovementOrderEnum.AttackEntity && order.TargetEntity == Machine.GameEntity;
    }

    public bool IsMeantBy(GroundPoint point) =>
        Machine is IOrderableWithInteractionArea area && area.IsPointInsideInteractionArea(new Vec3(point.Position.X, point.Position.Y, point.Height));

    private static GroundPoint ToPoint(Vec3 place) => new(place.AsVec2.ToField(), place.z);
}
