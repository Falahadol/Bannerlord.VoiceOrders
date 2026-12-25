using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Newtonsoft.Json;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SiegeOrdersTests
{
    private readonly FakeBattlefield _field = new();
    private readonly FakeSiege _siege;
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0) { Number = 1 };
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 50, 0) { Number = 2 };
    private float _now;

    public SiegeOrdersTests()
    {
        _siege = new FakeSiege(_field);
        _field.Siege = _siege;
        _field.Own.AddRange(new[] { _infantry, _archers });
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Fact]
    public void Object_and_side_are_read_from_the_plan()
    {
        var plan = VoicePlan.Parse(Plan("Infantry", Step("Man", "Ladder", "Left")));

        var step = plan.Groups.Single().Steps.Single();
        step.Order.Should().Be(OrderKind.Man);
        step.Object!.Kind.Should().Be(SiegeObjectKind.Ladder);
        step.Object.Side.Should().Be(Flank.Left);
        plan.Describe().Should().Be("Infantry: Man (Left Ladder)");
    }

    [Theory]
    [InlineData("Ram")]
    [InlineData("SiegeTower")]
    [InlineData("Ladder")]
    [InlineData("Gate")]
    [InlineData("Ballista")]
    [InlineData("Catapult")]
    [InlineData("Trebuchet")]
    [InlineData("Stones")]
    [InlineData("SiegeEngine")]
    public void Side_may_be_absent(string kind)
    {
        var step = VoicePlan.Parse(Plan("Infantry", Step("Guard", kind))).Groups.Single().Steps.Single();

        step.Object!.Kind.ToString().Should().Be(kind);
        step.Object.Side.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"side":"Left"}""")]
    [InlineData("""{"kind":"Wall"}""")]
    [InlineData("""{"kind":"Ram","side":"Rear"}""")]
    public void Unknown_object_makes_the_plan_unreadable(string siegeObject)
    {
        var parse = () => VoicePlan.Parse(Plan("Infantry", $$"""{"order":"Man","object":{{siegeObject}} }"""));

        parse.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ram)]
    [InlineData(SiegeObjectKind.SiegeTower)]
    [InlineData(SiegeObjectKind.Ladder)]
    [InlineData(SiegeObjectKind.Ballista)]
    [InlineData(SiegeObjectKind.Catapult)]
    [InlineData(SiegeObjectKind.Trebuchet)]
    public void Attacker_mans_own_machine(SiegeObjectKind kind)
    {
        var machine = _siege.Add(kind);

        Start("Infantry", Step("Man", kind.ToString()));

        VerifyOnly(nameof(ISiege.Man), machine, _infantry);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ballista)]
    [InlineData(SiegeObjectKind.Catapult)]
    [InlineData(SiegeObjectKind.Trebuchet)]
    [InlineData(SiegeObjectKind.Stones)]
    public void Defender_mans_own_machine_and_stones(SiegeObjectKind kind)
    {
        Defend();
        var machine = _siege.Add(kind);

        Start("Infantry", Step("Man", kind.ToString()));

        VerifyOnly(nameof(ISiege.Man), machine, _infantry);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ballista)]
    [InlineData(SiegeObjectKind.Catapult)]
    [InlineData(SiegeObjectKind.Trebuchet)]
    public void Any_shooting_machine_answers_to_a_siege_engine(SiegeObjectKind kind)
    {
        _siege.Add(SiegeObjectKind.Ram, y: 10);
        _siege.Add(SiegeObjectKind.Ladder, y: 10);
        var machine = _siege.Add(kind);

        Start("Infantry", Step("Man", "SiegeEngine"));

        VerifyOnly(nameof(ISiege.Man), machine, _infantry);
    }

    [Fact]
    public void Defender_stands_at_the_ladder_instead_of_manning_it()
    {
        Defend();
        var ladder = _siege.Add(SiegeObjectKind.Ladder, isOurs: false);

        Start("Infantry", Step("Man", "Ladder"));

        VerifyStandsAt(ladder, _infantry);
    }

    [Theory]
    [InlineData("Man", false)]
    [InlineData("Man", true)]
    [InlineData("Guard", false)]
    [InlineData("Guard", true)]
    public void To_the_gate_means_to_stand_there_for_both_sides(string order, bool isDefense)
    {
        _siege.IsDefense = isDefense;
        var gate = _siege.Add(SiegeObjectKind.Gate, isOurs: isDefense);
        gate.State = SiegeObjectState.Closed;

        Start("Infantry", Step(order, "Gate"));

        VerifyStandsAt(gate, _infantry);
    }

    [Fact]
    public void Broken_gate_can_still_be_guarded()
    {
        Defend();
        var gate = _siege.Add(SiegeObjectKind.Gate);
        gate.State = SiegeObjectState.Destroyed;

        Start("Infantry", Step("Guard", "Gate"));

        VerifyStandsAt(gate, _infantry);
    }

    [Fact]
    public void Several_troops_guard_the_same_object()
    {
        _siege.Add(SiegeObjectKind.Ladder, x: -60);
        var right = _siege.Add(SiegeObjectKind.Ladder, x: 60);

        Start("Infantry\",\"Ranged", Step("Guard", "Ladder"));

        VerifyStandsAt(right, _infantry, _archers);
    }

    [Fact]
    public void Repeated_order_leaves_the_troop_at_the_machine()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        Start("Infantry", Step("Man", "Ram"));

        Start("Infantry", Step("Man", "Ram"));

        VerifyOnly(nameof(ISiege.Man), ram, _infantry);
        ram.Users.Should().Equal(_infantry);
    }

    [Fact]
    public void Only_the_troops_that_are_not_at_the_machine_yet_are_sent()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.Users.Add(_infantry);

        Start("All", Step("Man", "Ram"));

        VerifyOnly(nameof(ISiege.Man), ram, _archers);
        ram.Users.Should().Equal(_infantry, _archers);
    }

    [Fact]
    public void Troop_at_a_farther_machine_of_the_same_kind_stays_there()
    {
        _siege.Add(SiegeObjectKind.Catapult, y: 50);
        _siege.Add(SiegeObjectKind.Catapult, y: 200).Users.Add(_infantry);

        Start("Infantry", Step("Man", "Catapult"));

        _field.Orders.Should().BeEmpty("the order is already carried out");
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Named_side_sends_the_troop_even_from_another_machine()
    {
        var left = _siege.Add(SiegeObjectKind.Catapult, x: -50);
        _siege.Add(SiegeObjectKind.Catapult, x: 50).Users.Add(_infantry);

        Start("Infantry", Step("Man", "Catapult", "Left"));

        VerifyOnly(nameof(ISiege.Man), left, _infantry);
    }

    [Fact]
    public void Every_troop_takes_the_machine_nearest_to_it()
    {
        var left = _siege.Add(SiegeObjectKind.Ballista, x: -10);
        var right = _siege.Add(SiegeObjectKind.Ballista, x: 60);

        Start("All", Step("Man", "Ballista"));

        _field.Orders.Select(order => (order.Object, order.Troops.Single())).Should().BeEquivalentTo(
            new (ISiegeObject?, ITroop)[] { (left, _infantry), (right, _archers) });
    }

    [Theory]
    [InlineData(false, "Left", -80)]
    [InlineData(false, "Middle", 0)]
    [InlineData(false, "Right", 80)]
    [InlineData(true, "Left", 80)]
    [InlineData(true, "Middle", 0)]
    [InlineData(true, "Right", -80)]
    public void Side_is_seen_by_the_player_who_faces_the_enemy(bool isDefense, string side, float x)
    {
        _siege.IsDefense = isDefense;
        _siege.EnemyDirection = (isDefense ? FakeTroop.South : FakeTroop.North) * 90;
        foreach (var place in new[] { 80f, 0, -80 })
        {
            _siege.Add(SiegeObjectKind.Ballista, place);
        }

        Start("Infantry", Step("Man", "Ballista", side));

        _field.Orders.Single().Object!.Position.X.Should().Be(x);
    }

    [Fact]
    public void Nearest_of_several_objects_on_the_named_side_is_taken()
    {
        _siege.Add(SiegeObjectKind.Ladder, x: -90);
        var nearest = _siege.Add(SiegeObjectKind.Ladder, x: -70);
        _siege.Add(SiegeObjectKind.Ladder, x: 20);

        Start("Infantry", Step("Man", "Ladder", "Left"));

        VerifyOnly(nameof(ISiege.Man), nearest, _infantry);
    }

    [Fact]
    public void Two_ladders_have_no_middle_one()
    {
        _siege.Add(SiegeObjectKind.Ladder, x: -40);
        _siege.Add(SiegeObjectKind.Ladder, x: 40);

        Start("Infantry", Step("Man", "Ladder", "Middle"));

        VerifyRefused("Infantry: there is no Middle Ladder");
    }

    [Fact]
    public void Destroyed_tower_does_not_give_its_side_to_the_other_one()
    {
        _siege.Add(SiegeObjectKind.SiegeTower, x: -40).State = SiegeObjectState.Destroyed;
        _siege.Add(SiegeObjectKind.SiegeTower, x: 40);

        Start("Infantry", Step("Man", "SiegeTower", "Left"));

        VerifyRefused("Infantry: Left SiegeTower is destroyed");
    }

    [Theory]
    [InlineData("Left")]
    [InlineData("Middle")]
    [InlineData("Right")]
    public void The_only_object_of_its_kind_answers_to_any_side(string side)
    {
        var tower = _siege.Add(SiegeObjectKind.SiegeTower, x: 40);

        Start("Infantry", Step("Man", "SiegeTower", side));

        VerifyOnly(nameof(ISiege.Man), tower, _infantry);
    }

    [Fact]
    public void Side_is_refused_when_the_direction_to_the_enemy_is_unknown()
    {
        _siege.EnemyDirection = null;
        _siege.Add(SiegeObjectKind.Ladder, x: -40);
        _siege.Add(SiegeObjectKind.Ladder, x: 40);

        Start("Infantry", Step("Man", "Ladder", "Left"));

        VerifyRefused("Infantry: it is not clear where the left and the right are");
    }

    [Fact]
    public void Object_under_the_crosshair_comes_before_the_nearest_one()
    {
        _siege.Add(SiegeObjectKind.Catapult, y: 20);
        var pointedAt = _siege.Add(SiegeObjectKind.Catapult, y: 200);

        Start("Infantry", Step("Man", "Catapult"), pointedAt);

        VerifyOnly(nameof(ISiege.Man), pointedAt, _infantry);
    }

    [Fact]
    public void Named_side_comes_before_the_crosshair()
    {
        var left = _siege.Add(SiegeObjectKind.Catapult, x: -50);
        var pointedAt = _siege.Add(SiegeObjectKind.Catapult, x: 50);

        Start("Infantry", Step("Man", "Catapult", "Left"), pointedAt);

        VerifyOnly(nameof(ISiege.Man), left, _infantry);
    }

    [Fact]
    public void Crosshair_on_another_kind_is_ignored()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        var ladder = _siege.Add(SiegeObjectKind.Ladder);

        Start("Infantry", Step("Man", "Ram"), ladder);

        VerifyOnly(nameof(ISiege.Man), ram, _infantry);
    }

    [Fact]
    public void Destroyed_object_under_the_crosshair_is_not_replaced_by_another_one()
    {
        _siege.Add(SiegeObjectKind.Ballista);
        var pointedAt = _siege.Add(SiegeObjectKind.Ballista);
        pointedAt.State = SiegeObjectState.Destroyed;

        Start("Infantry", Step("Man", "Ballista"), pointedAt);

        VerifyRefused("Infantry: Ballista is destroyed");
    }

    [Fact]
    public void Destroyed_objects_are_passed_over()
    {
        _siege.Add(SiegeObjectKind.Ballista, y: 10).State = SiegeObjectState.Destroyed;
        var whole = _siege.Add(SiegeObjectKind.Ballista, y: 200);

        Start("Infantry", Step("Man", "Ballista"));

        VerifyOnly(nameof(ISiege.Man), whole, _infantry);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Stones, SiegeObjectState.Empty, "Stones is used up")]
    [InlineData(SiegeObjectKind.Ram, SiegeObjectState.Finished, "Ram is no longer needed")]
    public void Machine_without_work_is_not_manned(SiegeObjectKind kind, SiegeObjectState state, string reason)
    {
        _siege.Add(kind).State = state;

        Start("Infantry", Step("Man", kind.ToString()));

        VerifyRefused($"Infantry: {reason}");
    }

    [Theory]
    [InlineData(SiegeObjectKind.Gate, SiegeObjectState.Closed)]
    [InlineData(SiegeObjectKind.Ballista, SiegeObjectState.Ready)]
    [InlineData(SiegeObjectKind.Catapult, SiegeObjectState.Ready)]
    [InlineData(SiegeObjectKind.Trebuchet, SiegeObjectState.Ready)]
    [InlineData(SiegeObjectKind.Ram, SiegeObjectState.Ready)]
    [InlineData(SiegeObjectKind.SiegeTower, SiegeObjectState.Ready)]
    public void Enemy_object_is_destroyed_and_own_one_is_not(SiegeObjectKind kind, SiegeObjectState state)
    {
        _siege.Add(kind, y: 10).State = state;
        var hostile = _siege.Add(kind, y: 200, isOurs: false);
        hostile.State = state;

        Start("Infantry", Step("Destroy", kind.ToString()));

        VerifyOnly(nameof(ISiege.Destroy), hostile, _infantry);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ladder)]
    [InlineData(SiegeObjectKind.Stones)]
    public void Ladder_and_stones_cannot_be_destroyed(SiegeObjectKind kind)
    {
        _siege.Add(kind, isOurs: false);

        Start("Infantry", Step("Destroy", kind.ToString()));

        VerifyRefused($"Infantry: {kind} cannot be destroyed");
    }

    [Fact]
    public void Open_gate_is_not_broken()
    {
        _siege.Add(SiegeObjectKind.Gate, isOurs: false).State = SiegeObjectState.Open;

        Start("Infantry", Step("Destroy", "Gate"));

        VerifyRefused("Infantry: Gate is open");
    }

    [Theory]
    [InlineData("CloseGate", SiegeObjectState.Open)]
    [InlineData("OpenGate", SiegeObjectState.Closed)]
    public void Defender_switches_the_nearest_gate_in_the_opposite_state(string order, SiegeObjectState opposite)
    {
        Defend();
        var done = opposite == SiegeObjectState.Open ? SiegeObjectState.Closed : SiegeObjectState.Open;
        _siege.Add(SiegeObjectKind.Gate, y: 10).State = done;
        var nearest = _siege.Add(SiegeObjectKind.Gate, y: 50);
        nearest.State = opposite;
        _siege.Add(SiegeObjectKind.Gate, y: 90).State = opposite;

        Start("Infantry", $$"""{"order":"{{order}}"}""");

        VerifyOnly(nameof(ISiege.SwitchGate), nearest, _infantry);
        _field.Orders.Single().Order.ToString().Should().Be(order);
    }

    [Theory]
    [InlineData("CloseGate", SiegeObjectState.Closed, "Gate is closed")]
    [InlineData("OpenGate", SiegeObjectState.Open, "Gate is open")]
    [InlineData("OpenGate", SiegeObjectState.Destroyed, "Gate is destroyed")]
    public void Gate_in_the_wanted_state_is_not_touched(string order, SiegeObjectState state, string reason)
    {
        Defend();
        _siege.Add(SiegeObjectKind.Gate).State = state;

        Start("Infantry", $$"""{"order":"{{order}}"}""");

        VerifyRefused($"Infantry: {reason}");
    }

    [Fact]
    public void Repeated_close_does_not_call_the_troop_off()
    {
        Defend();
        var gate = _siege.Add(SiegeObjectKind.Gate);
        gate.State = SiegeObjectState.Open;
        Start("Infantry", """{"order":"CloseGate"}""");

        Start("All", """{"order":"CloseGate"}""");

        _field.Orders.Select(order => order.Troops.Single()).Should().Equal(_infantry, _archers);
        gate.Users.Should().Equal(_infantry, _archers);
    }

    [Fact]
    public void Opposite_order_stops_the_troop_on_its_way_to_the_gate()
    {
        Defend();
        var gate = _siege.Add(SiegeObjectKind.Gate);
        gate.State = SiegeObjectState.Closed;
        gate.Users.Add(_infantry);

        Start("Infantry", """{"order":"CloseGate"}""");

        VerifyOnly(nameof(ISiege.Leave), gate, _infantry);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"object\":{\"kind\":\"SiegeEngine\"}")]
    public void Leave_without_an_exact_object_frees_the_troop_from_everything(string named)
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        var catapult = _siege.Add(SiegeObjectKind.Catapult);
        ram.Users.AddRange(new[] { _infantry, _archers });
        catapult.Users.Add(_infantry);

        Start("Infantry", $$"""{"order":"Leave"{{named}} }""");

        _field.Orders.Should().OnlyContain(order => order.Call == nameof(ISiege.Leave) && order.Troops.Single() == _infantry);
        _field.Orders.Select(order => order.Object).Should().BeEquivalentTo(new[] { ram, catapult });
        ram.Users.Should().Equal(_archers);
        catapult.Users.Should().BeEmpty();
    }

    [Fact]
    public void Troop_sent_to_the_machine_by_the_game_can_be_manned_and_called_off_by_the_player()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.SentByTheGame.Add(_infantry);

        Start("Infantry", Step("Man", "Ram"));
        Start("Infantry", Step("Leave", "Ram"));

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Man, OrderKind.Leave);
    }

    [Fact]
    public void Leave_frees_only_from_the_named_side()
    {
        var left = _siege.Add(SiegeObjectKind.Catapult, x: -50);
        var right = _siege.Add(SiegeObjectKind.Catapult, x: 50);
        left.Users.Add(_infantry);
        right.Users.Add(_infantry);

        Start("Infantry", Step("Leave", "SiegeEngine", "Left"));

        VerifyOnly(nameof(ISiege.Leave), left, _infantry);
    }

    [Fact]
    public void Leave_frees_only_from_the_named_object()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.Users.Add(_infantry);
        var stones = _siege.Add(SiegeObjectKind.Stones);
        stones.Users.Add(_infantry);

        Start("All", Step("Leave", "Ram"));

        VerifyOnly(nameof(ISiege.Leave), ram, _infantry);
    }

    [Fact]
    public void Nobody_leaves_a_machine_that_nobody_mans()
    {
        _siege.Add(SiegeObjectKind.Ram).Users.Add(_archers);

        Start("Infantry", Step("Leave", "Ram"));

        VerifyRefused("Infantry: nobody is at Ram");
    }

    [Theory]
    [InlineData("Man", "Ram", true, "only the enemy has Ram")]
    [InlineData("Man", "SiegeTower", true, "only the enemy has SiegeTower")]
    [InlineData("Man", "Stones", false, "only the enemy has Stones")]
    [InlineData("Man", "Catapult", false, "only the enemy has Catapult")]
    [InlineData("CloseGate", "Gate", false, "only the enemy has Gate")]
    [InlineData("OpenGate", "Gate", false, "only the enemy has Gate")]
    public void Object_of_the_enemy_cannot_be_used(string order, string kind, bool isDefense, string reason)
    {
        _siege.IsDefense = isDefense;
        _siege.Add((SiegeObjectKind)Enum.Parse(typeof(SiegeObjectKind), kind), isOurs: false);

        Start("Infantry", Step(order, kind));

        VerifyRefused($"Infantry: {reason}");
    }

    [Fact]
    public void Own_gate_is_not_broken()
    {
        Defend();
        _siege.Add(SiegeObjectKind.Gate).State = SiegeObjectState.Closed;

        Start("Infantry", Step("Destroy", "Gate"));

        VerifyRefused("Infantry: only we have Gate");
    }

    [Theory]
    [InlineData("Man")]
    [InlineData("Leave")]
    [InlineData("Destroy")]
    [InlineData("CloseGate")]
    [InlineData("OpenGate")]
    [InlineData("Guard")]
    public void There_is_nothing_to_do_outside_a_siege(string order)
    {
        _field.Siege = null;

        Start("Infantry", Step(order, "Gate"));

        VerifyRefused("Infantry: this is not a siege");
    }

    [Theory]
    [InlineData("Man")]
    [InlineData("Destroy")]
    [InlineData("Guard")]
    public void Object_has_to_be_named(string order)
    {
        _siege.Add(SiegeObjectKind.Ram);

        Start("Infantry", $$"""{"order":"{{order}}"}""");

        VerifyRefused("Infantry: it is not clear which object is meant");
    }

    [Fact]
    public void Absent_object_is_reported()
    {
        Start("Infantry", Step("Man", "Trebuchet"));

        VerifyRefused("Infantry: there is no Trebuchet");
    }

    [Fact]
    public void Impossible_order_does_not_cancel_the_running_plan()
    {
        Start("Infantry", """{"order":"StandYourGround"}""", """{"order":"Charge","waitFor":{"event":"Elapsed","seconds":5}}""");

        Start("Infantry", Step("Man", "Ram"));
        Wait(6);

        _messages.Should().Equal("Infantry: there is no Ram");
        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.StandYourGround, OrderKind.Charge);
    }

    [Fact]
    public void Impossible_order_of_one_group_does_not_stop_the_others()
    {
        var machine = _siege.Add(SiegeObjectKind.Catapult);

        _executor.Start(
            VoicePlan.Parse($$"""{"groups":[{"formations":["Infantry"],"steps":[{{Step("Man", "Ram")}}]},{"formations":["All"],"steps":[{{Step("Man", "Catapult")}}]}]}"""),
            null,
            _now);

        VerifyOnly(nameof(ISiege.Man), machine, new[] { "Infantry: there is no Ram" }, _archers);
    }

    [Fact]
    public void Object_lost_before_a_later_step_stops_the_plan()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        Start("Infantry", """{"order":"ArrangementLine"}""", $$"""{"order":"Man","object":{"kind":"Ram"},"waitFor":{"event":"Elapsed","seconds":5} }""", """{"order":"Charge"}""");
        ram.State = SiegeObjectState.Destroyed;

        Wait(6);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.ArrangementLine);
        _messages.Should().Equal("Infantry: Ram is destroyed");
    }

    [Fact]
    public void Step_after_guard_waits_for_the_arrival()
    {
        _siege.Add(SiegeObjectKind.Ladder);
        Start("Infantry", Step("Guard", "Ladder"), """{"order":"ArrangementLine"}""");
        Wait(3);
        _field.Orders.Should().ContainSingle();

        _infantry.HasArrived = true;
        Wait(1);

        _field.Orders.Should().HaveCount(2);
    }

    [Fact]
    public void Another_troop_waits_for_the_one_that_goes_to_the_gate()
    {
        Defend();
        _siege.Add(SiegeObjectKind.Gate).State = SiegeObjectState.Closed;
        _executor.Start(
            VoicePlan.Parse($$"""
                {"groups":[
                    {"formations":["Ranged"],"steps":[{"order":"FireAtWill","waitFor":{"event":"Arrived","formation":"Infantry"} } ]},
                    {"formations":["Infantry"],"steps":[{{Step("Guard", "Gate")}} ]} ]}
                """),
            null,
            _now);
        Wait(3);
        _field.Orders.Should().ContainSingle();

        _infantry.HasArrived = true;
        Wait(1);

        _field.Orders.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ram)]
    [InlineData(SiegeObjectKind.SiegeTower)]
    [InlineData(SiegeObjectKind.Catapult)]
    [InlineData(SiegeObjectKind.Stones)]
    public void Named_troop_replaces_a_nearer_one(SiegeObjectKind kind)
    {
        var machine = _siege.Add(kind, x: 50, y: 10);
        machine.SentByTheGame.Add(_archers);

        Start("Infantry", Step("Man", kind.ToString()));
        Wait(1);

        machine.IsReserved.Should().BeTrue();
        _field.Orders.Select(order => (order.Call, order.Troops.Single())).Should().Equal(
            (nameof(ISiege.Relieve), _archers),
            (nameof(ISiege.Man), (ITroop)_infantry));
    }

    [Theory]
    [InlineData("Infantry\",\"Ranged", null)]
    [InlineData("Infantry", "Ranged")]
    public void Troops_named_together_share_the_ram(string first, string? second)
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        var group = (string formations) => $$"""{"formations":["{{formations}}"],"steps":[{{Step("Man", "Ram")}}]}""";
        var groups = second is null ? group(first) : $"{group(first)},{group(second)}";

        _executor.Start(VoicePlan.Parse($$"""{"groups":[{{groups}}]}"""), null, _now);
        Wait(1);

        ram.Users.Should().Equal(_infantry, _archers);
        _field.Orders.Should().OnlyContain(order => order.Call == nameof(ISiege.Man));
    }

    [Fact]
    public void Nearest_troop_helps_when_the_named_one_is_short_of_men()
    {
        var cavalry = new FakeTroop(FormationKind.Cavalry, 0, 90) { Number = 3 };
        _field.Own.Add(cavalry);
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.CrewSize = 8;
        Start("Infantry", Step("Man", "Ram"));
        Wait(1);
        _field.Orders.Should().ContainSingle("there are enough men");

        _infantry.UnitCount = 7;
        Wait(1);

        _field.Orders.Skip(1).Select(order => (order.Call, order.Troops.Single())).Should().Equal((nameof(ISiege.Reinforce), (ITroop)cavalry));
        ram.Users.Should().Equal(new[] { _infantry }, "the rest of the named troop keeps pushing");
    }

    [Fact]
    public void Dead_troop_is_replaced_by_the_nearest_one()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.CrewSize = 8;
        Start("Infantry", Step("Man", "Ram"));

        _infantry.UnitCount = 0;
        Wait(1);

        _field.Orders.Last().Call.Should().Be(nameof(ISiege.Reinforce));
        ram.SentByTheGame.Should().Equal(_archers);
    }

    [Fact]
    public void Nobody_goes_to_the_abandoned_ram_until_it_is_manned_again()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.CrewSize = 8;
        Start("Infantry", Step("Man", "Ram"));
        Start("Ranged", Step("Man", "Ram"));

        Start("Ranged", Step("Leave", "Ram"));
        Wait(5);

        ram.IsReserved.Should().BeTrue();
        _field.Orders.Last().Call.Should().Be(nameof(ISiege.Leave));

        Start("Infantry", Step("Man", "Ram"));
        ram.Users.Should().Equal(_infantry);
    }

    [Fact]
    public void Machines_return_to_the_game_when_the_player_cannot_command()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.CrewSize = 8;
        Start("Infantry", Step("Man", "Ram"));

        _executor.CancelAll();
        _infantry.UnitCount = 0;
        Wait(1);

        ram.IsReserved.Should().BeFalse();
        _field.Orders.Should().ContainSingle();
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ladder)]
    [InlineData(SiegeObjectKind.SiegeTower)]
    public void Troop_climbs_what_is_already_at_the_wall(SiegeObjectKind kind)
    {
        _siege.Add(kind).State = SiegeObjectState.Climbable;

        Start("Infantry", Step("Man", kind.ToString()));

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Charge);
    }

    [Fact]
    public void Ladder_is_raised_first_and_climbed_before_the_next_step()
    {
        var ladder = _siege.Add(SiegeObjectKind.Ladder);
        Start("Infantry", Step("Man", "Ladder"), """{"order":"ArrangementLine"}""");
        Wait(5);
        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Man);

        ladder.State = SiegeObjectState.Climbable;
        Wait(5);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Man, OrderKind.Charge, OrderKind.ArrangementLine);
    }

    [Fact]
    public void New_order_keeps_the_troop_from_climbing()
    {
        var ladder = _siege.Add(SiegeObjectKind.Ladder);
        Start("Infantry", Step("Man", "Ladder"));
        Start("Infantry", """{"order":"StandYourGround"}""");

        ladder.State = SiegeObjectState.Climbable;
        Wait(1);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Man, OrderKind.Leave, OrderKind.StandYourGround);
    }

    [Theory]
    [InlineData("Man", SiegeObjectKind.Ram, SiegeObjectState.Ready, SiegeObjectState.Finished, true)]
    [InlineData("Man", SiegeObjectKind.SiegeTower, SiegeObjectState.Ready, SiegeObjectState.Climbable, true)]
    [InlineData("Destroy", SiegeObjectKind.Gate, SiegeObjectState.Closed, SiegeObjectState.Destroyed, false)]
    [InlineData("Destroy", SiegeObjectKind.Gate, SiegeObjectState.Closed, SiegeObjectState.Open, false)]
    [InlineData("Destroy", SiegeObjectKind.Catapult, SiegeObjectState.Ready, SiegeObjectState.Destroyed, false)]
    [InlineData("CloseGate", SiegeObjectKind.Gate, SiegeObjectState.Open, SiegeObjectState.Closed, true)]
    [InlineData("OpenGate", SiegeObjectKind.Gate, SiegeObjectState.Closed, SiegeObjectState.Open, true)]
    public void Next_step_waits_until_the_work_is_done(string order, SiegeObjectKind kind, SiegeObjectState state, SiegeObjectState done, bool isOurs)
    {
        var siegeObject = _siege.Add(kind, isOurs: isOurs);
        siegeObject.State = state;
        Start("Infantry", Step(order, kind.ToString()), Charge);
        for (var second = 0; second < 60; second++)
        {
            siegeObject.Strength--;
            Wait(1);
        }

        _field.Orders.Should().ContainSingle();

        siegeObject.State = done;
        siegeObject.Users.Clear();
        Wait(1);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Should().HaveCount(2);
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SiegeObjectKind.Catapult)]
    [InlineData(SiegeObjectKind.Ballista)]
    [InlineData(SiegeObjectKind.Trebuchet)]
    [InlineData(SiegeObjectKind.Stones)]
    public void Endless_work_is_not_waited_for(SiegeObjectKind kind)
    {
        _siege.Add(kind);

        Start("Infantry", Step("Man", kind.ToString()), """{"order":"FireAtWill"}""");

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Man, OrderKind.FireAtWill);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ram, "Ram")]
    [InlineData(SiegeObjectKind.SiegeTower, "SiegeTower")]
    [InlineData(SiegeObjectKind.Ladder, "Ladder")]
    public void Plan_ends_with_a_message_when_the_machine_is_lost(SiegeObjectKind kind, string name)
    {
        var machine = _siege.Add(kind);
        Start("Infantry", Step("Man", name), Charge);

        machine.State = SiegeObjectState.Destroyed;
        Wait(10);

        _field.Orders.Should().ContainSingle();
        _messages.Should().Equal($"Infantry: {name} is destroyed");
    }

    [Fact]
    public void Plan_ends_with_a_message_when_the_troop_is_replaced_at_the_ram()
    {
        _siege.Add(SiegeObjectKind.Ram);
        Start("Infantry", Step("Man", "Ram"), Charge);

        Start("Ranged", Step("Man", "Ram"));
        Wait(10);

        _field.Orders.Should().NotContain(order => order.Order == OrderKind.Charge);
        _messages.Should().Equal("Infantry: nobody is at Ram any more");
    }

    [Fact]
    public void Loss_of_the_ram_is_not_reported_when_nothing_was_planned_after_it()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        Start("Infantry", Step("Man", "Ram"));

        ram.State = SiegeObjectState.Destroyed;
        Wait(10);

        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData(SiegeObjectState.Ready)]
    [InlineData(SiegeObjectState.Destroyed)]
    public void Spoken_condition_comes_before_the_end_of_the_work(SiegeObjectState state)
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        Start("Infantry", Step("Man", "Ram"), """{"order":"Charge","waitFor":{"event":"Elapsed","seconds":10}}""");
        ram.State = state;

        Wait(9);
        _field.Orders.Should().ContainSingle();
        Wait(2);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Destroy", SiegeObjectState.Destroyed, false)]
    [InlineData("CloseGate", SiegeObjectState.Closed, true)]
    [InlineData("OpenGate", SiegeObjectState.Open, true)]
    public void Work_done_before_the_order_does_not_stop_the_plan(string order, SiegeObjectState state, bool isOurs)
    {
        _siege.Add(SiegeObjectKind.Gate, isOurs: isOurs).State = state;

        Start("Infantry", Step(order, "Gate"), Charge);

        _field.Orders.Select(issued => issued.Order).Should().Equal(OrderKind.Charge);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Plan_goes_on_when_one_of_two_towers_arrives()
    {
        var (first, second) = (_siege.Add(SiegeObjectKind.SiegeTower), _siege.Add(SiegeObjectKind.SiegeTower, x: 50));
        Start("All", Step("Man", "SiegeTower"), Charge);
        first.State = SiegeObjectState.Destroyed;
        Wait(5);
        _field.Orders.Should().HaveCount(2);

        second.State = SiegeObjectState.Climbable;
        Wait(1);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Plan_goes_on_when_the_second_tower_is_lost_after_the_first_has_arrived()
    {
        var (first, second) = (_siege.Add(SiegeObjectKind.SiegeTower), _siege.Add(SiegeObjectKind.SiegeTower, x: 50));
        Start("All", Step("Man", "SiegeTower"), Charge);
        first.State = SiegeObjectState.Climbable;
        Wait(5);

        second.State = SiegeObjectState.Destroyed;
        Wait(1);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Every_machine_gets_the_nearest_free_troop()
    {
        var left = _siege.Add(SiegeObjectKind.Catapult, x: 5);
        var right = _siege.Add(SiegeObjectKind.Catapult, x: 10);

        Start("All", EveryStep("Man", "Catapult"));

        left.Users.Should().Equal(_infantry);
        right.Users.Should().Equal(_archers);
    }

    [Fact]
    public void Troops_without_a_machine_stay_in_formation()
    {
        var machine = _siege.Add(SiegeObjectKind.Catapult);

        Start("All", EveryStep("Man", "Catapult"));

        VerifyOnly(nameof(ISiege.Man), machine, _infantry);
    }

    [Theory]
    [InlineData(20, 2)]
    [InlineData(19, 1)]
    public void Same_troop_takes_the_remaining_machines_while_it_has_men(int men, int machines)
    {
        _infantry.UnitCount = men;
        var near = _siege.Add(SiegeObjectKind.Catapult, y: 10);
        var far = _siege.Add(SiegeObjectKind.Catapult, y: 20);
        near.Places = far.Places = 10;

        Start("Infantry", EveryStep("Man", "Catapult"));

        near.Users.Should().Equal(_infantry);
        far.SentByTheGame.Should().HaveCount(machines - 1);
    }

    [Fact]
    public void Troop_at_a_machine_keeps_it_when_all_are_manned()
    {
        var near = _siege.Add(SiegeObjectKind.Catapult);
        var far = _siege.Add(SiegeObjectKind.Catapult, x: 90);
        far.Users.Add(_infantry);

        Start("All", EveryStep("Man", "Catapult"));

        VerifyOnly(nameof(ISiege.Man), near, _archers);
    }

    [Fact]
    public void Every_machine_is_taken_only_on_the_named_side()
    {
        var left = new[] { _siege.Add(SiegeObjectKind.Catapult, x: -100), _siege.Add(SiegeObjectKind.Catapult, x: -90) };
        var right = _siege.Add(SiegeObjectKind.Catapult, x: 100);

        Start("All", EveryStep("Man", "Catapult", "Left"));

        left.Should().OnlyContain(machine => machine.Users.Count == 1);
        right.Users.Should().BeEmpty();
    }

    [Fact]
    public void Crosshair_does_not_narrow_down_every_machine()
    {
        var machines = new[] { _siege.Add(SiegeObjectKind.Catapult), _siege.Add(SiegeObjectKind.Catapult, x: 20) };

        Start("All", EveryStep("Man", "Catapult"), machines[0]);

        machines.Should().OnlyContain(machine => machine.Users.Count == 1);
    }

    [Fact]
    public void Troop_destroys_the_machines_one_after_another()
    {
        var near = _siege.Add(SiegeObjectKind.Catapult, y: 10, isOurs: false);
        var far = _siege.Add(SiegeObjectKind.Catapult, y: 20, isOurs: false);
        Start("Infantry", EveryStep("Destroy", "Catapult"), Charge);
        Wait(5);
        _field.Orders.Select(order => order.Object).Should().Equal(near);

        near.State = SiegeObjectState.Destroyed;
        Wait(5);
        _field.Orders.Select(order => order.Object).Should().Equal(near, far);

        far.State = SiegeObjectState.Destroyed;
        Wait(5);
        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
    }

    [Fact]
    public void Machine_that_is_already_attacked_is_not_given_to_another_troop()
    {
        var (first, second) = (_siege.Add(SiegeObjectKind.Catapult, isOurs: false), _siege.Add(SiegeObjectKind.Catapult, x: 50, isOurs: false));
        Start("All", EveryStep("Destroy", "Catapult"));

        first.State = SiegeObjectState.Destroyed;
        Wait(5);

        _field.Orders.Select(order => order.Object).Should().Equal(first, second);
    }

    [Fact]
    public void Every_is_read_and_shown()
    {
        var plan = VoicePlan.Parse(Plan("All", EveryStep("Man", "Catapult", "Left")));

        plan.Groups.Single().Steps.Single().Object!.Every.Should().BeTrue();
        plan.Describe().Should().Be("All: Man (every Left Catapult)");
        VoicePlan.Parse(Plan("All", Step("Man", "Catapult"))).Groups.Single().Steps.Single().Object!.Every.Should().BeFalse();
    }

    [Fact]
    public void Attack_at_the_gate_breaks_the_inner_gate_first()
    {
        var inner = AddInnerGate();
        _siege.Add(SiegeObjectKind.Ladder, x: 80, y: 90);

        Start("Infantry", Charge);
        Wait(10);
        VerifyOnly(nameof(ISiege.Destroy), inner, _infantry);

        inner.State = SiegeObjectState.Destroyed;
        Wait(1);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ladder, SiegeObjectState.Ready, true)]
    [InlineData(SiegeObjectKind.Ladder, SiegeObjectState.Climbable, true)]
    [InlineData(SiegeObjectKind.SiegeTower, SiegeObjectState.Climbable, true)]
    [InlineData(SiegeObjectKind.SiegeTower, SiegeObjectState.Ready, false)]
    [InlineData(SiegeObjectKind.SiegeTower, SiegeObjectState.Destroyed, false)]
    [InlineData(SiegeObjectKind.Catapult, SiegeObjectState.Ready, false)]
    public void Troop_near_a_ladder_or_a_tower_attacks_there(SiegeObjectKind kind, SiegeObjectState state, bool isThere)
    {
        AddInnerGate();
        _siege.Add(kind, x: 5, y: 10).State = state;

        Start("Infantry", Charge);

        _field.Orders.Should().ContainSingle().Which.Order.Should().Be(isThere ? OrderKind.Charge : OrderKind.Destroy);
    }

    [Fact]
    public void Troop_that_is_already_inside_is_not_sent_back_to_the_gate()
    {
        AddInnerGate();
        _siege.Inside.Add(_infantry);

        Start("Infantry", Charge);

        _field.Orders.Should().ContainSingle().Which.Order.Should().Be(OrderKind.Charge);
    }

    [Fact]
    public void Only_the_troops_at_the_gate_break_it()
    {
        var inner = AddInnerGate();
        _siege.Add(SiegeObjectKind.Ladder, x: 110, y: 10);

        Start("All", Charge);

        _field.Orders.Select(order => (order.Order, order.Troops.Single())).Should().Equal((OrderKind.Destroy, _infantry), (OrderKind.Charge, (ITroop)_archers));
        _field.Orders[0].Object.Should().BeSameAs(inner);
    }

    [Theory]
    [InlineData(FormationKind.Ranged)]
    [InlineData(FormationKind.HorseArcher)]
    public void Shooters_shoot_until_the_others_have_broken_the_inner_gate(FormationKind kind)
    {
        var shooters = new FakeTroop(kind, 10, 0) { MissileRange = 120 };
        var cavalry = new FakeTroop(FormationKind.Cavalry, -10, 0);
        _field.Own.Remove(_archers);
        _field.Own.AddRange(new[] { shooters, cavalry });
        var inner = AddInnerGate();

        Start("All", Charge);
        Wait(10);

        _field.Orders.Should().HaveCount(2);
        VerifyOrder(0, OrderKind.Destroy, _infantry, cavalry);
        VerifyOrder(1, OrderKind.StandYourGround, shooters);

        inner.State = SiegeObjectState.Destroyed;
        Wait(1);

        _field.Orders.Should().HaveCount(3);
        VerifyOrder(2, OrderKind.Charge, _infantry, cavalry, shooters);
    }

    [Fact]
    public void Distant_shooters_come_within_range_of_the_inner_gate()
    {
        _archers.MissileRange = 50;
        _archers.Position = new FieldVector(0, -40);
        AddInnerGate();

        Start("All", Charge);

        var approach = _field.Orders.Last();
        approach.Call.Should().Be(nameof(IBattlefield.FormUp));
        approach.Troops.Should().Equal(_archers);
        approach.Point.DistanceTo(new FieldVector(0, 65)).Should().BeLessThan(0.1f);
    }

    [Theory]
    [InlineData(120)]
    [InlineData(0)]
    public void Archers_called_alone_break_the_inner_gate(float range)
    {
        _archers.MissileRange = range;
        var inner = AddInnerGate();

        Start("Ranged", Charge);

        VerifyOnly(nameof(ISiege.Destroy), inner, _archers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shooters_break_the_inner_gate_when_nobody_else_is_left(bool areOthersDead)
    {
        _archers.MissileRange = 150;
        var inner = AddInnerGate();
        Start("All", Charge);

        if (areOthersDead)
        {
            _infantry.UnitCount = 0;
        }
        else
        {
            Start("Infantry", """{"order":"FallBack"}""");
        }

        Wait(5);
        inner.State = SiegeObjectState.Destroyed;
        Wait(1);

        _field.Orders.Where(order => order.Troops.SequenceEqual(new[] { _archers })).Select(order => order.Order)
            .Should().Equal(OrderKind.StandYourGround, OrderKind.Destroy, OrderKind.Charge);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Direct_order_to_break_the_gate_is_for_the_shooters_too()
    {
        _archers.MissileRange = 150;
        var inner = AddInnerGate();

        Start("All", Step("Destroy", "Gate"));

        VerifyOnly(nameof(ISiege.Destroy), inner, _infantry, _archers);
    }

    [Fact]
    public void Attack_after_the_ram_breaks_the_inner_gate_too()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram, y: 60);
        Start("Infantry", Step("Man", "Ram"), Charge);
        Wait(5);

        ram.State = SiegeObjectState.Finished;
        var inner = AddInnerGate();
        Wait(5);
        inner.State = SiegeObjectState.Open;
        Wait(1);

        _field.Orders.Select(order => order.Order).Should().Equal([OrderKind.Man, OrderKind.Leave, OrderKind.Destroy, OrderKind.Charge], "men still counted at the ram do not strike the gate");
    }

    [Fact]
    public void New_order_stops_the_attack_through_the_inner_gate()
    {
        var inner = AddInnerGate();
        Start("Infantry", Charge);
        Start("Infantry", """{"order":"StandYourGround"}""");

        inner.State = SiegeObjectState.Destroyed;
        Wait(1);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.Destroy, OrderKind.StandYourGround);
    }

    [Fact]
    public void Troop_that_pushes_a_tower_attacks_with_it()
    {
        AddInnerGate();
        var tower = _siege.Add(SiegeObjectKind.SiegeTower, x: 5, y: 10);
        tower.Users.Add(_infantry);

        Start("Infantry", Charge);

        _field.Orders.Should().ContainSingle().Which.Order.Should().Be(OrderKind.Charge);
    }

    [Theory]
    [InlineData("Infantry\",\"Ranged")]
    [InlineData("")]
    public void Named_shooters_shoot_while_the_others_break_the_inner_gate(string called)
    {
        _archers.MissileRange = 150;
        var inner = AddInnerGate();

        _executor.Start(VoicePlan.Parse(Plan(called, Step("Destroy", "Gate")).Replace("[\"\"]", "[]")), null, _now);
        Wait(5);

        _field.Orders.Should().HaveCount(2);
        VerifyOrder(0, OrderKind.Destroy, _infantry);
        VerifyOrder(1, OrderKind.StandYourGround, _archers);

        inner.State = SiegeObjectState.Destroyed;
        Wait(5);

        _field.Orders.Should().HaveCount(2, "nobody told them to attack after the gate");
    }

    [Fact]
    public void Broken_outer_gate_under_the_crosshair_means_the_inner_one()
    {
        var inner = AddInnerGate();
        var outer = _siege.All.First(gate => gate.State == SiegeObjectState.Destroyed);

        Start("Infantry", Step("Destroy", "Gate"), outer);

        VerifyOnly(nameof(ISiege.Destroy), inner, _infantry);
    }

    [Fact]
    public void Inner_gate_is_broken_even_when_another_closed_gate_is_nearer()
    {
        var inner = AddInnerGate();
        _siege.Add(SiegeObjectKind.Gate, x: 10, y: 20, isOurs: false).State = SiegeObjectState.Closed;

        Start("Infantry", Step("Destroy", "Gate"));

        VerifyOnly(nameof(ISiege.Destroy), inner, _infantry);
    }

    [Fact]
    public void Closed_gate_under_the_crosshair_is_broken_instead_of_the_inner_one()
    {
        AddInnerGate();
        var other = _siege.Add(SiegeObjectKind.Gate, x: 10, y: 20, isOurs: false);
        other.State = SiegeObjectState.Closed;

        Start("Infantry", Step("Destroy", "Gate"), other);

        VerifyOnly(nameof(ISiege.Destroy), other, _infantry);
    }

    [Theory]
    [InlineData("""{"order":"Charge"}""")]
    [InlineData("""{"order":"Charge","waitFor":{"event":"Arrived"}}""")]
    [InlineData("""{"order":"Destroy","object":{"kind":"Gate"}}""")]
    public void Way_to_the_gate_and_an_attack_break_the_inner_gate_at_once(string attack)
    {
        var inner = AddInnerGate();
        _siege.Add(SiegeObjectKind.Ladder, x: 5, y: 10);
        _infantry.HasArrived = false;

        Start("Infantry", Step("Guard", "Gate"), attack);

        VerifyOnly(nameof(ISiege.Destroy), inner, _infantry);
    }

    [Fact]
    public void Delayed_attack_after_the_way_to_the_gate_breaks_the_inner_gate_too()
    {
        var inner = AddInnerGate();
        _siege.Add(SiegeObjectKind.Ladder, x: 5, y: 10);

        Start("Infantry", Step("Guard", "Gate"), """{"order":"Charge","waitFor":{"event":"Elapsed","seconds":5}}""");
        _field.Orders.Should().ContainSingle().Which.Call.Should().Be(nameof(IBattlefield.Move));
        Wait(6);

        _field.Orders.Last().Call.Should().Be(nameof(ISiege.Destroy));
        _field.Orders.Last().Object.Should().BeSameAs(inner);
    }

    [Fact]
    public void Way_to_the_gate_alone_is_still_a_guard()
    {
        AddInnerGate();

        Start("Infantry", Step("Guard", "Gate"));

        _field.Orders.Should().ContainSingle().Which.Call.Should().Be(nameof(IBattlefield.Move));
    }

    [Theory]
    [InlineData(SiegeObjectKind.Ram, SiegeObjectState.Finished, true)]
    [InlineData(SiegeObjectKind.SiegeTower, SiegeObjectState.Climbable, true)]
    [InlineData(SiegeObjectKind.Ram, SiegeObjectState.Ready, false)]
    public void Troop_is_freed_from_the_finished_machine_before_it_goes_to_the_gate(SiegeObjectKind kind, SiegeObjectState state, bool isFreed)
    {
        var machine = _siege.Add(kind, x: 60);
        machine.State = state;
        machine.Users.Add(_infantry);
        AddInnerGate();

        Start("Infantry", Step("Destroy", "Gate"));

        _field.Orders.Select(order => order.Call).Should().Equal(isFreed ? [nameof(ISiege.Relieve), nameof(ISiege.Destroy)] : [nameof(ISiege.Destroy)]);
    }

    [Fact]
    public void Order_is_repeated_while_nobody_strikes_the_gate()
    {
        var inner = AddInnerGate();
        Start("Infantry", Step("Destroy", "Gate"));

        Wait(9);
        _field.Orders.Should().ContainSingle("the men need some time to begin");

        Wait(2);
        _field.Orders.Select(order => order.Call).Should().Equal(nameof(ISiege.Destroy), nameof(ISiege.DestroyAnew));
        _field.Orders.Last().Object.Should().BeSameAs(inner);
        _field.Orders.Last().Troops.Should().Equal(_infantry);

        Wait(11);
        _field.Orders.Should().HaveCount(3, "the gate is still not struck");
    }

    [Fact]
    public void Order_is_repeated_in_an_attack_that_is_stopped_by_the_gate()
    {
        AddInnerGate();
        Start("Infantry", Charge);

        Wait(11);

        _field.Orders.Last().Call.Should().Be(nameof(ISiege.DestroyAnew));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Order_is_not_repeated_while_the_gate_is_struck_or_the_troop_is_on_its_way(bool isStruck)
    {
        var inner = AddInnerGate();
        Start("Infantry", Step("Destroy", "Gate"));

        for (var second = 0; second < 30; second++)
        {
            inner.Strength -= isStruck ? 1 : 0;
            _infantry.Position += new FieldVector(0, isStruck ? 0 : 1);
            Wait(1);
        }

        _field.Orders.Should().ContainSingle();
    }

    [Fact]
    public void Order_is_repeated_to_the_troop_that_stands_behind_while_another_one_strikes()
    {
        var inner = AddInnerGate();
        _archers.Position = new FieldVector(0, 105);
        Start("All", Step("Destroy", "Gate"));

        for (var second = 0; second < 11; second++)
        {
            inner.Strength -= 5;
            Wait(1);
        }

        _field.Orders.Last().Call.Should().Be(nameof(ISiege.DestroyAnew));
        _field.Orders.Last().Troops.Should().Equal([_infantry], "the others are already striking the gate");
    }

    [Fact]
    public void Order_is_repeated_after_the_strikes_stop()
    {
        var inner = AddInnerGate();
        Start("Infantry", Step("Destroy", "Gate"));
        Wait(8);
        inner.Strength -= 50;
        Wait(8);
        _field.Orders.Should().ContainSingle();

        Wait(4);

        _field.Orders.Should().HaveCount(2);
    }

    [Fact]
    public void Order_is_not_repeated_after_another_order_or_when_the_gate_is_broken()
    {
        var inner = AddInnerGate();
        Start("Infantry", Step("Destroy", "Gate"));
        _executor.Cancel([_infantry]);
        Wait(20);
        _field.Orders.Should().ContainSingle("the player has told the troop something else");

        Start("Infantry", Step("Destroy", "Gate"));
        inner.State = SiegeObjectState.Destroyed;
        Wait(20);
        _field.Orders.Should().HaveCount(2, "the work is done");
    }

    private const string Charge = """{"order":"Charge"}""";

    [Fact]
    public void Troop_that_broke_the_outer_gate_goes_on_to_the_inner_one()
    {
        var (outer, inner) = AddClosedGates();
        Start("Infantry", Step("Destroy", "Gate"));
        Wait(5);

        BreakOuterGate(outer, inner);

        VerifyOrder(1, OrderKind.Destroy, _infantry);
        _field.Orders.Select(order => order.Object).Should().Equal(outer, inner);

        inner.State = SiegeObjectState.Destroyed;
        Wait(20);
        _field.Orders.Should().HaveCount(2, "both gates are broken");
    }

    [Theory]
    [InlineData("Infantry\",\"Ranged", true)]
    [InlineData("All", false)]
    public void Shooters_break_the_inner_gate_only_when_everybody_was_called(string called, bool doArchersShoot)
    {
        _archers.MissileRange = 150;
        var (outer, inner) = AddClosedGates();
        Start(called, Step("Destroy", "Gate"));

        BreakOuterGate(outer, inner);

        var orders = _field.Orders.Skip(1).ToList();
        orders[0].Object.Should().BeSameAs(inner);
        orders[0].Troops.Contains(_archers).Should().Be(!doArchersShoot);
        orders.Should().HaveCount(doArchersShoot ? 2 : 1);
    }

    [Fact]
    public void Attack_ordered_after_the_gate_begins_when_both_gates_are_broken()
    {
        var (outer, inner) = AddClosedGates();
        Start("Infantry", Step("Destroy", "Gate"), Charge);

        BreakOuterGate(outer, inner);
        _field.Orders.Last().Object.Should().BeSameAs(inner);
        _field.Orders.Should().HaveCount(2);

        inner.State = SiegeObjectState.Destroyed;
        Wait(5);
        VerifyOrder(2, OrderKind.Charge, _infantry);
    }

    [Fact]
    public void Way_back_ordered_after_the_gate_is_not_put_off_by_the_inner_one()
    {
        var (outer, inner) = AddClosedGates();
        Start("Infantry", Step("Destroy", "Gate"), """{"order":"FallBack"}""");

        BreakOuterGate(outer, inner);

        _field.Orders.Select(order => order.Object).Should().NotContain(inner, "the player has said what to do after the gate");
    }

    private (FakeSiegeObject Outer, FakeSiegeObject Inner) AddClosedGates()
    {
        var outer = _siege.Add(SiegeObjectKind.Gate, y: 100, isOurs: false);
        outer.State = SiegeObjectState.Closed;
        var inner = _siege.Add(SiegeObjectKind.Gate, y: 110, isOurs: false);
        inner.State = SiegeObjectState.Closed;
        return (outer, inner);
    }

    private void BreakOuterGate(FakeSiegeObject outer, FakeSiegeObject inner)
    {
        outer.State = SiegeObjectState.Destroyed;
        _siege.ClosedInnerGate = inner;
        Wait(1);
    }

    private FakeSiegeObject AddInnerGate()
    {
        _siege.Add(SiegeObjectKind.Gate, isOurs: false).State = SiegeObjectState.Destroyed;
        var inner = _siege.Add(SiegeObjectKind.Gate, y: 110, isOurs: false);
        inner.State = SiegeObjectState.Closed;
        _siege.ClosedInnerGate = inner;
        return inner;
    }

    private static string EveryStep(string order, string kind, string? side = null) =>
        Step(order, kind, side).Replace("\"kind\"", "\"every\":true,\"kind\"");

    private static string Step(string order, string kind, string? side = null) =>
        $$"""{"order":"{{order}}","object":{"kind":"{{kind}}"{{(side is null ? "" : $",\"side\":\"{side}\"")}}} }""";

    private static string Plan(string formation, params string[] steps) =>
        $$"""{"groups":[{"formations":["{{formation}}"],"steps":[{{string.Join(",", steps)}}]}]}""";

    private void Defend() => _siege.IsDefense = true;

    private void Start(string formation, params string[] steps) => _executor.Start(VoicePlan.Parse(Plan(formation, steps)), null, _now);

    private void Start(string formation, string step, ISiegeObject pointedAt) =>
        _executor.Start(VoicePlan.Parse(Plan(formation, step)), null, _now, pointedAt);

    private void VerifyOnly(string call, ISiegeObject siegeObject, params ITroop[] troops) => VerifyOnly(call, siegeObject, Array.Empty<string>(), troops);

    private void VerifyOnly(string call, ISiegeObject siegeObject, string[] messages, params ITroop[] troops)
    {
        var issued = _field.Orders.Should().ContainSingle().Subject;
        issued.Call.Should().Be(call);
        issued.Object.Should().BeSameAs(siegeObject);
        issued.Troops.Should().Equal(troops);
        _messages.Should().Equal(messages);
    }

    private void VerifyOrder(int index, OrderKind order, params ITroop[] troops)
    {
        _field.Orders[index].Order.Should().Be(order);
        _field.Orders[index].Troops.Should().Equal(troops);
    }

    private void VerifyStandsAt(ISiegeObject siegeObject, params ITroop[] troops)
    {
        var issued = _field.Orders.Should().ContainSingle().Subject;
        issued.Call.Should().Be(nameof(IBattlefield.Move));
        issued.Point.Should().Be(siegeObject.GuardPoint.Position);
        issued.Troops.Should().Equal(troops);
        _messages.Should().BeEmpty();
    }

    private void VerifyRefused(string message)
    {
        _messages.Should().Equal(message);
        _field.Orders.Should().BeEmpty();
    }

    private void Wait(float seconds)
    {
        const float tick = 0.25f;
        for (var end = _now + seconds; _now < end;)
        {
            _now += tick;
            _executor.Tick(_now);
        }
    }
}
