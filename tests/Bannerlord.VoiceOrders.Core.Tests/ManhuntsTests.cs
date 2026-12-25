using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class ManhuntsTests
{
    private const string Customer = "customer";
    private const string Target = "target";
    private const string Captain = "captain1";
    private const int Year = 365;

    private readonly FakeEventWorld _world = new();
    private readonly FakeSquads _squads = new();
    private readonly EventBook _book = new();
    private readonly Manhunts _hunts;

    public ManhuntsTests()
    {
        _hunts = new Manhunts(_book, _world, _squads, new Random(1));
        _world.Gold[PlayerHunt.Player] = 20000;
    }

    [Fact]
    public void Offended_lord_hires_a_squad_without_the_player()
    {
        PassDaysUntil(() => _squads.Sent.Count > 0, Offend);

        var hunt = _hunts.All.Single();
        hunt.State.Should().Be(ManhuntState.Chasing);
        _world.GoldOf(Customer).Should().Be(60000 - hunt.Advance);
        _world.PlayerGold.Should().Be(20000);
        _world.News.First().Should().Contain(Target).And.NotContain(Customer, "a rumour never names the one who pays");
    }

    [Fact]
    public void Nobody_is_hunted_without_a_heavy_grudge()
    {
        PassDaysUntil(() => _hunts.All.Count > 0, () => { }).Should().BeFalse();
    }

    [Fact]
    public void Captured_target_is_brought_to_the_customer()
    {
        _hunts.StartNow(Customer, Target);
        _hunts.OnTargetCaptured(Captain, Target);

        PassDays(3);

        _squads.HandedOver.Should().Equal((Target, Customer));
        _squads.Dismissed.Should().Equal(Captain);
        _hunts.All.Should().BeEmpty();
        _book.Captives.Single().Person.Should().Be(Target);
        _book.Grudges.Between(Target, Customer, _world.Today).Should().ContainSingle();
    }

    [Fact]
    public void Squad_beaten_by_the_player_leaves_its_captain_to_the_player()
    {
        _hunts.OnCaptainBeaten(_hunts.StartNow(Customer, Target)!, true);

        _hunts.All.Should().BeEmpty();
        _squads.Dismissed.Should().BeEmpty();
        _world.RelationWithPlayer(Target).Should().Be(5);
        _book.CaughtCaptains.Single().Should().BeEquivalentTo(new { Person = Captain, Customer, Target, IsBound = false });
    }

    [Fact]
    public void Name_learnt_from_the_captain_can_be_passed_to_the_target()
    {
        var hunters = new FakeHunters();
        var captains = new CaughtCaptains(_book, _world, hunters, new HuntOnPlayer(_book, _world, hunters, new Random(1)));
        _hunts.OnCaptainBeaten(_hunts.StartNow(Customer, Target)!, true);

        captains.FindTip(Target).Should().BeNull();
        captains.NameCustomer(captains.Waiting!);
        captains.PassTip(captains.FindTip(Target)!);

        captains.FindTip(Target).Should().BeNull();
        _world.RelationWithPlayer(Target).Should().Be(10);
        _world.RememberedBy(Target).Should().Contain(Customer);
    }

    [Fact]
    public void Squad_beaten_by_others_goes_away()
    {
        _hunts.OnCaptainBeaten(_hunts.StartNow(Customer, Target)!, false);

        _squads.Dismissed.Should().Equal(Captain);
        _book.CaughtCaptains.Should().BeEmpty();
    }

    [Fact]
    public void Bribe_frees_the_target()
    {
        var hunt = _hunts.StartNow(Customer, Target)!;
        _hunts.OnTargetCaptured(Captain, Target);

        _hunts.BuyCaptainOff(hunt);

        _squads.Released.Should().Equal(Target);
        _world.PlayerGold.Should().Be(20000 - hunt.BuyOffPrice);
        _world.RelationWithPlayer(Target).Should().Be(10);
    }

    [Fact]
    public void Player_orders_a_lord_and_gets_a_prisoner()
    {
        var hunt = Order();
        _world.PlayerGold.Should().Be(20000 - hunt.Advance);
        _hunts.CanOrder.Should().BeFalse();
        PassDays(3);
        _hunts.OnTargetCaptured(Captain, Target);

        _hunts.DeliverToPlayer(hunt);

        _world.PlayerGold.Should().Be(20000 - hunt.Price);
        _squads.HandedOver.Should().Equal((Target, PlayerHunt.Player));
        _squads.Dismissed.Should().Equal(Captain);
        _world.RelationWithPlayer(Target).Should().Be(-10);
        _book.Grudges.Between(Target, PlayerHunt.Player, _world.Today).Should().ContainSingle();
        hunt.State.Should().Be(ManhuntState.Held);
    }

    [Fact]
    public void Prisoner_of_the_player_escapes_sooner_or_later()
    {
        var hunt = Order();
        PassDays(3);
        _hunts.OnTargetCaptured(Captain, Target);
        _hunts.DeliverToPlayer(hunt);

        PassDaysUntil(() => _world.Escaped.Count > 0, () => { }).Should().BeTrue();
        _hunts.OnTargetFree(Target);

        _hunts.All.Should().BeEmpty();
        _squads.Dismissed.Should().Equal(Captain);
    }

    [Fact]
    public void Prisoner_nobody_takes_is_released()
    {
        Order();
        PassDays(3);
        _hunts.OnTargetCaptured(Captain, Target);

        PassDays(10);

        _squads.Released.Should().Equal(Target);
        _hunts.All.Should().BeEmpty();
    }

    [Fact]
    public void Order_can_be_repeated_after_a_season()
    {
        _hunts.Recall(Order());

        _hunts.CanOrder.Should().BeFalse();
        PassDays(84);
        _hunts.CanOrder.Should().BeTrue();
    }

    [Fact]
    public void Hunt_ends_in_a_month()
    {
        _hunts.StartNow(Customer, Target);

        PassDays(30);

        _hunts.All.Should().BeEmpty();
        _squads.Dismissed.Should().Equal(Captain);
    }

    [Fact]
    public void Death_of_the_customer_frees_the_prisoner()
    {
        _hunts.StartNow(Customer, Target);
        _hunts.OnTargetCaptured(Captain, Target);

        _hunts.OnDied(Customer);

        _squads.Released.Should().Equal(Target);
        _hunts.All.Should().BeEmpty();
    }

    [Fact]
    public void Hunts_survive_saving()
    {
        var hunt = _hunts.StartNow(Customer, Target)!;
        _hunts.OnTargetCaptured(Captain, Target);
        _book.CaughtCaptains.Add(new CaughtCaptain("other", Customer, Target, 5));
        _book.Tips.Add(new Tip(Customer, Target));

        var read = EventBook.Read(_book.Write());

        read.Manhunts.Single().Should().BeEquivalentTo(hunt);
        read.CaughtCaptains.Should().BeEquivalentTo(_book.CaughtCaptains);
        read.Tips.Should().BeEquivalentTo(_book.Tips);
    }

    private Manhunt Order() => _hunts.PlaceOrder(Target, _hunts.PriceFor(Target));

    private void Offend() => _book.Grudges.Add(new Grudge(Customer, Target, GrudgeCause.Captivity, "", Grudge.Heavy, _world.Today));

    private void PassDays(int days)
    {
        for (var day = 0; day < days; day++)
        {
            _world.Today++;
            _hunts.StartDay();
        }
    }

    private bool PassDaysUntil(Func<bool> isReached, Action prepare)
    {
        for (var day = 0; day < Year && !isReached(); day++)
        {
            prepare();
            PassDays(1);
        }

        return isReached();
    }
}
