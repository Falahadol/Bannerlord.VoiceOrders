using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SiegeCrewsTests
{
    private const string Stop = """{"order":"StandYourGround"}""";

    private readonly FakeBattlefield _field = new();
    private readonly FakeSiege _siege;
    private readonly List<string> _messages = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0) { Number = 1 };
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 50, 0) { Number = 2 };
    private float _now;

    public SiegeCrewsTests()
    {
        _siege = new FakeSiege(_field);
        _field.Siege = _siege;
        _field.Own.AddRange(new[] { _infantry, _archers });
        _executor = new PlanExecutor(_field, _messages.Add);
    }

    [Fact]
    public void Troops_at_the_machine_are_called_by_it()
    {
        _siege.Add(SiegeObjectKind.Ladder).Users.Add(_archers);

        Start(Crew("Ladder", """{"order":"HoldFire"}"""));

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_archers);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Only_the_named_side_is_called()
    {
        _siege.Add(SiegeObjectKind.SiegeTower, x: -50).Users.Add(_infantry);
        _siege.Add(SiegeObjectKind.SiegeTower, x: 50).Users.Add(_archers);

        Start(Crew("SiegeTower\",\"side\":\"Left", """{"order":"HoldFire"}"""));

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_infantry);
    }

    [Fact]
    public void Machines_of_the_enemy_do_not_shift_the_sides()
    {
        _siege.Add(SiegeObjectKind.Catapult, x: -500, isOurs: false);
        _siege.Add(SiegeObjectKind.Catapult, x: -50).Users.Add(_infantry);
        _siege.Add(SiegeObjectKind.Catapult, x: 50).Users.Add(_archers);

        Start(Crew("Catapult\",\"side\":\"Left", """{"order":"HoldFire"}"""));

        _field.Orders.Should().ContainSingle().Which.Troops.Should().Equal(_infantry);
    }

    [Fact]
    public void Nobody_at_the_machine_gives_a_message_and_no_orders()
    {
        _siege.Add(SiegeObjectKind.Ram);

        Start(Crew("Ram", """{"order":"HoldFire"}"""));

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal("crew of Ram: there is no such troop");
    }

    [Fact]
    public void Nobody_is_at_a_machine_outside_a_siege()
    {
        _field.Siege = null;

        Start(Crew("Ram", Stop));

        _field.Orders.Should().BeEmpty();
        _messages.Should().ContainSingle();
    }

    [Fact]
    public void Troop_under_another_command_is_not_called()
    {
        _siege.Add(SiegeObjectKind.Ram).Users.Add(_archers);
        _field.OutOfCommand.Add(_archers);

        Start(Crew("Ram", Stop));

        _field.Orders.Should().BeEmpty();
    }

    [Fact]
    public void Those_who_come_later_are_not_given_the_next_steps()
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.Users.Add(_infantry);
        Start(Crew("Ram", """{"order":"HoldFire"}""", """{"order":"Charge","waitFor":{"event":"Elapsed","seconds":5}}"""));

        ram.Users.Add(_archers);
        Wait(6);

        _field.Orders.Last().Order.Should().Be(OrderKind.Charge);
        _field.Orders.Last().Troops.Should().Equal(_infantry);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stop_recalls_the_men_until_the_machine_is_manned_again(bool isCalledByWork)
    {
        var ram = _siege.Add(SiegeObjectKind.Ram);
        ram.CrewSize = 8;
        Start(Named("Infantry", Man("Ram")));

        Start(isCalledByWork ? Crew("Ram", Stop) : Named("Infantry", Stop));
        Wait(5);

        ram.Users.Should().BeEmpty();
        ram.SentByTheGame.Should().BeEmpty();
        ram.IsReserved.Should().BeTrue();
        _field.Orders.Last().Order.Should().Be(OrderKind.StandYourGround);
        _messages.Should().BeEmpty();

        Start(Named("Infantry", Man("Ram")));
        ram.Users.Should().Equal(_infantry);
    }

    [Fact]
    public void Stop_for_everyone_does_not_leave_the_machines_without_men()
    {
        var catapult = _siege.Add(SiegeObjectKind.Catapult);
        catapult.Users.Add(_infantry);

        Start(Named("All", Stop));

        catapult.Users.Should().Equal(_infantry);
    }

    [Fact]
    public void Troop_sent_to_a_machine_and_told_to_stand_there_stays_at_it()
    {
        var catapult = _siege.Add(SiegeObjectKind.Catapult);

        Start(Named("Infantry", Man("Catapult"), Stop));

        catapult.Users.Should().Equal(_infantry);
    }

    [Fact]
    public void Several_targets_add_up_and_a_new_phrase_replaces_them()
    {
        var (tower, ram, gun) = Targets();
        Start(Named("All", ShootAt("SiegeTower"), ShootAt("Ram")));
        _siege.Marked.Should().BeEquivalentTo(new[] { tower, ram });

        Start(Named("All", ShootAt("Ram")));

        _siege.Marked.Should().Equal(ram);
        _field.Orders.Should().BeEmpty();
        _messages.Should().BeEmpty();
        gun.Users.Should().NotBeEmpty();
    }

    [Fact]
    public void Shooting_at_will_forgets_the_targets()
    {
        Targets();
        Start(Named("All", ShootAt("Ram")));

        Start(Named("All", """{"order":"ShootAt"}"""));

        _siege.Marked.Should().BeEmpty();
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Target_out_of_reach_is_marked_only_when_it_can_be_shot()
    {
        var (tower, _, gun) = Targets();
        _siege.Reaching.Remove(tower);
        Start(Named("All", ShootAt("SiegeTower"), ShootAt("Ram")));
        _siege.Marked.Should().NotContain(tower);

        _siege.Reaching[tower] = new[] { gun };
        Wait(3);

        _siege.Marked.Should().Contain(tower);
    }

    [Fact]
    public void Target_that_silences_a_gun_is_left_out()
    {
        var (tower, ram, gun) = Targets();
        var other = AddGun(_archers);
        _siege.Reaching[ram] = new[] { gun, other };
        _siege.Reaching[tower] = new[] { gun };

        Start(Named("All", ShootAt("SiegeTower"), ShootAt("Ram")));

        _siege.Marked.Should().Equal(new[] { ram }, "a gun waits in vain for a marked target it cannot reach");
    }

    [Theory]
    [InlineData(SiegeObjectState.Destroyed)]
    [InlineData(SiegeObjectState.Climbable)]
    public void Finished_target_is_not_shot_any_more(SiegeObjectState state)
    {
        var (tower, _, _) = Targets();
        Start(Named("All", ShootAt("SiegeTower")));

        tower.State = state;
        Wait(0.25f);

        _siege.Marked.Should().BeEmpty();
    }

    [Fact]
    public void Reach_is_not_checked_all_the_time()
    {
        Targets();
        Start(Named("All", ShootAt("Ram")));

        Wait(10);

        _siege.Checks.Should().BeInRange(3, 7);
    }

    [Fact]
    public void Troop_without_a_gun_cannot_choose_targets()
    {
        Targets();

        Start(Named("Ranged", ShootAt("Ram")));

        _siege.Marked.Should().BeEmpty();
        _messages.Should().Equal("Ranged: nobody is at a siege engine");
    }

    [Fact]
    public void Guns_of_the_allies_obey_the_order_for_everyone()
    {
        var (_, ram, _) = Targets();
        _field.OutOfCommand.Add(_infantry);

        Start(Named("All", ShootAt("Ram")));

        _siege.Marked.Should().Equal(ram);
    }

    [Theory]
    [InlineData("Ladder", "Ladder is not a target for siege engines")]
    [InlineData("Trebuchet", "there is no Trebuchet")]
    [InlineData("Catapult", "only we have Catapult")]
    public void Impossible_target_is_refused_and_the_former_one_stays(string kind, string reason)
    {
        var (_, ram, _) = Targets();
        Start(Named("All", ShootAt("Ram")));

        Start(Named("All", ShootAt(kind)));

        _siege.Marked.Should().Equal(ram);
        _messages.Should().Equal($"All: {reason}");
    }

    [Theory]
    [InlineData("Ram", "Trebuchet")]
    [InlineData("Trebuchet", "Ram")]
    public void One_impossible_target_does_not_cancel_the_other(string first, string second)
    {
        var (_, ram, _) = Targets();

        Start(Named("All", ShootAt(first), ShootAt(second)));

        _siege.Marked.Should().Equal(ram);
        _messages.Should().Equal("All: there is no Trebuchet");
    }

    [Fact]
    public void Choice_of_targets_does_not_cancel_the_plans_of_the_troops()
    {
        Targets();
        Start(Named("Ranged", """{"order":"HoldFire"}""", """{"order":"Charge","waitFor":{"event":"Elapsed","seconds":5}}"""));

        Start(Named("All", ShootAt("Ram")));
        Wait(6);

        _field.Orders.Select(order => order.Order).Should().Equal(OrderKind.HoldFire, OrderKind.Charge);
    }

    [Fact]
    public void Targets_are_forgotten_when_the_player_cannot_command()
    {
        Targets();
        Start(Named("All", ShootAt("Ram")));

        _executor.CancelAll();
        Wait(5);

        _siege.Marked.Should().BeEmpty();
    }

    [Fact]
    public void Nothing_is_shot_outside_a_siege()
    {
        _field.Siege = null;

        Start(Named("All", ShootAt("Ram")));

        _messages.Should().Equal("All: this is not a siege");
    }

    private (FakeSiegeObject Tower, FakeSiegeObject Ram, FakeSiegeObject Gun) Targets()
    {
        _siege.IsDefense = true;
        var gun = AddGun(_infantry);
        var tower = _siege.Add(SiegeObjectKind.SiegeTower, isOurs: false);
        var ram = _siege.Add(SiegeObjectKind.Ram, isOurs: false);
        _siege.Reaching[tower] = _siege.Reaching[ram] = new[] { gun };
        return (tower, ram, gun);
    }

    private FakeSiegeObject AddGun(ITroop crew)
    {
        var gun = _siege.Add(SiegeObjectKind.Catapult);
        gun.Users.Add(crew);
        return gun;
    }

    private static string Man(string kind) => Step("Man", kind);

    private static string ShootAt(string kind) => Step("ShootAt", kind);

    private static string Step(string order, string kind) => $$"""{"order":"{{order}}","object":{"kind":"{{kind}}"} }""";

    private static string Named(string formation, params string[] steps) => $$"""{"formations":["{{formation}}"],"steps":[{{string.Join(",", steps)}}]}""";

    private static string Crew(string kind, params string[] steps) =>
        $$"""{"formations":["All"],"crewOf":{"kind":"{{kind}}"},"steps":[{{string.Join(",", steps)}}]}""";

    private void Start(string group) => _executor.Start(VoicePlan.Parse($$"""{"groups":[{{group}}]}"""), null, _now);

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
