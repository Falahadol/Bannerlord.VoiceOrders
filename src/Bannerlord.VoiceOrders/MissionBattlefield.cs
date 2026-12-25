using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.VoiceOrders;

internal sealed class MissionBattlefield : IBattlefield
{
    private const float BoundaryMargin = 5;
    private const float MaxSightDistance = 1000;
    private const float SightThickness = 0.3f;
    private const float FacingPointDistance = 100;

    private readonly Mission _mission;
    private readonly Dictionary<Formation, FormationTroop> _troops = new();
    private readonly MissionSiege _siege;

    public MissionBattlefield(Mission mission)
    {
        _mission = mission;
        _siege = new MissionSiege(mission, Troops, Command);
    }

    public bool IsIssuing { get; private set; }

    public IReadOnlyList<ITroop> CommandedTroops =>
        Troops(_mission.PlayerTeam.FormationsIncludingEmpty.Where(formation => formation.CountOfUnits > 0 && Orders.IsFormationSelectable(formation)));

    public IReadOnlyList<ITroop> FriendlyTroops => Troops(_mission.PlayerTeam.FormationsIncludingSpecialAndEmpty);

    public IReadOnlyList<ITroop> EnemyTroops =>
        Troops(_mission.Teams.Where(team => team.IsEnemyOf(_mission.PlayerTeam)).SelectMany(team => team.FormationsIncludingSpecialAndEmpty));

    public ISiege? Siege => FindSiege();

    public FieldVector? PlayerPosition => _mission.MainAgent?.Position.AsVec2.ToField();

    private OrderController Orders => _mission.PlayerTeam.PlayerOrderController;

    public IReadOnlyList<ITroop> Troops(IEnumerable<Formation> formations) =>
        formations
            .Where(formation => formation.CountOfUnits > 0 && formation.CachedAveragePosition.IsValid)
            .Select(TroopOf)
            .ToList();

    public BattleReport? ReportToPlayer() =>
        _mission.MainAgent is { } player
            ? BattleReport.Of(this, new Viewpoint(player.Position.AsVec2.ToField(), _mission.GetCameraFrame().rotation.s.AsVec2.ToField().Left.DirectionOr(new FieldVector(0, 1))))
            : null;

    public GroundPoint? FindPointUnderCrosshair() => LookThroughCrosshair().Ground;

    public ISiegeObject? FindSiegeObjectUnderCrosshair()
    {
        if (FindSiege() is not { } siege)
        {
            return null;
        }

        var (ground, entity) = LookThroughCrosshair();
        return siege.Find(entity, ground);
    }

    private MissionSiege? FindSiege() =>
        _mission.MissionTeamAIType is Mission.MissionTeamAITypeEnum.Siege or Mission.MissionTeamAITypeEnum.SallyOut ? _siege : null;

    private (GroundPoint? Ground, WeakGameEntity Entity) LookThroughCrosshair()
    {
        var camera = _mission.GetCameraFrame();
        var sightEnd = camera.origin - camera.rotation.u * MaxSightDistance;
        var isGroundHit = _mission.Scene.RayCastForClosestEntityOrTerrain(
            camera.origin,
            sightEnd,
            out float _,
            out Vec3 point,
            out WeakGameEntity entity,
            SightThickness,
            BodyFlags.CommonFocusRayCastExcludeFlags | BodyFlags.BodyOwnerFlora);
        return isGroundHit ? (new GroundPoint(point.AsVec2.ToField(), point.z), entity) : (null, WeakGameEntity.Invalid);
    }

    public FieldVector KeepInside(FieldVector position)
    {
        var wanted = position.ToGame();
        if (_mission.IsPositionInsideBoundaries(wanted))
        {
            return position;
        }

        var edge = _mission.GetClosestBoundaryPosition(wanted);
        var inside = edge + (edge - wanted).Normalized() * BoundaryMargin;
        return (_mission.IsPositionInsideBoundaries(inside) ? inside : edge).ToField();
    }

