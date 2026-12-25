using System;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Shooting;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class FormationTroop : ITroop
{
    private const float ArrivalTolerance = 5;
    private const float NoticeableShareOfShooters = 0.1f;
    private const float NoticeableSpeed = 0.5f;

    private bool? _wasFacingFixedBeforeCharge;

    public FormationTroop(Formation formation)
    {
        Formation = formation;
        Fire = new TroopFire(new FormationShooters(formation));
    }

    public TroopFire Fire { get; }

    public bool IsFacingFixed => _wasFacingFixedBeforeCharge ?? Formation.FacingOrder.OrderType == OrderType.LookAtDirection;

    public void Obey(OrderType order)
    {
        if (order is OrderType.Charge or OrderType.ChargeWithTarget)
        {
            _wasFacingFixedBeforeCharge = IsFacingFixed;
        }
        else if (order is OrderType.LookAtDirection or OrderType.LookAtEnemy or OrderType.Move or OrderType.MoveToLineSegment or OrderType.MoveToLineSegmentWithHorizontalLayout)
        {
            _wasFacingFixedBeforeCharge = null;
        }
    }

    public Formation Formation { get; }

    public FormationKind Kind => ToKind(Formation.LogicalClass) ?? ToKind(Formation.PhysicalClass) ?? throw new InvalidOperationException($"Unknown class of formation {Formation.Index}.");

    public int Number => Formation.Index + 1;

    public int UnitCount => Formation.CountOfUnits;

    public FieldVector Position => Formation.CachedAveragePosition.ToField();

    public FieldVector Facing => Formation.Direction.ToField();

    public float Width => Formation.Width;

    public float Depth => Formation.Depth;

    public float MissileRange => Formation.QuerySystem.MissileRangeAdjusted;

    public bool HasArrived =>
        Formation.GetReadonlyMovementOrderReference().OrderEnum != MovementOrder.MovementOrderEnum.Move
        || Formation.CurrentPosition.Distance(Formation.OrderPosition) <= ArrivalTolerance + Formation.Depth / 2;

    public bool IsInMelee => Formation.GetMovementTypeOfUnits() == Agent.MovementBehaviorType.Engaged;

    public bool HasMissiles
    {
        get
        {
            var shooters = 0;
            Formation.ApplyActionOnEachUnit(agent => shooters += agent.HasRangedWeapon(true) ? 1 : 0);
            return shooters >= Math.Max(1, UnitCount * NoticeableShareOfShooters);
        }
    }

    public bool IsShooting => Formation.QuerySystem.MakingRangedAttackRatio >= NoticeableShareOfShooters;

    public bool IsFollowingPlayer =>
        Formation.GetReadonlyMovementOrderReference() is { OrderEnum: MovementOrder.MovementOrderEnum.Follow } order && order._targetAgent == Mission.Current.MainAgent;

    public bool IsMoving => Formation.CachedCurrentVelocity.Length >= NoticeableSpeed;

    public bool IsAiming => Fire.IsAiming;

    public bool IsShotPending => Fire.IsShotPending;

    private static FormationKind? ToKind(FormationClass formationClass) =>
        formationClass switch
        {
            FormationClass.Infantry => FormationKind.Infantry,
            FormationClass.Ranged => FormationKind.Ranged,
            FormationClass.Cavalry => FormationKind.Cavalry,
            FormationClass.HorseArcher => FormationKind.HorseArcher,
            _ => null
        };
}
