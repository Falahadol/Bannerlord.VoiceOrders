using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class EveryOrderTests
{
    private const string EnemyInfantry = "\"target\":{\"side\":\"Enemy\",\"formation\":\"Infantry\"}";
    private static readonly GroundPoint Hill = new(new FieldVector(70, 80), 12);

    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _cavalry = new(FormationKind.Cavalry, -60, 0);
    private readonly FakeTroop _enemy = new(FormationKind.Infantry, 0, 500) { Facing = FakeTroop.South };
    private readonly FakeSiegeObject _stones;
    private float _now;

    public EveryOrderTests()
    {
        _field.Own.AddRange(new[]
        {
            new FakeTroop(FormationKind.Infantry, 0, 0),
            new FakeTroop(FormationKind.Ranged, 0, -20) { MissileRange = 100 },
            _cavalry,
            new FakeTroop(FormationKind.HorseArcher, 60, 0) { MissileRange = 80 }
        });
        _field.Enemies.Add(_enemy);
        var siege = new FakeSiege(_field) { IsDefense = true };
        siege.Add(SiegeObjectKind.Catapult);
        siege.Add(SiegeObjectKind.Trebuchet, isOurs: false);
        _stones = siege.Add(SiegeObjectKind.Stones);
        siege.Add(SiegeObjectKind.Gate).State = SiegeObjectState.Open;
        siege.Add(SiegeObjectKind.Gate).State = SiegeObjectState.Closed;
        _field.Siege = siege;
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    public static TheoryData<OrderKind, string, bool> Orders { get; } = new()
    {
        { OrderKind.Move, nameof(IBattlefield.Move), true },
        { OrderKind.MoveTo, nameof(IBattlefield.FormUp), false },
        { OrderKind.FollowMe, nameof(IBattlefield.Issue), true },
        { OrderKind.Charge, nameof(IBattlefield.Issue), true },
        { OrderKind.Melee, nameof(IBattlefield.Issue), true },
        { OrderKind.Advance, nameof(IBattlefield.Issue), true },
        { OrderKind.FallBack, nameof(IBattlefield.Issue), true },
        { OrderKind.StandYourGround, nameof(IBattlefield.Issue), true },
        { OrderKind.Retreat, nameof(IBattlefield.Issue), true },
        { OrderKind.ArrangementLine, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementCloseOrder, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementLoose, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementCircular, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementSchiltron, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementVee, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementColumn, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementScatter, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementArc, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementWideArc, nameof(IBattlefield.Issue), false },
        { OrderKind.ArrangementConvexArc, nameof(IBattlefield.Issue), false },
        { OrderKind.FireAtWill, nameof(IBattlefield.Issue), false },
        { OrderKind.HoldFire, nameof(IBattlefield.Issue), false },
        { OrderKind.TakeAim, nameof(IBattlefield.Issue), false },
        { OrderKind.Volley, nameof(IBattlefield.Issue), false },
        { OrderKind.FireInVolleys, nameof(IBattlefield.Issue), false },
        { OrderKind.Mount, nameof(IBattlefield.Issue), false },
        { OrderKind.Dismount, nameof(IBattlefield.Issue), false },
        { OrderKind.LookAtEnemy, nameof(IBattlefield.Issue), false },
        { OrderKind.LookAtDirection, nameof(IBattlefield.LookAt), false },
        { OrderKind.AIControlOn, nameof(IBattlefield.Issue), true },
        { OrderKind.AIControlOff, nameof(IBattlefield.Issue), false },
        { OrderKind.Man, nameof(ISiege.Man), true },
        { OrderKind.Leave, nameof(ISiege.Leave), true },
        { OrderKind.Destroy, nameof(ISiege.Destroy), true },
        { OrderKind.CloseGate, nameof(ISiege.SwitchGate), true },
        { OrderKind.OpenGate, nameof(ISiege.SwitchGate), true },
        { OrderKind.Guard, nameof(IBattlefield.Move), true }
    };

    [Fact]
    public void No_order_is_left_without_a_test() =>
        Orders.Select(row => (OrderKind)row[0]).Should().BeEquivalentTo(
            Enum.GetValues(typeof(OrderKind)).Cast<OrderKind>().Except([OrderKind.ShootAt, OrderKind.Circle, OrderKind.Protect, OrderKind.Surround, OrderKind.Skirmish, OrderKind.Split, OrderKind.Unite]),
            "a new order has to be described in the table above, ShootAt names targets for the guns, and the others go on for long and have tests of their own");

    [Theory]
    [MemberData(nameof(Orders))]
    public void Reaches_the_named_troops_and_nobody_else(OrderKind order, string call, bool endsMarch)
    {
        _ = endsMarch;
        StandAtTheStonesToLeave(order);

        Start(Step(order));
        Wait(5);

        var issued = _field.Orders.Should().ContainSingle().Subject;
        issued.Order.Should().Be(Given(order));
        issued.Call.Should().Be(call);
        issued.Troops.Should().Equal(_cavalry);
        _messages.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Orders))]
    public void Only_orders_that_move_the_troop_stop_the_pursuit_of_a_target(OrderKind order, string call, bool endsMarch)
    {
        _ = call;
        StandAtTheStonesToLeave(order);

        Start($$"""{"order":"MoveTo",{{EnemyInfantry}},"distance":100}""", Step(order, "\"waitFor\":{\"event\":\"Elapsed\",\"seconds\":1}"));
        Wait(1);
        _field.Orders.Select(issued => issued.Order).Should().Equal(OrderKind.MoveTo, Given(order));

        _enemy.Position += new FieldVector(200, 0);
        Wait(4);

        _field.Orders.Skip(2).Any(issued => issued.Order == OrderKind.MoveTo).Should().Be(!endsMarch, "a corrected destination would override {0}", order);
    }

    [Theory]
    [InlineData(OrderKind.Charge)]
    [InlineData(OrderKind.Melee)]
    [InlineData(OrderKind.Advance)]
    public void Attack_on_a_named_enemy_keeps_the_target(OrderKind order)
    {
        Start($$"""{"order":"{{order}}",{{EnemyInfantry}}}""");

        var issued = _field.Orders.Should().ContainSingle().Subject;
        issued.Order.Should().Be(order);
        issued.Call.Should().Be(nameof(IBattlefield.Engage));
        issued.Target.Should().Be(_enemy);
        issued.Troops.Should().Equal(_cavalry);
    }

    [Theory]
    [InlineData("Infantry")]
    [InlineData("Ranged")]
    [InlineData("Cavalry")]
    [InlineData("HorseArcher")]
    [InlineData("Infantry", "HorseArcher")]
    public void Every_kind_of_troop_can_be_named(params string[] kinds)
    {
        var formations = string.Join(",", kinds.Select(kind => $"\"{kind}\""));

        _executor.Start(VoicePlan.Parse($$"""{"groups":[{"formations":[{{formations}}],"steps":[{"order":"HoldFire"}]}]}"""), Hill, 0);

        _field.Orders.Should().ContainSingle().Which.Troops.Select(troop => troop.Kind.ToString()).Should().Equal(kinds);
    }

    private void StandAtTheStonesToLeave(OrderKind order)
    {
        if (order == OrderKind.Leave)
        {
            _stones.Users.Add(_cavalry);
        }
    }

    private static string Step(OrderKind order, string? wait = null)
    {
        var details = order switch
        {
            OrderKind.MoveTo => $",{EnemyInfantry}",
            OrderKind.Man or OrderKind.Guard => ",\"object\":{\"kind\":\"Catapult\"}",
            OrderKind.Destroy => ",\"object\":{\"kind\":\"Trebuchet\"}",
            _ => ""
        };
        return $$"""{"order":"{{order}}"{{details}}{{(wait is null ? "" : $",{wait}")}}}""";
    }

    private static OrderKind Given(OrderKind order) => order == OrderKind.Guard ? OrderKind.Move : order;

    private void Start(params string[] steps) =>
        _executor.Start(VoicePlan.Parse($$"""{"groups":[{"formations":["Cavalry"],"steps":[{{string.Join(",", steps)}}]}]}"""), Hill, 0);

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