    public void Move(IReadOnlyList<ITroop> troops, GroundPoint destination)
    {
        var position = ToWorld(new GroundPoint(KeepInside(destination.Position), destination.Height));
        Command(troops, true, orders => orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, position, position));
    }

    public void FormUp(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing, bool isCorrection)
    {
        var formations = troopsFromLeftToRight.Select(FormationOf).ToList();
        var isFacingFixed = formations.Any(formation => formation.FacingOrder.OrderType == OrderType.LookAtDirection);
        var center = formations[0].CachedMedianPosition;
        center.SetVec2(frontCenter.ToGame());

        Command(troopsFromLeftToRight, !isCorrection, orders =>
        {
            if (formations.Count == 1)
            {
                orders.SetOrderWithPosition(OrderType.Move, center);
                return;
            }

            var halfLine = facing.Right.ToGame() * ((formations.Sum(formation => formation.Width) + (formations.Count - 1) * OrderController.FormationGapInLine) / 2);
            var left = center;
            left.SetVec2(center.AsVec2 - halfLine);
            var right = center;
            right.SetVec2(center.AsVec2 + halfLine);
            orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, left, right);
        });

        if (isFacingFixed)
        {
            var facingPoint = center;
            facingPoint.SetVec2(formations.OrderByDescending(formation => formation.CountOfUnitsWithoutDetachedOnes).First().OrderPosition + facing.ToGame() * FacingPointDistance);
            Command(troopsFromLeftToRight, false, orders => orders.SetOrderWithPosition(OrderType.LookAtDirection, facingPoint));
        }
        else
        {
            Command(troopsFromLeftToRight, false, orders => orders.SetOrder(OrderType.LookAtEnemy));
        }
    }

    public void LookAt(IReadOnlyList<ITroop> troops, GroundPoint point) =>
        Command(troops, true, orders => orders.SetOrderWithPosition(OrderType.LookAtDirection, ToWorld(point)));

    public void Engage(IReadOnlyList<ITroop> troops, OrderKind order, ITroop target) =>
        Command(troops, true, orders =>
        {
            if (order != OrderKind.FireAtWill)
            {
                orders.SetOrderWithFormation(ToGame(order), FormationOf(target));
                return;
            }

            orders.SetOrder(OrderType.FireAtWill);
            foreach (var formation in orders.SelectedFormations)
            {
                formation.SetTargetFormation(FormationOf(target));
            }
        });

    public void Issue(IReadOnlyList<ITroop> troops, OrderKind order) =>
        Command(troops, true, orders =>
        {
            if (order == OrderKind.FollowMe)
            {
                orders.SetOrderWithAgent(OrderType.FollowMe, _mission.MainAgent);
                return;
            }

            orders.SetOrder(ToGame(order));
        });

    private static Formation FormationOf(ITroop troop) => ((FormationTroop)troop).Formation;

    private static OrderType ToGame(OrderKind order) =>
        order switch
        {
            OrderKind.Charge => OrderType.Charge,
            OrderKind.Advance => OrderType.Advance,
            OrderKind.FallBack => OrderType.FallBack,
            OrderKind.StandYourGround => OrderType.StandYourGround,
            OrderKind.Retreat => OrderType.Retreat,
            OrderKind.ArrangementLine => OrderType.ArrangementLine,
            OrderKind.ArrangementCloseOrder => OrderType.ArrangementCloseOrder,
            OrderKind.ArrangementLoose => OrderType.ArrangementLoose,
            OrderKind.ArrangementCircular => OrderType.ArrangementCircular,
            OrderKind.ArrangementSchiltron => OrderType.ArrangementSchiltron,
            OrderKind.ArrangementVee => OrderType.ArrangementVee,
            OrderKind.ArrangementColumn => OrderType.ArrangementColumn,
            OrderKind.ArrangementScatter => OrderType.ArrangementScatter,
            OrderKind.FireAtWill => OrderType.FireAtWill,
            OrderKind.HoldFire => OrderType.HoldFire,
            OrderKind.Mount => OrderType.Mount,
            OrderKind.Dismount => OrderType.Dismount,
            OrderKind.LookAtEnemy => OrderType.LookAtEnemy,
            OrderKind.AIControlOn => OrderType.AIControlOn,
            OrderKind.AIControlOff => OrderType.AIControlOff,
            _ => throw new ArgumentOutOfRangeException(nameof(order), order, "The order needs a place, an agent or a target.")
        };

    private FormationTroop TroopOf(Formation formation)
    {
        if (!_troops.TryGetValue(formation, out var troop))
        {
            troop = new FormationTroop(formation);
            _troops.Add(formation, troop);
        }

        return troop;
    }

    private WorldPosition ToWorld(GroundPoint point) =>
        new(_mission.Scene, UIntPtr.Zero, new Vec3(point.Position.X, point.Position.Y, point.Height), false);

    private void Command(IReadOnlyList<ITroop> troops, bool isVoiced, Action<OrderController> giveOrder)
    {
        var orders = Orders;
        var previousSelection = orders.SelectedFormations.ToList();
        var gestures = orders.BackupAndDisableGesturesEnabled();
        IsIssuing = true;
        try
        {
            Select(orders, troops.Select(FormationOf));
            if (orders.SelectedFormations.Count == 0)
            {
                return;
            }

            orders.RestoreGesturesEnabled(gestures && isVoiced);
            giveOrder(orders);
            orders.BackupAndDisableGesturesEnabled();
        }
        finally
        {
            Select(orders, previousSelection);
            orders.RestoreGesturesEnabled(gestures);
            IsIssuing = false;
        }
    }

    private static void Select(OrderController orders, IEnumerable<Formation> formations)
    {
        orders.ClearSelectedFormations();
        foreach (var formation in formations.Where(orders.IsFormationSelectable))
        {
            orders.SelectFormation(formation);
        }
    }
}
