using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Shooting;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class VolleyTests
{
    private const float Tired = 6;
    private readonly ShooterHand _hand = new();
    private readonly FakeShooters _shooters = new();
    private readonly FakeBattlefield _field = new();
    private readonly PlanExecutor _executor;
    private readonly FakeTroop _infantry = new(FormationKind.Infantry, 0, 0);
    private readonly FakeTroop _archers = new(FormationKind.Ranged, 0, -20) { MissileRange = 100 };
    private readonly FakeTroop _horseArchers = new(FormationKind.HorseArcher, 60, 0) { MissileRange = 80 };

    public VolleyTests()
    {
        _field.Own.AddRange([_infantry, _archers, _horseArchers]);
        _field.Enemies.Add(new FakeTroop(FormationKind.Cavalry, 0, 90));
        _executor = new PlanExecutor(_field, _ => { });
    }

    [Fact]
    public void Archer_without_a_command_shoots_as_he_likes() =>
        _hand.Next(HandState.Drawn, false, false, Tired, 0).Should().Be(HandMove.OwnWill);

    [Fact]
    public void Aiming_archer_keeps_the_bow_drawn_even_when_he_would_shoot()
    {
        _hand.Aim();

        _hand.Next(HandState.Idle, true, false, Tired, 0).Should().Be(HandMove.OwnWill, "he draws the bow himself");
        _hand.Next(HandState.Drawn, true, false, Tired, 1).Should().Be(HandMove.KeepDrawn);
        _hand.IsReady(1).Should().BeFalse("the bow is not drawn yet");
        _hand.Next(HandState.Drawn, false, false, Tired, 1.2f).Should().Be(HandMove.KeepDrawn);
        _hand.IsReady(1.2f).Should().BeTrue("he has taken aim");
    }

    [Fact]
    public void Tired_archer_lowers_the_bow_and_draws_it_again()
    {
        _hand.Aim();
        _hand.Next(HandState.Drawn, false, false, Tired, 0);

        _hand.Next(HandState.Drawn, false, false, Tired, 6).Should().Be(HandMove.Lower);
        _hand.IsReady(6).Should().BeFalse();
        _hand.Next(HandState.Drawn, true, false, Tired, 6.1f).Should().Be(HandMove.Lower, "the bow goes down for a while");
        _hand.Next(HandState.Idle, true, false, Tired, 6.5f).Should().Be(HandMove.OwnWill);
        _hand.Next(HandState.Drawn, true, false, Tired, 7).Should().Be(HandMove.KeepDrawn);
    }

    [Fact]
    public void Command_looses_one_arrow_and_the_next_one_is_held()
    {
        _hand.Aim();
        _hand.Next(HandState.Drawn, false, false, Tired, 0);

        _hand.Shoot(1);
        _hand.Next(HandState.Drawn, true, false, Tired, 1).Should().Be(HandMove.Loose);
        _hand.Next(HandState.Loosing, true, false, Tired, 1.1f).Should().Be(HandMove.OwnWill);
        _hand.IsAboutToShoot(1.1f).Should().BeFalse();
        _hand.Next(HandState.Reloading, false, false, Tired, 1.5f);
        _hand.Next(HandState.Drawn, false, false, Tired, 3).Should().Be(HandMove.KeepDrawn);
    }

    [Fact]
    public void Nobody_is_forced_to_shoot_when_a_friend_is_in_the_way()
    {
        _hand.Aim();
        _hand.Next(HandState.Drawn, false, false, Tired, 0);
        _hand.Shoot(1);

        _hand.Next(HandState.Drawn, false, true, Tired, 1).Should().Be(HandMove.OwnWill);
    }

    [Fact]
    public void Late_archer_misses_the_volley()
    {
        _hand.Aim();
        _hand.Shoot(0);
        _hand.Next(HandState.Reloading, false, false, Tired, 1);
        _hand.IsAboutToShoot(1).Should().BeTrue("he was reloading when the command came");

        _hand.Next(HandState.Drawn, false, false, Tired, 3.5f).Should().Be(HandMove.KeepDrawn);
    }

    [Fact]
    public void Volley_waits_for_most_of_the_archers()
    {
        var fire = new TroopFire(_shooters);
        fire.Volley(0);
        _shooters.Ready = 5;
        fire.Tick(1);
        _shooters.Shots.Should().Be(0);

        _shooters.Ready = 8;
        fire.Tick(2);
        _shooters.Shots.Should().Be(1);
        fire.IsShotPending.Should().BeTrue();

        _shooters.HasShot();
        fire.Tick(3);
        fire.IsUnderCommand.Should().BeFalse("one volley was ordered");
        _shooters.IsAiming.Should().BeFalse();
    }

    [Fact]
    public void Volley_does_not_wait_for_the_last_ones_for_long()
    {
        var fire = new TroopFire(_shooters);
        fire.Volley(0);
        _shooters.Ready = 2;
        fire.Tick(1);
        fire.Tick(6);

        _shooters.Shots.Should().Be(1);
    }

    [Fact]
    public void Volley_is_given_up_when_nobody_can_reach_the_enemy()
    {
        var fire = new TroopFire(_shooters);
        fire.Volley(0);
        fire.Tick(9);
        fire.IsShotPending.Should().BeTrue();
        fire.Tick(10);

        fire.IsUnderCommand.Should().BeFalse();
        _shooters.Shots.Should().Be(0);
    }

    [Fact]
    public void Aiming_troop_shoots_at_once_and_aims_again()
    {
        var fire = new TroopFire(_shooters);
        fire.Aim(0);
        fire.Tick(30);
        _shooters.Shots.Should().Be(0, "there was no command");

        _shooters.Ready = 9;
        fire.Volley(31);
        _shooters.Shots.Should().Be(1);
        _shooters.HasShot();
        fire.Tick(32);
        fire.IsAiming.Should().BeTrue();
    }

    [Fact]
    public void Archers_are_looked_through_once_a_frame()
    {
        var fire = new TroopFire(_shooters);
        fire.FireInVolleys(0);
        var before = _shooters.Passes;

        fire.Tick(0.1f);

        _shooters.Passes.Should().Be(before + 1, "a troop may have hundreds of archers");
    }

    [Fact]
    public void Command_given_before_the_bows_are_drawn_waits_for_them()
    {
        var fire = new TroopFire(_shooters);
        fire.Aim(0);
        fire.Volley(0);
        fire.Tick(1);
        _shooters.Shots.Should().Be(0);

        _shooters.Ready = 9;
        fire.Tick(2);
        _shooters.Shots.Should().Be(1);
    }

    [Fact]
    public void Aiming_troop_goes_on_aiming_when_the_enemy_is_too_far_for_a_volley()
    {
        var fire = new TroopFire(_shooters);
        fire.Aim(0);
        fire.Volley(0);
        fire.Tick(10);

        fire.IsAiming.Should().BeTrue();
        fire.IsShotPending.Should().BeFalse();
    }

    [Fact]
    public void Volleys_follow_one_another_until_they_are_stopped()
    {
        var fire = new TroopFire(_shooters);
        fire.FireInVolleys(0);
        foreach (var volley in Enumerable.Range(1, 3))
        {
            _shooters.Ready = 10;
            fire.Tick(volley * 5);
            _shooters.HasShot();
            fire.Tick(volley * 5 + 1);
        }

        _shooters.Shots.Should().Be(3);
        fire.IsShotPending.Should().BeFalse("the next step of the plan must not wait for the end of it");
        fire.Stop();
        _shooters.IsAiming.Should().BeFalse();
    }

    [Fact]
    public void Next_step_waits_until_the_arrows_are_loosed()
    {
        _archers.IsShotPending = true;
        Start("""{"formations":["Ranged"],"steps":[{"order":"Volley"},{"order":"Charge"}]}""");
        _executor.Tick(5);
        Issued().Should().Equal(OrderKind.Volley);

        _archers.IsShotPending = false;
        _executor.Tick(6);
        Issued().Should().Equal(OrderKind.Volley, OrderKind.Charge);
    }

    [Fact]
    public void Command_to_nobody_in_particular_is_for_those_who_aim()
    {
        _archers.IsAiming = true;

        Start("""{"formations":[],"steps":[{"order":"Volley"}]}""");

        _field.Orders.Single().Troops.Should().Equal(_archers);
    }

    [Fact]
    public void Command_to_nobody_in_particular_does_not_disturb_the_infantry()
    {
        Start("""{"formations":["Infantry"],"steps":[{"order":"StandYourGround"},{"order":"Charge","waitFor":{"event":"Elapsed","seconds":5}}]}""");

        Start("""{"formations":[],"steps":[{"order":"TakeAim"}]}""");
        _executor.Tick(6);

        _field.Orders.Single(order => order.Order == OrderKind.TakeAim).Troops.Should().Equal(_archers, _horseArchers);
        Issued().Last().Should().Be(OrderKind.Charge, "the plan of the infantry goes on");
    }

    [Fact]
    public void Volley_is_aimed_at_the_named_enemy()
    {
        Start("""{"formations":["Ranged"],"steps":[{"order":"Volley","target":{"side":"Enemy","formation":"Cavalry"}}]}""");

        _field.Orders.Single().Target.Should().Be(_field.Enemies.Single());
    }

    private void Start(string group) => _executor.Start(VoicePlan.Parse($$"""{"groups":[{{group}}]}"""), null, 0);

    private IEnumerable<OrderKind> Issued() => _field.Orders.Select(order => order.Order);

    private sealed class FakeShooters : IShooters
    {
        private bool _isShooting;

        public int Ready { get; set; }

        public int Passes { get; private set; }

        public int Shots { get; private set; }

        public bool IsAiming { get; private set; }

        public ShootersState Aim(float now)
        {
            IsAiming = true;
            Passes++;
            return new ShootersState(10, Ready, _isShooting);
        }

        public void Shoot(float now)
        {
            Shots++;
            _isShooting = true;
        }

        public void ShootAtWill() => IsAiming = false;

        public void HasShot()
        {
            _isShooting = false;
            Ready = 0;
        }
    }
}
