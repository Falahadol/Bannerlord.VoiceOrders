using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class DividedTroopsTests
{
    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0) { Number = 1 };
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 0, -20) { Number = 2, MissileRange = 100 };
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0) { Number = 3, UnitCount = 31 };
    private readonly FakeTroop _enemy = new(FormationKind.Infantry, 0, 300) { Facing = FakeTroop.South, Width = 60 };
    private float _now = 100;

    public DividedTroopsTests()
    {
        _field.Own.AddRange([_infantry, _archers, _cavalry]);
        _field.Enemies.Add(_enemy);
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    private FakeTroop Separated => _field.Own.Skip(3).Should().ContainSingle().Subject;

    [Fact]
    public async Task One_troop_closes_the_pincers_with_its_halves()
    {
        await Hear("Конница, в клещи.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"Surround","at":"Enemy All"}]}]""");

        (_cavalry.UnitCount + Separated.UnitCount).Should().Be(31);
        Separated.UnitCount.Should().Be(15);
        March();

        _cavalry.Position.X.Should().BeLessThan(-30, "the left half goes to the left of the enemy");
        Separated.Position.X.Should().BeGreaterThan(30, "the right half goes to the right of the enemy");
        _field.Orders.Where(order => order.Order == OrderKind.Charge).SelectMany(order => order.Troops).Should().BeEquivalentTo(new[] { _cavalry, Separated });
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Without_a_free_group_the_whole_troop_goes_one_way()
    {
        _field.HasFreeGroups = false;

        await Hear("Конница, в клещи.", """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"Surround","at":"Enemy All"}]}]""");

        _messages.Should().ContainSingle().Which.Should().Be("group 3 cannot be divided");
        _field.Orders.Should().OnlyContain(order => order.Troops.Single() == _cavalry);
        _field.Orders.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Divided_troop_is_not_divided_again()
    {
        const string plan = """[{"to":"","who":["Cavalry"],"do":[{"wait":null,"do":"Surround","at":"Enemy All"}]}]""";
        await Hear("Конница, в клещи.", plan);
        var half = Separated;

        await Hear("Конница, в клещи.", plan);

        _field.Own.Should().HaveCount(4, "both halves are cavalry already, so each of them takes its side");
        half.UnitCount.Should().Be(15);
    }

    [Fact]
    public async Task Order_to_one_half_leaves_the_other_where_it_was()
    {
        await Hear("Правая половина пехоты, вперёд.", """[{"to":"правая половина пехоты","who":["Infantry"],"do":[{"wait":null,"do":"Charge"}]}]""");

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(Separated);
    }

    [Fact]
    public async Task Halves_stand_side_by_side_and_follow_the_rest_of_the_order()
    {
        await Hear("Пехота, разделитесь и в атаку.", """[{"to":"пехота","who":["Infantry"],"do":[{"wait":null,"do":"Split"},{"wait":null,"do":"Charge"}]}]""");

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.MoveTo, OrderKind.Charge);
        _field.Orders.Should().OnlyContain(order => order.Troops.SequenceEqual(new[] { _infantry, Separated }));
    }

    [Fact]
    public async Task Halves_unite_into_the_first_of_them()
    {
        await Hear("Пехота, разделитесь.", "[]");
        var half = Separated;

        await Hear("Пехота, соединитесь.", "[]");

        _infantry.UnitCount.Should().Be(50);
        half.UnitCount.Should().Be(0);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Undivided_troop_has_nobody_to_unite_with()
    {
        await Hear("Пехота, соединитесь.", "[]");

        _messages.Should().ContainSingle().Which.Should().Be("Infantry: there is nobody to unite with");
    }

    [Fact]
    public void Breaking_through_ends_beyond_the_enemy_without_turning_back()
    {
        _cavalry.Position = new FieldVector(0, 0);

        Order("Cavalry", """{"order":"MoveTo","target":{"side":"Enemy","formation":"Infantry"},"approach":"Through","distance":100}""");
        for (var second = 0; second < 60; second++)
        {
            _cavalry.Walk(12);
            _enemy.Position += new FieldVector(0, _enemy.Position.Y > 200 ? -2 : 0);
            Wait(1);
        }

        _cavalry.Position.Y.Should().BeGreaterThan(_enemy.Position.Y + 90);
        Math.Abs(_cavalry.Position.X).Should().BeLessThan(5);
        _field.Orders.Should().OnlyContain(order => order.Facing.Y > 0.9f, "the way leads straight on");
    }

    [Fact]
    public void Riders_stuck_among_the_enemies_are_driven_on_again_and_again()
    {
        StickInTheEnemyLine();
        var drivenBefore = Rides.Count;

        Wait(20);

        Rides.Count.Should().BeGreaterOrEqualTo(drivenBefore + 9, "one order to move is not enough to get out of a fight");
        Rides.Select(ride => ride.Point).Distinct().Should().ContainSingle("they go on to the same place beyond the enemy");
        _field.Orders.Should().NotContain(order => order.Order == OrderKind.Charge, "the attack comes after the ride");

        for (var second = 0; second < 20; second++)
        {
            _cavalry.Walk(12);
            Wait(1);
        }

        _cavalry.Position.Y.Should().BeGreaterThan(_enemy.Position.Y + 90);
        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
    }

    [Fact]
    public void Riders_who_cannot_break_through_get_the_next_order_after_all()
    {
        StickInTheEnemyLine();

        Wait(45);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge, "nobody waits forever");
    }

    [Fact]
    public void Riders_are_driven_only_when_the_enemy_is_near()
    {
        _cavalry.Position = new FieldVector(0, 0);
        Order("Cavalry", BreakThrough);
        Wait(6);

        Rides.Should().BeEmpty("far from the enemy they keep their formation");
    }

    private const string BreakThrough = """{"order":"MoveTo","target":{"side":"Enemy","formation":"Infantry"},"approach":"Through","distance":100}""";

    private IReadOnlyList<IssuedOrder> Rides => _field.Orders.Where(order => order.Call == nameof(FakeBattlefield.RideThrough)).ToList();

    private void StickInTheEnemyLine()
    {
        _cavalry.Position = new FieldVector(0, 270);
        Order("Cavalry", BreakThrough + """,{"order":"Charge"}""");
        Wait(3);
        _cavalry.Position = new FieldVector(0, 299);
        Wait(1);
    }

    [Fact]
    public void Skirmishers_shoot_and_step_back_only_from_those_who_come_for_them()
    {
        _enemy.Position = new FieldVector(0, 30);
        Order("Ranged", """{"order":"Skirmish","target":{"side":"Enemy","formation":"All"}}""");
        Wait(5);
        _field.Orders.Select(order => order.Order).Should().Equal([OrderKind.FireAtWill], "the enemy stands still");

        _enemy.IsMoving = true;
        Wait(1);

        var step = _field.Orders.Last();
        step.Point.Y.Should().BeApproximately(-55, 1);
        step.Facing.Y.Should().BeApproximately(1, 0.01f, "they stop with their faces to the enemy");
    }

    [Fact]
    public void Skirmishers_have_time_to_shoot_between_the_steps_back()
    {
        _enemy.Position = new FieldVector(0, 30);
        _enemy.IsMoving = true;
        Order("Ranged", """{"order":"Skirmish","target":{"side":"Enemy","formation":"All"}}""");
        _archers.Walk(1000);
        Wait(2);
        var stepsBack = _field.Orders.Count(order => order.Order == OrderKind.MoveTo);
        _enemy.Position = new FieldVector(0, -10);

        Wait(4);
        _field.Orders.Count(order => order.Order == OrderKind.MoveTo).Should().Be(stepsBack);
        Wait(4);
        _field.Orders.Count(order => order.Order == OrderKind.MoveTo).Should().Be(stepsBack + 1);
    }

    private async Task Hear(string phrase, string answer)
    {
        var models = new FakeModels { QwenAnswer = answer };
        var order = await models.Interpreter.InterpretOrderAsync("", phrase, null, CancellationToken.None);
        _executor.Start(order.Meaning!, null, _now);
    }

    private void Order(string formation, string step) =>
        _executor.Start(VoicePlan.Parse($$"""{"groups":[{"formations":["{{formation}}"],"steps":[{{step}}]}]}"""), null, _now);

    private void March()
    {
        for (var step = 0; step < 40; step++)
        {
            foreach (var troop in _field.Own)
            {
                troop.Walk(40);
            }

            Wait(2);
        }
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
