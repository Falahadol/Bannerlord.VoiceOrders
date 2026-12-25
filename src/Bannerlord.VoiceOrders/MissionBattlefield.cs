using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Shooting;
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
    private const int UsualTroops = 4;

    private readonly Mission _mission;
    private readonly Dictionary<Formation, FormationTroop> _troops = new();
    private readonly HashSet<FormationTroop> _holdingFireAfterVolley = new();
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

    public Viewpoint? PlayerViewpoint =>
        _mission.MainAgent is { } player
            ? new Viewpoint(player.Position.AsVec2.ToField(), _mission.GetCameraFrame().rotation.s.AsVec2.ToField().Left.DirectionOr(new FieldVector(0, 1)))
            : null;

    private OrderController Orders => _mission.PlayerTeam.PlayerOrderController;

    public IReadOnlyList<ITroop> Troops(IEnumerable<Formation> formations) =>
        formations
            .Where(formation => formation.CountOfUnits > 0 && formation.CachedAveragePosition.IsValid)
            .Select(TroopOf)
            .ToList();

    public BattleReport? ReportToPlayer() =>
        PlayerViewpoint is { } player ? BattleReport.Of(this, player) : null;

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
        Notice(troops, OrderType.MoveToLineSegment);
        Command(troops, true, orders => orders.SetOrderWithTwoPositions(OrderType.MoveToLineSegment, position, position));
    }

    public void FormUp(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing, bool isCorrection)
    {
        var isFacingFixed = troopsFromLeftToRight.Cast<FormationTroop>().Any(troop => troop.IsFacingFixed);
        SendTo(troopsFromLeftToRight, frontCenter, facing, !isCorrection);
        Notice(troopsFromLeftToRight, OrderType.Move);
        if (isFacingFixed)
        {
            KeepFacing(troopsFromLeftToRight, frontCenter, facing);
        }
        else
        {
            Command(troopsFromLeftToRight, false, orders => orders.SetOrder(OrderType.LookAtEnemy));
        }
    }

    public void RideThrough(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing)
    {
        var facingBefore = troopsFromLeftToRight.Cast<FormationTroop>().Select(troop => (Troop: troop, troop.IsFacingFixed)).ToList();
        var starting = facingBefore.Where(before => before.Troop.Dash.WasFacingFixed is null).Select(before => before.Troop).ToList();
        SendTo(troopsFromLeftToRight, frontCenter, facing, false);
        Notice(starting, OrderType.Move);
        KeepFacing(troopsFromLeftToRight, frontCenter, facing);
        foreach (var (troop, isFacingFixed) in facingBefore)
        {
            troop.Dash.RideOn(isFacingFixed, _mission.CurrentTime);
        }
    }

    private void SendTo(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing, bool isVoiced)
    {
        var formations = troopsFromLeftToRight.Select(FormationOf).ToList();
        var center = PlaceAt(formations[0], frontCenter);

        Command(troopsFromLeftToRight, isVoiced, orders =>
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
    }

    private void KeepFacing(IReadOnlyList<ITroop> troopsFromLeftToRight, FieldVector frontCenter, FieldVector facing)
    {
        var formations = troopsFromLeftToRight.Select(FormationOf).ToList();
        var facingPoint = PlaceAt(formations[0], frontCenter);
        facingPoint.SetVec2(formations.OrderByDescending(formation => formation.CountOfUnitsWithoutDetachedOnes).First().OrderPosition + facing.ToGame() * FacingPointDistance);
        Command(troopsFromLeftToRight, false, orders => orders.SetOrderWithPosition(OrderType.LookAtDirection, facingPoint));
    }

    private static WorldPosition PlaceAt(Formation formation, FieldVector position)
    {
        var place = formation.CachedMedianPosition;
        place.SetVec2(position.ToGame());
        return place;
    }

    public void LookAt(IReadOnlyList<ITroop> troops, GroundPoint point)
    {
        Notice(troops, OrderType.LookAtDirection);
        Command(troops, true, orders => orders.SetOrderWithPosition(OrderType.LookAtDirection, ToWorld(point)));
    }

    public void Tick(float now)
    {
        foreach (var troop in _troops.Values)
        {
            troop.Fire.Tick(now);
        }

        var finished = _holdingFireAfterVolley.Where(troop => !troop.Fire.IsUnderCommand).ToList();
        if (finished.Count > 0)
        {
            Command(finished, false, orders => orders.SetOrder(OrderType.HoldFire));
            _holdingFireAfterVolley.ExceptWith(finished);
        }

        foreach (var troop in _troops.Values)
        {
            if (troop.Blades.Tick(now))
            {
                Command([troop], false, orders => orders.SetOrder(OrderType.FireAtWill));
            }

            if (troop.Dash.Tick(now))
            {
                Command([troop], false, orders => orders.SetOrder(OrderType.LookAtEnemy));
            }
        }
    }

    public void StandDown()
    {
        _holdingFireAfterVolley.Clear();
        foreach (var troop in _troops.Values)
        {
            troop.Fire.Stop();
            troop.Dash.Stop();
        }
    }

    public void Notice(IReadOnlyList<ITroop> troops, OrderType order)
    {
        foreach (var troop in troops.Cast<FormationTroop>())
        {
            troop.Obey(order);
            if (order is OrderType.ArrangementLine or OrderType.ArrangementCloseOrder or OrderType.ArrangementLoose or OrderType.ArrangementCircular or OrderType.ArrangementSchiltron or OrderType.ArrangementVee or OrderType.ArrangementColumn or OrderType.ArrangementScatter)
            {
                troop.Straighten();
            }
        }

        if (order is not (OrderType.FireAtWill or OrderType.HoldFire or OrderType.Charge or OrderType.ChargeWithTarget or OrderType.Retreat or OrderType.AIControlOn))
        {
            return;
        }

        foreach (var troop in troops.Cast<FormationTroop>())
        {
            troop.Fire.Stop();
            _holdingFireAfterVolley.Remove(troop);
        }
    }

    public void Engage(IReadOnlyList<ITroop> troops, OrderKind order, ITroop target)
    {
        if (order == OrderKind.Melee)
        {
            FightHandToHand(troops, () => Engage(troops, OrderKind.Charge, target));
            return;
        }

        if (order.IsAboutVolleys())
        {
            FireByCommand(troops, order);
            foreach (var troop in troops)
            {
                FormationOf(troop).SetTargetFormation(FormationOf(target));
            }

            return;
        }

        Notice(troops, ToGame(order));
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
    }

    public void Issue(IReadOnlyList<ITroop> troops, OrderKind order)
    {
        if (order == OrderKind.Melee)
        {
            FightHandToHand(troops, () => Issue(troops, OrderKind.Charge));
            return;
        }

        if (order.IsAboutVolleys())
        {
            FireByCommand(troops, order);
            return;
        }

        if (order.IsArc())
        {
            Issue(troops, OrderKind.ArrangementLine);
            foreach (var troop in troops.Cast<FormationTroop>())
            {
                troop.Bend(Arc.Of(order));
            }

            return;
        }

        if (order == OrderKind.FollowMe)
        {
            Command(troops, true, orders => orders.SetOrderWithAgent(OrderType.FollowMe, _mission.MainAgent));
            return;
        }

        Notice(troops, ToGame(order));
        Command(troops, true, orders => orders.SetOrder(ToGame(order)));
    }

    public ITroop? SeparateRightHalf(ITroop troop)
    {
        var formation = FormationOf(troop);
        var free = _mission.PlayerTeam.FormationsIncludingEmpty
            .Where(other => other.CountOfUnits == 0)
            .OrderBy(other => other.Index < UsualTroops)
            .ThenBy(other => other.Index)
            .FirstOrDefault();
        var men = MenOf(formation);
        var toTheRight = formation.Direction.RightVec();
        var leaving = men
            .Where(man => man != _mission.MainAgent && man != formation.Captain)
            .OrderByDescending(man => man.Position.AsVec2.DotProduct(toTheRight))
            .Take(men.Count / 2)
            .ToList();
        if (free is null || leaving.Count == 0)
        {
            return null;
        }

        Transfer(troop, free, leaving, men);
        if (free.PlayerOwner != formation.PlayerOwner)
        {
            free.PlayerOwner = formation.PlayerOwner;
        }

        formation.ForceCalculateCaches();
        free.ForceCalculateCaches();
        var separated = TroopOf(free);
        separated.TakeAfter((FormationTroop)troop, _mission.CurrentTime);
        return separated;
    }

    public void Unite(ITroop troop, IReadOnlyList<ITroop> others)
    {
        var formation = FormationOf(troop);
        foreach (var other in others)
        {
            var men = MenOf(FormationOf(other));
            Transfer(other, formation, men, men);
        }

        formation.ForceCalculateCaches();
    }

    private static List<Agent> MenOf(Formation formation)
    {
        var men = new List<Agent>();
        formation.ApplyActionOnEachUnit(men.Add);
        return men;
    }

    private void Transfer(ITroop from, Formation to, IReadOnlyCollection<Agent> leaving, IEnumerable<Agent> everyone) =>
        Command([from], false, orders => orders.TransferUnitWithPriorityFunction(to, leaving.Count, false, false, false, false, false, false, false, everyone.Except(leaving).ToList()));

    private void FightHandToHand(IReadOnlyList<ITroop> troops, Action charge)
    {
        var shootingAtWill = troops.Cast<FormationTroop>().Where(troop => troop.Blades.IsShootingAtWillOtherwise).ToList();
        charge();
        Command(troops, false, orders => orders.SetOrder(OrderType.HoldFire));
        foreach (var troop in troops.Cast<FormationTroop>())
        {
            troop.Blades.Draw(shootingAtWill.Contains(troop));
        }
    }

    private void FireByCommand(IReadOnlyList<ITroop> troops, OrderKind order)
    {
        foreach (var troop in troops.Cast<FormationTroop>())
        {
            if (order != OrderKind.Volley)
            {
                _holdingFireAfterVolley.Remove(troop);
            }
            else if (!troop.Fire.IsUnderCommand && troop.Formation.FiringOrder.OrderType == OrderType.HoldFire)
            {
                _holdingFireAfterVolley.Add(troop);
            }

            Give(troop.Fire, order, _mission.CurrentTime);
        }

        Command(troops, order != OrderKind.TakeAim, orders => orders.SetOrder(OrderType.FireAtWill));
    }

    private static void Give(TroopFire fire, OrderKind order, float now)
    {
        switch (order)
        {
            case OrderKind.TakeAim:
                fire.Aim(now);
                break;
            case OrderKind.Volley:
                fire.Volley(now);
                break;
            default:
                fire.FireInVolleys(now);
                break;
        }
    }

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
