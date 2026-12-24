using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class NumberedGroupsTests
{
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);

    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0) { Number = 1 };
    private readonly FakeTroop _guards = new(FormationKind.Infantry, 60, 0) { Number = 5 };
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0) { Number = 8 };
    private readonly FakeTroop _enemy = new(FormationKind.Infantry, 0, 500) { Facing = FakeTroop.South, Number = 2 };

    public NumberedGroupsTests()
    {
        _field.Own.AddRange(new[] { _infantry, _guards, _cavalry });
        _field.Enemies.Add(_enemy);
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public void Order_reaches_only_the_group_with_the_number(int number)
    {
        Start($$"""{"formations":["Group{{number}}"],"steps":[{"order":"Charge"}]}""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_field.Own.Single(troop => troop.Number == number));
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Group1", "Infantry")]
    [InlineData("Infantry", "Group1")]
    public void Group_named_twice_gets_the_order_once(string first, string second)
    {
        Start($$"""{"formations":["{{first}}","{{second}}"],"steps":[{"order":"Charge"}]}""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().BeEquivalentTo(new[] { _infantry, _guards });
    }

    [Fact]
    public void Missing_group_is_reported_like_a_missing_kind_of_troops()
    {
        Start("""{"formations":["Group3","Group5"],"steps":[{"order":"Charge"}]}""");

        _messages.Should().Equal("Group3: no such troops under your command");
        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_guards);
    }

    [Fact]
    public void Empty_group_is_missing()
    {
        _guards.UnitCount = 0;

        Start("""{"formations":["Group5"],"steps":[{"order":"Charge"}]}""");

        _messages.Should().Equal("Group5: no such troops under your command");
        _field.Orders.Should().BeEmpty();
    }

    [Fact]
    public void Group_moved_separately_is_left_out_of_an_order_to_everyone()
    {
        Start(
            """{"formations":["Group5"],"steps":[{"order":"Charge"}]}""",
            """{"formations":["All"],"steps":[{"order":"StandYourGround"}]}""");

        _field.Orders.Single(order => order.Order == OrderKind.StandYourGround).Troops.Should().Equal(_infantry, _cavalry);
    }

    [Fact]
    public void Troops_can_line_up_behind_a_group()
    {
        Start("""{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Group5"},"approach":"Rear"}]}""");

        var issued = _field.Orders.Should().ContainSingle().Subject;
        issued.Troops.Should().Equal(_cavalry);
        issued.Point.X.Should().BeApproximately(_guards.Position.X, 0.1f);
        issued.Point.Y.Should().BeLessThan(_guards.Position.Y);
    }

    [Fact]
    public void Arrival_of_a_group_can_be_awaited()
    {
        _guards.HasArrived = false;
        Start("""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Arrived","formation":"Group5"}}]}""");
        _field.Orders.Should().BeEmpty();

        _guards.HasArrived = true;
        _executor.Tick(1);

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_cavalry);
    }

    [Theory]
    [InlineData("Group1")]
    [InlineData("Infantry")]
    public void Strike_waits_until_another_troop_is_in_melee(string awaited)
    {
        Start(
            """{"formations":["Group1"],"steps":[{"order":"Charge"}]}""",
            $$"""{"formations":["Group8"],"steps":[{"order":"Charge","waitFor":{"event":"Engaged","formation":"{{awaited}}"} } ]}""");
        _executor.Tick(30);
        _field.Orders.Should().ContainSingle("the first group is still on its way to the enemy").Which.Troops.Should().Equal(_infantry);

        _infantry.IsInMelee = true;
        _executor.Tick(31);

        _field.Orders.Should().HaveCount(2);
        _field.Orders[1].Troops.Should().Equal(_cavalry);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Melee_of_another_group_does_not_count()
    {
        Start("""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Engaged","formation":"Group1"}}]}""");

        _guards.IsInMelee = true;
        _enemy.IsInMelee = true;
        _executor.Tick(1);

        _field.Orders.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Arrived")]
    [InlineData("Engaged")]
    public void Nobody_waits_for_a_group_that_is_missing_or_destroyed(string awaited)
    {
        _guards.HasArrived = false;
        var wait = $$"""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"{{awaited}}","formation":"Group5"} } ]}""";
        Start(wait);

        _guards.UnitCount = 0;
        _executor.Tick(1);
        Start(wait);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: we have no Group5", "Cavalry: we have no Group5");
    }

    [Fact]
    public void Melee_of_nobody_in_particular_cannot_be_awaited()
    {
        Start("""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"Engaged"}}]}""");

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: Engaged has no value to wait for");
    }

    [Theory]
    [InlineData("\"All\"", "\"Group5\"", 1, 8)]
    [InlineData("", "\"Group5\"", 1, 8)]
    [InlineData("\"All\"", "\"Infantry\"", 8)]
    [InlineData("\"All\"", "\"Group1\",\"Cavalry\"", 5)]
    [InlineData("\"Infantry\"", "\"Group1\"", 5)]
    public void Excepted_troops_do_not_get_the_order(string formations, string except, params int[] obeying)
    {
        Start($$"""{"formations":[{{formations}}],"except":[{{except}}],"steps":[{"order":"Charge"}]}""");

        _field.Orders.Should().ContainSingle().Which.Troops.Cast<FakeTroop>().Select(troop => troop.Number).Should().Equal(obeying);
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[\"Group3\",\"Ranged\"]")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Exception_that_names_no_troops_changes_nothing(string except)
    {
        Start($$"""{"formations":["All"],"except":{{except}},"steps":[{"order":"Charge"}]}""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_infantry, _guards, _cavalry);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Excepted_troops_go_on_with_what_they_were_doing()
    {
        Start("""{"formations":["All"],"steps":[{"order":"HoldFire"},{"order":"Charge","waitFor":{"event":"Elapsed","seconds":10}}]}""");

        Start("""{"formations":["All"],"except":["Group5"],"steps":[{"order":"StandYourGround"}]}""");
        _executor.Tick(11);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.HoldFire, OrderKind.StandYourGround, OrderKind.Charge);
        _field.Orders[2].Troops.Should().Equal(_guards);
    }

    [Fact]
    public void Troops_excepted_from_a_separate_move_obey_the_order_to_everyone()
    {
        Start(
            """{"formations":["Infantry"],"except":["Group5"],"steps":[{"order":"Charge"}]}""",
            """{"formations":["All"],"steps":[{"order":"StandYourGround"}]}""");

        _field.Orders.Single(order => order.Order == OrderKind.StandYourGround).Troops.Should().Equal(_guards, _cavalry);
    }

    [Fact]
    public void Exception_is_shown_to_the_player()
    {
        VoicePlan.Parse("""{"groups":[{"formations":[],"except":["Group2","Ranged"],"steps":[{"order":"Charge","waitFor":{"event":"Engaged","formation":"Group1"}}]}]}""")
            .Describe().Should().Be("All except Group2, Ranged: Charge (when Group1 is in melee)");
    }

    [Theory]
    [InlineData("""{"order":"Charge","target":{"side":"Enemy","formation":"Group2"}}""")]
    [InlineData("""{"order":"MoveTo","target":{"side":"Enemy","formation":"Group2"}}""")]
    [InlineData("""{"order":"Charge","waitFor":{"event":"EnemyWithin","formation":"Group2","meters":900}}""")]
    public void Enemy_groups_have_no_numbers(string step)
    {
        Start($$"""{"formations":["Cavalry"],"steps":[{{step}}]}""");

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: the enemy has no Group2");
    }

    private void Start(params string[] groups) =>
        _executor.Start(VoicePlan.Parse($$"""{"groups":[{{string.Join(",", groups)}}]}"""), Hill, 0);
}
