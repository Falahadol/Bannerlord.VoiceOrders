using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PlanExecutorTests
{
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);

    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0);
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 0, -20) { MissileRange = 100 };
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0);
    private readonly FakeTroop _enemyInfantry = new(FormationKind.Infantry, 0, 300) { Facing = FakeTroop.South, Width = 60 };
    private float _now = 100;

    public PlanExecutorTests()
    {
        _field.Own.AddRange(new[] { _infantry, _archers, _cavalry });
        _field.Enemies.Add(_enemyInfantry);
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Fact]
    public void Archers_run_into_range_then_stop_then_shoot()
    {
        Start("""[{"formations":["Ranged"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":"MissileRange"},{"order":"StandYourGround"},{"order":"FireAtWill"}]}]""");

        IssuedOrders().Should().Equal(new[] { OrderKind.MoveTo }, "the next step waits for the arrival");
        _field.Orders[0].Point.DistanceTo(new FieldVector(0, 208)).Should().BeLessThan(0.1f, "the enemy front is at 298 and archers stop at 90% of their range");
        _field.Orders[0].Facing.DistanceTo(FakeTroop.North).Should().BeLessThan(0.01f);

        Wait(5);
        IssuedOrders().Should().Equal(OrderKind.MoveTo);

        Arrive(_archers, 0, 206);
        IssuedOrders().Should().Equal(OrderKind.MoveTo, OrderKind.StandYourGround, OrderKind.FireAtWill);
    }

    [Fact]
    public void Archers_already_in_range_stay_where_they_are()
    {
        _archers.Position = new FieldVector(0, 200);

        Start("""[{"formations":["Ranged"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":"MissileRange"},{"order":"FireAtWill"}]}]""");
        Wait(2);

        IssuedOrders().Should().Equal(OrderKind.StandYourGround, OrderKind.FireAtWill);
    }

    [Fact]
    public void Archers_stop_when_the_enemy_comes_to_them()
    {
        Start("""[{"formations":["Ranged"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":"MissileRange"},{"order":"FireAtWill"}]}]""");

        _enemyInfantry.Position = new FieldVector(0, 60);
        Wait(2);
        _archers.HasArrived = true;
        Wait(2);

        IssuedOrders().Should().Equal(OrderKind.MoveTo, OrderKind.StandYourGround, OrderKind.FireAtWill);
    }

    [Fact]
    public void Archers_without_ammunition_say_so()
    {
        _archers.MissileRange = 0;

        Start("""[{"formations":["Ranged"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":"MissileRange"},{"order":"FireAtWill"}]}]""");

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Ranged: nothing to shoot with");
    }

    [Theory]
    [InlineData("Left", -70, 1)]
    [InlineData("Right", 70, -1)]
    public void Flanks_are_as_seen_by_the_approaching_troop(string approach, float expectedX, float expectedFacingX)
    {
        _cavalry.Position = new FieldVector(0, 0);

        Start($$"""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"approach":"{{approach}}"}]}]""");

        _field.Orders.Single().Point.DistanceTo(new FieldVector(expectedX, 300)).Should().BeLessThan(0.1f, "half of the enemy width is 30 and the gap is 40");
        _field.Orders.Single().Facing.DistanceTo(new FieldVector(expectedFacingX, 0)).Should().BeLessThan(0.01f);
    }

    [Fact]
    public void Flank_does_not_drift_while_the_cavalry_goes_around()
    {
        _cavalry.Position = new FieldVector(0, 0);
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"approach":"Left"}]}]""");

        _cavalry.Position = new FieldVector(-60, 250);
        Wait(6);

        _field.Orders.Should().ContainSingle("the axis was fixed when the step started");
    }

    [Fact]
    public void Cavalry_reaches_the_rear_around_the_enemy_instead_of_through_it()
    {
        _cavalry.Position = new FieldVector(0, 0);
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"approach":"Rear"},{"order":"Charge","target":{"side":"Enemy","formation":"All"}}]}]""");

        for (var leg = 0; leg < 5 && _field.Orders.Last().Order == OrderKind.MoveTo; leg++)
        {
            Arrive(_cavalry, _field.Orders.Last().Point.X, _field.Orders.Last().Point.Y);
        }

        var stops = _field.Orders.Where(order => order.Order == OrderKind.MoveTo).Select(order => order.Point).ToList();
        stops.Should().HaveCountGreaterThan(1);
        stops.Take(stops.Count - 1).Should().OnlyContain(stop => System.Math.Abs(stop.X) >= 70 - 0.1f, "the enemy line ends at 30 and the gap is 40");
        stops.Last().DistanceTo(new FieldVector(0, 342)).Should().BeLessThan(0.1f, "the enemy looks south, its rear is north");
        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Skip(1).Where(order => order.Order == OrderKind.MoveTo).Should().OnlyContain(order => order.IsCorrection);
    }

    [Theory]
    [InlineData("Left", -20.5f, 2)]
    [InlineData("Right", 20.5f, 2)]
    [InlineData("Rear", 0, -7)]
    [InlineData("Front", 0, 11)]
    public void Sides_of_an_own_troop_follow_its_facing(string approach, float right, float forward)
    {
        _infantry.Facing = new FieldVector(1, 0);
        _cavalry.Width = 11;

        Start($$"""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Infantry"},"approach":"{{approach}}"}]}]""");

        _field.Orders.Single().Point.DistanceTo(new FieldVector(forward, -right)).Should().BeLessThan(0.1f);
        _field.Orders.Single().Facing.Should().Be(_infantry.Facing);
    }

    [Fact]
    public void Archers_follow_the_infantry_until_it_stops()
    {
        Start("""[{"formations":["Infantry"],"steps":[{"order":"Move"}]},{"formations":["Ranged"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Infantry"},"approach":"Rear"},{"order":"FireAtWill"}]}]""");

        _infantry.Position = new FieldVector(40, 40);
        _archers.HasArrived = true;
        Wait(3);
        IssuedOrders().Should().Equal(new[] { OrderKind.Move, OrderKind.MoveTo, OrderKind.MoveTo }, "the infantry has moved on");

        _infantry.HasArrived = true;
        _archers.HasArrived = true;
        Wait(2);
        IssuedOrders().Last().Should().Be(OrderKind.FireAtWill);
    }

    [Fact]
    public void Small_movements_of_the_target_do_not_repeat_the_order()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":100}]}]""");

        _enemyInfantry.Position += new FieldVector(0, 3);
        Wait(6);

        _field.Orders.Should().ContainSingle();
    }

    [Fact]
    public void Destination_is_corrected_at_most_every_couple_of_seconds()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":100}]}]""");

        for (var second = 0; second < 8; second++)
        {
            _enemyInfantry.Position += new FieldVector(0, 10);
            _cavalry.Position += new FieldVector(0, 5);
            Wait(1);
        }

        _field.Orders.Should().HaveCount(5, "one order and a correction every two seconds");
    }

    [Fact]
    public void Destination_stays_inside_the_battle_boundaries()
    {
        _field.HalfSize = 320;

        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"approach":"Rear"}]}]""");
        for (var leg = 0; leg < 5; leg++)
        {
            Arrive(_cavalry, _field.Orders.Last().Point.X, _field.Orders.Last().Point.Y);
        }

        _field.Orders.Should().OnlyContain(order => order.Point.Y <= 320);
        _field.Orders.Last().Point.Y.Should().Be(320);
    }

    [Fact]
    public void Several_formations_form_one_line_in_their_current_order()
    {
        Start("""[{"formations":["Infantry","Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"},"distance":50}]}]""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_cavalry, _infantry);
    }

    [Fact]
    public void Nobody_named_means_everybody()
    {
        Start("""[{"formations":[],"steps":[{"order":"Move"}]}]""");

        var order = _field.Orders.Should().ContainSingle().Subject;
        order.Troops.Should().Equal(_infantry, _archers, _cavalry);
        order.Point.Should().Be(Hill.Position);
    }

    [Fact]
    public void Troop_named_separately_is_left_out_of_the_general_movement()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"StandYourGround"}]},{"formations":["All"],"steps":[{"order":"Charge"}]}]""");

        _field.Orders.Single(order => order.Order == OrderKind.Charge).Troops.Should().Equal(_infantry, _archers);
        _field.Orders.Single(order => order.Order == OrderKind.StandYourGround).Troops.Should().Equal(_cavalry);
    }

    [Fact]
    public void Troop_told_only_to_shoot_still_joins_the_general_movement()
    {
        Start("""[{"formations":["All"],"steps":[{"order":"FollowMe"}]},{"formations":["Ranged"],"steps":[{"order":"FireAtWill"}]}]""");

        _field.Orders.Single(order => order.Order == OrderKind.FollowMe).Troops.Should().Contain(_archers);
    }

    [Fact]
    public void Steps_without_movement_follow_at_once()
    {
        Start("""[{"formations":["Infantry"],"steps":[{"order":"ArrangementCloseOrder"},{"order":"Advance"}]}]""");

        IssuedOrders().Should().Equal(OrderKind.ArrangementCloseOrder, OrderKind.Advance);
    }

    [Fact]
    public void Elapsed_counts_from_the_previous_step()
    {
        Start("""[{"formations":["Ranged"],"steps":[{"order":"Move"},{"order":"FireAtWill"},{"order":"FallBack","waitFor":{"event":"Elapsed","seconds":20}}]}]""");
        _archers.Position += new FieldVector(0, 5);
        Wait(9);
        Arrive(_archers, 70, 80);
        IssuedOrders().Should().Equal(OrderKind.Move, OrderKind.FireAtWill);

        Wait(18);
        IssuedOrders().Should().NotContain(OrderKind.FallBack);

        Wait(4);
        IssuedOrders().Last().Should().Be(OrderKind.FallBack);
    }

    [Fact]
    public void Own_condition_replaces_waiting_for_the_arrival()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"Move"},{"order":"Charge","waitFor":{"event":"Elapsed","seconds":3}}]}]""");

        Wait(4);

        IssuedOrders().Should().Equal(OrderKind.Move, OrderKind.Charge);
        _cavalry.HasArrived.Should().BeFalse();
    }

    [Fact]
    public void Waits_until_the_enemy_is_close()
    {
        Start("""[{"formations":["Ranged"],"steps":[{"order":"HoldFire"},{"order":"FireAtWill","waitFor":{"event":"EnemyWithin","meters":50}}]}]""");

        _enemyInfantry.Position = new FieldVector(0, 33);
        Wait(1);
        IssuedOrders().Should().Equal(new[] { OrderKind.HoldFire }, "the enemy front is 51 m away");

        _enemyInfantry.Position = new FieldVector(0, 31);
        Wait(1);
        IssuedOrders().Should().Equal(OrderKind.HoldFire, OrderKind.FireAtWill);
    }

    [Theory]
    [InlineData("""{"formations":["Infantry"],"steps":[{"order":"Move"}]}""", """{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"Infantry"}}]}""")]
    [InlineData("""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"Infantry"}}]}""", """{"formations":["Infantry"],"steps":[{"order":"Move"}]}""")]
    public void Waits_for_another_troop_regardless_of_the_group_order(string first, string second)
    {
        Start($"[{first},{second}]");
        Wait(3);
        IssuedOrders().Should().Equal(OrderKind.Move);

        Arrive(_infantry, 70, 80);
        Wait(1);
        IssuedOrders().Should().Equal(OrderKind.Move, OrderKind.Charge);
    }

    [Fact]
    public void Troop_that_cannot_get_through_carries_on_with_the_plan()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"Move"},{"order":"Charge"}]}]""");

        Wait(9);
        IssuedOrders().Should().Equal(OrderKind.Move);

        Wait(2);
        IssuedOrders().Should().Equal(OrderKind.Move, OrderKind.Charge);
    }

    [Theory]
    [InlineData("Infantry")]
    [InlineData("Cavalry")]
    public void Troop_that_cannot_get_through_does_not_hold_those_who_wait_for_it(string awaited)
    {
        Start("""[{"formations":["Infantry","Cavalry"],"steps":[{"order":"Move"}]}]""");
        Wait(3);
        Start($$"""[{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"{{awaited}}"} }]}]""");

        Wait(9);
        IssuedOrders().Should().Equal([OrderKind.Move], "the troop may still get through");

        Wait(3);
        IssuedOrders().Should().Equal([OrderKind.Move, OrderKind.Charge], "a troop that has got stuck will never arrive");
    }

    [Fact]
    public void Troop_that_sets_out_later_is_not_taken_for_a_stuck_one()
    {
        Start("""[{"formations":["Infantry"],"steps":[{"order":"Move","waitFor":{"event":"Elapsed","seconds":15}}]},{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"Infantry"}}]}]""");

        Wait(20);

        IssuedOrders().Should().Equal([OrderKind.Move], "the infantry stood still because it had no order to go yet");
    }

    [Fact]
    public void Troop_that_is_still_walking_is_waited_for()
    {
        Start("""[{"formations":["Infantry"],"steps":[{"order":"Move"}]},{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"Infantry"}}]}]""");

        for (var second = 0; second < 30; second++)
        {
            _infantry.Position += new FieldVector(0, 1);
            Wait(1);
        }

        IssuedOrders().Should().Equal(OrderKind.Move);
    }

    [Fact]
    public void Attacks_the_nearest_enemy_of_the_named_kind()
    {
        var far = new FakeTroop(FormationKind.Ranged, 0, 400);
        var near = new FakeTroop(FormationKind.Ranged, -50, 320);
        _field.Enemies.AddRange(new[] { far, near });

        Start("""[{"formations":["Cavalry"],"steps":[{"order":"Charge","target":{"side":"Enemy","formation":"Ranged"}}]}]""");

        _field.Orders.Should().ContainSingle().Which.Target.Should().Be(near);
    }

    [Fact]
    public void New_plan_replaces_the_old_one_only_for_the_troops_it_names()
    {
        Start("""[{"formations":["Infantry","Cavalry"],"steps":[{"order":"Move"},{"order":"Charge"}]}]""");
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"HoldFire"}]}]""");

        Arrive(_infantry, 70, 80);
        Arrive(_cavalry, 70, 80);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Last().Troops.Should().Equal(_infantry);
    }

    [Fact]
    public void Order_given_by_hand_cancels_the_rest_of_the_plan()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"Move"},{"order":"Charge"}]}]""");

        _executor.Cancel(new ITroop[] { _cavalry });
        Arrive(_cavalry, 70, 80);

        IssuedOrders().Should().Equal(OrderKind.Move);
    }

    [Fact]
    public void Dead_troops_receive_no_orders()
    {
        Start("""[{"formations":["Infantry","Cavalry"],"steps":[{"order":"Move"},{"order":"Charge"}]}]""");

        _infantry.UnitCount = 0;
        Arrive(_cavalry, 70, 80);

        _field.Orders.Last().Troops.Should().Equal(_cavalry);
    }

    [Fact]
    public void Survives_the_death_of_everyone_on_the_way()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"All"}},{"order":"Charge"}]}]""");

        _cavalry.UnitCount = 0;
        Wait(5);

        IssuedOrders().Should().Equal(OrderKind.MoveTo);
    }

    [Theory]
    [InlineData("""{"order":"MoveTo","target":{"side":"Enemy","formation":"HorseArcher"}}""", "Cavalry: the enemy has no HorseArcher")]
    [InlineData("""{"order":"Charge","target":{"side":"Enemy","formation":"Ranged"}}""", "Cavalry: the enemy has no Ranged")]
    [InlineData("""{"order":"MoveTo","target":{"side":"Own","formation":"HorseArcher"}}""", "Cavalry: we have no HorseArcher")]
    [InlineData("""{"order":"MoveTo","target":{"side":"Own","formation":"Cavalry"}}""", "Cavalry: a troop cannot move relative to itself")]
    [InlineData("""{"order":"MoveTo"}""", "Cavalry: it is not clear where to go")]
    [InlineData("""{"order":"Charge","waitFor":{"event":"Elapsed"}}""", "Cavalry: Elapsed has no value to wait for")]
    [InlineData("""{"order":"Charge","waitFor":{"event":"Arrived","formation":"HorseArcher"}}""", "Cavalry: we have no HorseArcher")]
    public void Impossible_step_is_explained_and_ends_the_plan(string step, string message)
    {
        Start($$"""[{"formations":["Cavalry"],"steps":[{{step}},{"order":"HoldFire"}]}]""");
        Wait(5);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal(message);
    }

    [Theory]
    [InlineData("Move")]
    [InlineData("LookAtDirection")]
    public void Pointing_at_the_sky_is_explained(string order)
    {
        _executor.Start(Plan($$"""[{"formations":["Cavalry"],"steps":[{"order":"{{order}}"}]}]"""), null, _now);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: there is no ground under the crosshair");
    }

    [Fact]
    public void Absent_troops_are_reported_while_the_present_ones_obey()
    {
        Start("""[{"formations":["Cavalry","HorseArcher"],"steps":[{"order":"Charge"}]}]""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_cavalry);
        _messages.Should().Equal("HorseArcher: no such troops under your command");
    }

    [Fact]
    public void Target_that_dies_on_the_way_is_reported_once()
    {
        Start("""[{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Enemy","formation":"Infantry"}},{"order":"Charge"}]}]""");

        _enemyInfantry.UnitCount = 0;
        Wait(6);

        IssuedOrders().Should().Equal(OrderKind.MoveTo);
        _messages.Should().Equal("Cavalry: the target is gone");
    }

    private static VoicePlan Plan(string groups) => VoicePlan.Parse($$"""{"groups":{{groups}}}""");

    private void Start(string groups) => _executor.Start(Plan(groups), Hill, _now);

    private void Wait(float seconds)
    {
        const float tick = 0.25f;
        for (var end = _now + seconds; _now < end;)
        {
            _now += tick;
            _executor.Tick(_now);
        }
    }

    private void Arrive(FakeTroop troop, float x, float y)
    {
        troop.Position = new FieldVector(x, y);
        troop.HasArrived = true;
        Wait(2);
    }

    private IEnumerable<OrderKind> IssuedOrders() => _field.Orders.Select(order => order.Order);
}
