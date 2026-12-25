using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using FluentAssertions.Execution;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MissionBattlefieldTests
{
    private const string EnemyInfantry = "\"target\":{\"side\":\"Enemy\",\"formation\":\"Infantry\"}";
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);

    private readonly GameBattle _battle = new();

    public static TheoryData<OrderKind, string, OrderType> Orders { get; } = new()
    {
        { OrderKind.Move, nameof(OrderController.SetOrderWithTwoPositions), OrderType.MoveToLineSegment },
        { OrderKind.MoveTo, nameof(OrderController.SetOrderWithPosition), OrderType.Move },
        { OrderKind.FollowMe, nameof(OrderController.SetOrderWithAgent), OrderType.FollowMe },
        { OrderKind.Charge, nameof(OrderController.SetOrder), OrderType.Charge },
        { OrderKind.Advance, nameof(OrderController.SetOrder), OrderType.Advance },
        { OrderKind.FallBack, nameof(OrderController.SetOrder), OrderType.FallBack },
        { OrderKind.StandYourGround, nameof(OrderController.SetOrder), OrderType.StandYourGround },
        { OrderKind.Retreat, nameof(OrderController.SetOrder), OrderType.Retreat },
        { OrderKind.ArrangementLine, nameof(OrderController.SetOrder), OrderType.ArrangementLine },
        { OrderKind.ArrangementCloseOrder, nameof(OrderController.SetOrder), OrderType.ArrangementCloseOrder },
        { OrderKind.ArrangementLoose, nameof(OrderController.SetOrder), OrderType.ArrangementLoose },
        { OrderKind.ArrangementCircular, nameof(OrderController.SetOrder), OrderType.ArrangementCircular },
        { OrderKind.ArrangementSchiltron, nameof(OrderController.SetOrder), OrderType.ArrangementSchiltron },
        { OrderKind.ArrangementVee, nameof(OrderController.SetOrder), OrderType.ArrangementVee },
        { OrderKind.ArrangementColumn, nameof(OrderController.SetOrder), OrderType.ArrangementColumn },
        { OrderKind.ArrangementScatter, nameof(OrderController.SetOrder), OrderType.ArrangementScatter },
        { OrderKind.FireAtWill, nameof(OrderController.SetOrder), OrderType.FireAtWill },
        { OrderKind.HoldFire, nameof(OrderController.SetOrder), OrderType.HoldFire },
        { OrderKind.Mount, nameof(OrderController.SetOrder), OrderType.Mount },
        { OrderKind.Dismount, nameof(OrderController.SetOrder), OrderType.Dismount },
        { OrderKind.LookAtEnemy, nameof(OrderController.SetOrder), OrderType.LookAtEnemy },
        { OrderKind.LookAtDirection, nameof(OrderController.SetOrderWithPosition), OrderType.LookAtDirection },
        { OrderKind.AIControlOn, nameof(OrderController.SetOrder), OrderType.AIControlOn },
        { OrderKind.AIControlOff, nameof(OrderController.SetOrder), OrderType.AIControlOff }
    };

    private IReadOnlyList<GameOrder> Received => _battle.Orders.Received;

    [Fact]
    public void No_order_is_left_without_a_test() =>
        Orders.Select(row => (OrderKind)row[0]).Concat(MissionSiegeTests.Orders.Select(row => (OrderKind)row[0])).Should().BeEquivalentTo(
            Enum.GetValues(typeof(OrderKind)).Cast<OrderKind>().Except([OrderKind.Circle, OrderKind.Protect, OrderKind.Surround, OrderKind.TakeAim, OrderKind.Volley, OrderKind.FireInVolleys, OrderKind.Skirmish, OrderKind.Melee, OrderKind.Split, OrderKind.Unite, OrderKind.ArrangementArc, OrderKind.ArrangementWideArc, OrderKind.ArrangementConvexArc]),
            "a new order has to be described in the table above or in the tests of the siege, unless it consists of the others");

    [Theory]
    [MemberData(nameof(Orders))]
    public void Spoken_order_becomes_the_same_order_of_the_game(OrderKind order, string method, OrderType type)
    {
        _battle.SelectSilently(_battle.Infantry, _battle.HorseArchers);

        Start(order, order == OrderKind.MoveTo ? EnemyInfantry : null);

        using var scope = new AssertionScope();
        Received[0].ToString().Should().Be($"{method}({type})");
        Received.Should().HaveCount(order == OrderKind.MoveTo ? 2 : 1);
        Received.Should().OnlyContain(received => received.Formations.Single() == _battle.Cavalry, "nobody else was named");
        Received.Should().OnlyContain(received => received.IsIssuing, "the behavior must not take the order for a manual one");
        Received[0].IsVoiced.Should().BeTrue();
        _battle.RejectedByGame.Should().BeEmpty();
        _battle.Orders.SelectedFormations.Should().Equal(_battle.Infantry, _battle.HorseArchers);
        _battle.Orders.BackupAndDisableGesturesEnabled().Should().BeTrue();
        _battle.Field.IsIssuing.Should().BeFalse();
    }

    [Theory]
    [InlineData(OrderKind.Charge, OrderType.Charge)]
    [InlineData(OrderKind.Advance, OrderType.Advance)]
    public void Attack_on_a_named_enemy_passes_the_target(OrderKind order, OrderType type)
    {
        Start(order, EnemyInfantry);

        var received = Received.Should().ContainSingle().Subject;
        received.ToString().Should().Be($"{nameof(OrderController.SetOrderWithFormation)}({type})");
        received.Target.Should().BeSameAs(_battle.Enemy);
        received.Formations.Should().Equal(_battle.Cavalry);
        _battle.RejectedByGame.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, "SetOrder(Charge)")]
    [InlineData(EnemyInfantry, "SetOrderWithFormation(Charge)")]
    public void Hand_to_hand_fight_is_a_charge_without_shooting(string? enemy, string charge)
    {
        Start(OrderKind.Melee, enemy);

        Received.Select(received => received.ToString()).Should().Equal(charge, "SetOrder(HoldFire)");
        Received.Should().OnlyContain(received => received.Formations.Single() == _battle.Cavalry);
        _battle.RejectedByGame.Should().BeEmpty();
    }

    [Fact]
    public void Archers_shoot_again_as_soon_as_the_hand_to_hand_fight_is_over()
    {
        Start(OrderKind.Melee);
        FightHandToHand(MovementOrder.MovementOrderEnum.Charge);
        _battle.Field.Tick(1);
        Received.Should().HaveCount(2, "the fight goes on");

        FightHandToHand(MovementOrder.MovementOrderEnum.Move);
        _battle.Field.Tick(2);
        _battle.Field.Tick(3);

        Received.Skip(2).Should().ContainSingle().Which.ToString().Should().Be("SetOrder(FireAtWill)");
    }

    [Fact]
    public void Archers_told_to_hold_fire_before_the_fight_hold_it_afterwards()
    {
        FightHandToHand(MovementOrder.MovementOrderEnum.Stop);
        Start(OrderKind.Melee);
        FightHandToHand(MovementOrder.MovementOrderEnum.Move);

        _battle.Field.Tick(1);

        Received.Should().HaveCount(2);
    }

    private void FightHandToHand(MovementOrder.MovementOrderEnum movement) =>
        _battle.Cavalry
            .With("FiringOrder", FiringOrder.FiringOrderHoldYourFire)
            .With("_movementOrder", ((object)default(MovementOrder)).With("OrderEnum", movement));

    [Fact]
    public void The_game_itself_checks_that_the_method_takes_the_order()
    {
        _battle.Orders.SetOrder(OrderType.ChargeWithTarget);

        _battle.RejectedByGame.Should().ContainSingle("the other tests rely on this list being filled by the code of the game");
    }

    [Fact]
    public void Follow_me_leads_to_the_player()
    {
        Start(OrderKind.FollowMe);

        Received.Single().Agent.Should().BeSameAs(_battle.Player);
    }

    [Theory]
    [InlineData(OrderKind.Move, 2)]
    [InlineData(OrderKind.LookAtDirection, 1)]
    public void Point_under_the_crosshair_is_passed_as_is(OrderKind order, int points)
    {
        Start(order);

        Received.Single().Points.Should().Equal(Enumerable.Repeat(new Vec2(70, 80), points));
    }

    [Fact]
    public void Move_stops_before_the_edge_of_the_battlefield()
    {
        _battle.Field.Move(Troops(_battle.Cavalry), new GroundPoint(new FieldVector(900, 80), 0));

        Received.Single().Points.Should().OnlyContain(point => point.x < GameBattle.HalfField && point.x > GameBattle.HalfField - 10 && point.y == 80);
    }

    [Fact]
    public void Several_formations_line_up_from_left_to_right()
    {
        _battle.Field.FormUp(Troops(_battle.Cavalry, _battle.Infantry), new FieldVector(0, 100), new FieldVector(0, 1), false);

        Received.Select(received => received.ToString()).Should().Equal("SetOrderWithTwoPositions(MoveToLineSegment)", "SetOrder(LookAtEnemy)");
        Received.Should().OnlyContain(received => received.Formations.SequenceEqual(new[] { _battle.Cavalry, _battle.Infantry }));
        var line = Received[0].Points;
        var halfLine = (20 + OrderController.FormationGapInLine + 20) / 2;
        line.Should().Equal(new Vec2(-halfLine, 100), new Vec2(halfLine, 100));
        _battle.RejectedByGame.Should().BeEmpty();
    }

    [Fact]
    public void Fixed_facing_turns_to_the_new_front()
    {
        _battle.Cavalry.With("FacingOrder", FacingOrder.FacingOrderLookAtDirection(new Vec2(0, -1)));

        _battle.Field.FormUp(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(1, 0), false);

        Received.Select(received => received.ToString()).Should().Equal("SetOrderWithPosition(Move)", "SetOrderWithPosition(LookAtDirection)");
        (Received[1].Points.Single() - _battle.Cavalry.OrderPosition).Normalized().Should().Be(new Vec2(1, 0));
    }

    [Fact]
    public void Facing_set_by_another_mod_during_a_charge_is_not_the_wish_of_the_player()
    {
        _battle.Field.Issue(Troops(_battle.Cavalry), OrderKind.Charge);
        _battle.Cavalry.With("FacingOrder", FacingOrder.FacingOrderLookAtDirection(new Vec2(0, -1)));

        _battle.Field.FormUp(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(1, 0), false);

        Received.Last().ToString().Should().Be("SetOrder(LookAtEnemy)");
    }

    [Fact]
    public void Riders_breaking_through_look_ahead_and_turn_to_the_enemy_only_afterwards()
    {
        MoveTheCavalry();
        _battle.SetTime(10);
        _battle.Field.RideThrough(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(0, 1));
        _battle.Cavalry.With("FacingOrder", FacingOrder.FacingOrderLookAtDirection(new Vec2(0, 1)));
        _battle.SetTime(12);
        _battle.Field.RideThrough(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(0, 1));
        _battle.Field.Tick(14);
        Received.Select(received => received.ToString()).Should().Equal(
            ["SetOrderWithPosition(Move)", "SetOrderWithPosition(LookAtDirection)", "SetOrderWithPosition(Move)", "SetOrderWithPosition(LookAtDirection)"],
            "a formation that turns round among the enemies stops there");

        _battle.Field.Tick(16);
        _battle.Field.Tick(17);

        Received.Skip(4).Should().ContainSingle("the facing was free before the ride").Which.ToString().Should().Be("SetOrder(LookAtEnemy)");
        _battle.RejectedByGame.Should().BeEmpty();
    }

    [Fact]
    public void Facing_fixed_by_the_player_stays_fixed_after_the_ride()
    {
        MoveTheCavalry();
        _battle.Cavalry.With("FacingOrder", FacingOrder.FacingOrderLookAtDirection(new Vec2(0, 1)));
        _battle.SetTime(10);
        _battle.Field.RideThrough(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(0, 1));

        _battle.Field.Tick(20);

        Received.Should().HaveCount(2);
    }

    private void MoveTheCavalry() =>
        _battle.Cavalry.With("_movementOrder", ((object)default(MovementOrder)).With("OrderEnum", MovementOrder.MovementOrderEnum.Move));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_the_first_command_of_a_march_is_voiced(bool isCorrection)
    {
        _battle.Field.FormUp(Troops(_battle.Cavalry), new FieldVector(0, 100), new FieldVector(0, 1), isCorrection);

        Received.Select(received => received.IsVoiced).Should().Equal(!isCorrection, false);
    }

    [Fact]
    public void Number_of_a_group_is_its_place_in_the_team_and_not_among_the_living()
    {
        _battle.AddOwn(FormationClass.Infantry, 100, 0, units: 0);
        var sixth = _battle.AddOwn(FormationClass.Infantry, 120, 0);

        StartFor("Group6", OrderKind.Charge);

        sixth.Index.Should().Be(5, "the key 6 of the game selects the formation with this index");
        Received.Should().ContainSingle().Which.Formations.Should().Equal(sixth);
    }

    [Fact]
    public void Second_archers_are_the_next_group_with_archers()
    {
        _battle.AddOwn(FormationClass.Ranged, 100, 0, units: 0);
        _battle.AddOwn(FormationClass.Ranged, 110, 0, isCommanded: false);
        var archers = _battle.AddOwn(FormationClass.Ranged, 120, 0);

        StartFor("Ranged2", OrderKind.Charge);

        Received.Should().ContainSingle().Which.Formations.Should().Equal(archers);
    }

    [Fact]
    public void Strike_waits_for_the_first_blow_of_another_group()
    {
        _battle.SetTime(100);
        var executor = new PlanExecutor(_battle.Field, message => throw new InvalidOperationException(message));
        executor.Start(
            VoicePlan.Parse("""
                {"groups":[
                    {"formations":["Group1"],"steps":[{"order":"Charge"}]},
                    {"formations":["Group3"],"steps":[{"order":"Charge","waitFor":{"event":"Engaged","formation":"Group1"}}]}]}
                """),
            Hill,
            100);
        executor.Tick(101);
        Received.Should().ContainSingle("the infantry has only started its charge").Which.Formations.Should().Equal(_battle.Infantry);

        _battle.HitInMelee(_battle.Infantry);
        executor.Tick(102);

        Received.Should().HaveCount(2);
        Received[1].Formations.Should().Equal(_battle.Cavalry);
    }

    [Fact]
    public void Report_tells_where_the_troops_are_and_what_they_do()
    {
        _battle.StandAt(0, 100);
        _battle.Shoot(_battle.Archers, 0.4f);
        _battle.HitInMelee(_battle.HorseArchers);
        _battle.Cavalry.With("CachedCurrentVelocity", new Vec2(0, 3));
        _battle.FollowThePlayer(_battle.Infantry);

        var report = _battle.Field.ReportToPlayer()!;

        report.Troops.Select(troop => (troop.Kind, troop.Bearing, troop.Activity)).Should().Equal(
            (FormationKind.Infantry, Bearing.Behind, TroopActivity.FollowingPlayer),
            (FormationKind.Ranged, Bearing.Behind, TroopActivity.Shooting),
            (FormationKind.Cavalry, Bearing.BehindLeft, TroopActivity.Moving),
            (FormationKind.HorseArcher, Bearing.BehindRight, TroopActivity.Fighting));
        report.Troops[1].Distance.Should().Be(120);
        report.Enemy!.Bearing.Should().Be(Bearing.Ahead);
        report.Enemy.Distance.Should().Be(200);
    }

    [Fact]
    public void Troops_out_of_the_players_command_get_nothing()
    {
        var foreign = _battle.AddOwn(FormationClass.Infantry, 100, 0, isCommanded: false);

        _battle.Field.Issue(Troops(foreign), OrderKind.Charge);

        Received.Should().BeEmpty();
        _battle.Field.CommandedTroops.Should().HaveCount(4);
        _battle.Field.FriendlyTroops.Should().HaveCount(5);
    }

    [Fact]
    public void Empty_formations_are_not_troops()
    {
        _battle.AddOwn(FormationClass.Infantry, 100, 0, units: 0);

        _battle.Field.CommandedTroops.Select(troop => troop.Kind).Should().Equal(
            FormationKind.Infantry, FormationKind.Ranged, FormationKind.Cavalry, FormationKind.HorseArcher);
    }

    [Fact]
    public void Only_formations_of_hostile_teams_are_enemies() =>
        _battle.Field.EnemyTroops.Cast<FormationTroop>().Select(troop => troop.Formation).Should().Equal(_battle.Enemy);

    private IReadOnlyList<ITroop> Troops(params Formation[] formations) => _battle.Field.Troops(formations);

    private void Start(OrderKind order, string? target = null) => StartFor("Cavalry", order, target);

    private void StartFor(string formation, OrderKind order, string? target = null)
    {
        var plan = $$"""{"groups":[{"formations":["{{formation}}"],"steps":[{"order":"{{order}}"{{(target is null ? "" : $",{target}")}}}]}]}""";
        new PlanExecutor(_battle.Field, message => throw new InvalidOperationException(message)).Start(VoicePlan.Parse(plan), Hill, 0);
    }
}
