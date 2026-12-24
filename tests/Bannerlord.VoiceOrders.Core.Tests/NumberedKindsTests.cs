using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class NumberedKindsTests
{
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);

    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _secondArchers = new(FormationKind.Ranged, 60, -20) { Number = 5 };
    private readonly FakeTroop _firstArchers = new(FormationKind.Ranged, 0, -20) { Number = 2 };
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0) { Number = 1 };
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0) { Number = 3 };

    public NumberedKindsTests()
    {
        _field.Own.AddRange(new[] { _secondArchers, _firstArchers, _infantry, _cavalry });
        _field.Enemies.Add(new FakeTroop(FormationKind.Ranged, 0, 500) { Facing = FakeTroop.South, Number = 1 });
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Theory]
    [InlineData("Ranged1", 2)]
    [InlineData("Ranged2", 5)]
    [InlineData("Infantry1", 1)]
    [InlineData("Cavalry1", 3)]
    public void Troops_of_a_kind_are_counted_by_their_group_numbers(string formation, int group)
    {
        Start($$"""{"formations":["{{formation}}"],"steps":[{"order":"Charge"}]}""");

        Numbers(_field.Orders.Should().ContainSingle().Subject).Should().Equal(group);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Empty_groups_are_not_counted()
    {
        _firstArchers.UnitCount = 0;

        Start("""{"formations":["Ranged1"],"steps":[{"order":"Charge"}]}""");

        Numbers(_field.Orders.Should().ContainSingle().Subject).Should().Equal(5);
    }

    [Fact]
    public void Missing_number_is_reported_like_a_missing_kind_of_troops()
    {
        Start("""{"formations":["Ranged3","HorseArcher1","Infantry1"],"steps":[{"order":"Charge"}]}""");

        _messages.Should().Equal("Ranged3: no such troops under your command", "HorseArcher1: no such troops under your command");
        Numbers(_field.Orders.Should().ContainSingle().Subject).Should().Equal(1);
    }

    [Theory]
    [InlineData("\"All\"", "\"Ranged2\"", 2, 1, 3)]
    [InlineData("\"Ranged\"", "\"Ranged1\"", 5)]
    [InlineData("\"Ranged\",\"Group2\",\"Ranged1\"", "", 5, 2)]
    public void Number_of_a_kind_works_together_with_other_names(string formations, string except, params int[] obeying)
    {
        Start($$"""{"formations":[{{formations}}],"except":[{{except}}],"steps":[{"order":"Charge"}]}""");

        Numbers(_field.Orders.Should().ContainSingle().Subject).Should().Equal(obeying);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Excepted_number_is_counted_among_all_the_commanded_troops()
    {
        Start(
            """{"formations":["Ranged1"],"steps":[{"order":"Charge"}]}""",
            """{"formations":["All"],"except":["Ranged2"],"steps":[{"order":"StandYourGround"}]}""");

        Numbers(_field.Orders.Single(order => order.Order == OrderKind.StandYourGround))
            .Should().Equal(new[] { 1, 3 }, "the first archers are moving but the second ones do not become the first");
    }

    [Fact]
    public void Number_means_the_same_troop_for_the_addressee_and_the_target()
    {
        _field.OutOfCommand.Add(_firstArchers);

        Start(
            """{"formations":["Ranged1"],"steps":[{"order":"HoldFire"}]}""",
            """{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Ranged1"},"approach":"Rear"}]}""");

        Numbers(_field.Orders.Single(order => order.Order == OrderKind.HoldFire)).Should().Equal(5);
        _field.Orders.Single(order => order.Order == OrderKind.MoveTo).Point.X.Should().BeApproximately(_secondArchers.Position.X, 0.1f);
    }

    [Theory]
    [InlineData("Arrived")]
    [InlineData("Engaged")]
    public void Awaited_number_is_counted_among_the_commanded_troops(string awaited)
    {
        _field.OutOfCommand.Add(_firstArchers);
        _firstArchers.IsInMelee = true;
        _secondArchers.HasArrived = false;
        Start(Waiting(awaited));
        _field.Orders.Should().BeEmpty("the archers of another commander do not count");

        _secondArchers.HasArrived = true;
        _secondArchers.IsInMelee = true;
        _executor.Tick(1);

        _field.Orders.Should().ContainSingle();
    }

    [Fact]
    public void Kind_without_a_number_still_means_any_friendly_troop()
    {
        _field.OutOfCommand.Add(_infantry);

        Start("""{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Infantry"},"approach":"Rear"}]}""");

        _field.Orders.Should().ContainSingle();
        _messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Arrived")]
    [InlineData("Engaged")]
    public void Numbered_troop_can_be_awaited(string awaited)
    {
        _firstArchers.HasArrived = false;
        _secondArchers.IsInMelee = true;
        Start(Waiting(awaited));
        _field.Orders.Should().BeEmpty("the second archers do not count");

        _firstArchers.HasArrived = true;
        _firstArchers.IsInMelee = true;
        _executor.Tick(1);

        _field.Orders.Should().ContainSingle();
    }

    [Theory]
    [InlineData("Arrived")]
    [InlineData("Engaged")]
    public void Destroyed_troop_does_not_pass_its_number_on_while_it_is_awaited(string awaited)
    {
        _firstArchers.HasArrived = false;
        _secondArchers.IsInMelee = true;
        Start(Waiting(awaited));

        _firstArchers.UnitCount = 0;
        _executor.Tick(1);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: we have no Ranged1");
    }

    [Fact]
    public void Destroyed_troop_does_not_pass_its_number_on_as_a_target()
    {
        Start("""{"formations":["Cavalry"],"steps":[{"order":"MoveTo","target":{"side":"Own","formation":"Ranged1"},"waitFor":{"event":"Elapsed","seconds":10} }]}""");

        _firstArchers.UnitCount = 0;
        _executor.Tick(11);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: we have no Ranged1");
    }

    [Fact]
    public void Destroyed_troop_does_not_pass_its_steps_on()
    {
        Start("""{"formations":["Ranged1"],"steps":[{"order":"HoldFire"},{"order":"Charge","waitFor":{"event":"Elapsed","seconds":10} }]}""");

        _firstArchers.UnitCount = 0;
        _executor.Tick(11);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.HoldFire);
    }

    [Fact]
    public void Next_plan_counts_the_troops_anew()
    {
        Start("""{"formations":["Ranged1"],"steps":[{"order":"HoldFire"}]}""");
        _firstArchers.UnitCount = 0;

        Start("""{"formations":["Ranged1"],"steps":[{"order":"Charge"}]}""");

        Numbers(_field.Orders.Last()).Should().Equal(5);
    }

    [Theory]
    [InlineData("""{"order":"Charge","target":{"side":"Enemy","formation":"Ranged1"}}""")]
    [InlineData("""{"order":"MoveTo","target":{"side":"Enemy","formation":"Ranged1"}}""")]
    public void Enemy_troops_have_no_numbers(string step)
    {
        Start($$"""{"formations":["Cavalry"],"steps":[{{step}}]}""");

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("Cavalry: the enemy has no Ranged1");
    }

    private static string Waiting(string awaited) =>
        $$"""{"formations":["Cavalry"],"steps":[{"order":"Charge","waitFor":{"event":"{{awaited}}","formation":"Ranged1"} }]}""";

    private static IEnumerable<int> Numbers(IssuedOrder order) => order.Troops.Cast<FakeTroop>().Select(troop => troop.Number);

    private void Start(params string[] groups) =>
        _executor.Start(VoicePlan.Parse($$"""{"groups":[{{string.Join(",", groups)}}]}"""), Hill, 0);
}
