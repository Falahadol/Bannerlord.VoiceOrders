using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class HuntOnPlayerTests
{
    private const string Customer = "customer";
    private const string Captain = "captain1";
    private const int Price = 5000;
    private const int Year = 365;

    private readonly FakeEventWorld _world = new();
    private readonly FakeHunters _hunters = new();
    private readonly EventBook _book = new();
    private readonly PlayerHunt _playerHunt;
    private readonly HuntOnPlayer _hunt;
    private readonly CaughtCaptains _captains;

    public HuntOnPlayerTests()
    {
        _playerHunt = new PlayerHunt(_book, _world, new Random(1));
        _hunt = new HuntOnPlayer(_book, _world, _hunters, new Random(1));
        _captains = new CaughtCaptains(_book, _world, _hunters, _hunt);
        _world.Gold[PlayerHunt.Player] = 20000;
    }

    [Fact]
    public void Hater_with_a_heavy_grudge_puts_a_price_on_the_player()
    {
        Offend(-40);

        PassDaysUntil(() => _hunt.Bounty is not null);

        _hunt.Bounty!.Customer.Should().Be(Customer);
        _hunt.Bounty.Price.Should().Be(Price);
        _hunt.Bounty.IsCustomerKnown.Should().BeFalse();
        _world.RememberedBy(Customer).Should().Contain("награду за голову игрока");
    }

    [Theory]
    [InlineData(-39, true, true, false)]
    [InlineData(-90, false, true, false)]
    [InlineData(-90, true, false, false)]
    [InlineData(-90, true, true, true)]
    public void Nobody_hunts_the_player_without_a_reason_or_a_chance(int relation, bool canOrder, bool isReachable, bool isPoor)
    {
        _hunters.CanBeOrdered = canOrder;
        _hunters.IsPlayerReachable = isReachable;
        _world.Gold[Customer] = isPoor ? 2000 : 60000;

        for (var day = 0; day < Year; day++)
        {
            _book.Grudges.Forget(Customer);
            Offend(relation);
            PassDay();
        }

        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Bad_relation_alone_is_not_enough()
    {
        _world.Relations[Customer] = -100;

        PassDays(Year);

        _hunt.Bounty.Should().BeNull("a bounty needs a heavy grudge");
    }

    [Fact]
    public void Rumour_comes_before_the_hunters()
    {
        Offend(-60);
        PassDaysUntil(() => _hunt.Bounty is not null);

        PassDaysUntil(() => _hunt.Bounty!.IsRumourHeard);
        _hunters.Sent.Should().BeEmpty();

        PassDaysUntil(() => _hunters.Sent.Count > 0);
        (_world.Today - _hunt.Bounty!.StartedOn).Should().BeGreaterOrEqualTo(5);
    }

    [Fact]
    public void Every_next_squad_is_stronger_and_there_are_three_at_most()
    {
        Offend(-60);
        _hunt.StartNow(Customer);

        PassDaysUntil(() => _hunt.Bounty is null);

        _hunters.Sent.Count.Should().BeInRange(2, 3);
        _hunters.Sent.Should().BeInAscendingOrder();
        _hunters.Sent.First().Should().Be(0.8);
        _hunters.Sent.Last().Should().BeLessOrEqualTo(1.3);
    }

    [Fact]
    public void Hunt_ends_in_two_months_and_does_not_come_back_soon()
    {
        Offend(-60);
        _hunt.StartNow(Customer);
        var started = _world.Today;

        PassDaysUntil(() => _hunt.Bounty is null);
        (_world.Today - started).Should().Be(60);
        _hunters.Dismissed.Should().Contain(Captain);

        for (var day = 0; day < 83; day++)
        {
            Offend(-60);
            PassDay();
        }

        _hunt.Bounty.Should().BeNull("the player rests for a season");
    }

    [Fact]
    public void Captain_can_be_bought_off()
    {
        _hunt.StartNow(Customer);

        _hunt.BuyCaptainOff();

        _world.PlayerGold.Should().Be(20000 - Price * 6 / 5);
        _hunters.Dismissed.Should().Equal(Captain);
        _hunt.Bounty!.State.Should().Be(BountyState.Quiet);
        PassDays(29);
        _hunters.Sent.Should().HaveCount(1);
    }

    [Fact]
    public void Captain_can_be_persuaded_only_once()
    {
        _hunt.StartNow(Customer);
        var results = Enumerable.Range(0, 20).Select(_ => _hunt.Bounty!.State == BountyState.Chasing && _hunt.PersuadeCaptain()).ToList();

        results.Skip(1).Should().OnlyContain(isPersuaded => !isPersuaded);
        _hunt.Bounty!.IsHunterPersuadable.Should().BeFalse();
    }

    [Fact]
    public void Spared_captain_warns_about_the_next_squad()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCaptainBeaten();
        _captains.Spare(_captains.Waiting!);

        PassDaysUntil(() => _hunters.Sent.Count == 2);

        _world.News.Last().Should().StartWith($"{Captain} возвращает долг");
        _world.Marked.Should().Contain("captain2");
    }

    [Fact]
    public void Bound_captain_names_the_customer_and_stays_a_prisoner()
    {
        _hunt.StartNow(Customer);
        _hunt.Bounty!.IsCustomerKnown.Should().BeFalse("a free captain keeps silent");
        _hunt.OnCaptainBeaten();
        var captain = _captains.Waiting!;

        _captains.Bind(captain);
        _captains.NameCustomer(captain);

        _hunters.Bound.Should().Equal(Captain);
        _hunters.Dismissed.Should().BeEmpty();
        _hunt.Bounty!.IsCustomerKnown.Should().BeTrue();
        _captains.Waiting.Should().BeNull();
        _captains.Find(Captain).Should().BeSameAs(captain);
    }

    [Fact]
    public void Escaped_captain_is_forgotten()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCaptainBeaten();
        _captains.Bind(_captains.Waiting!);

        _captains.OnFree(Captain);

        _captains.Find(Captain).Should().BeNull();
        _hunters.Dismissed.Should().Equal(Captain);
    }

    [Fact]
    public void Lord_catches_up_and_takes_his_reward()
    {
        StartRide();

        _hunt.OnPlayerCaptured("rider").Should().BeFalse();

        _world.PlayerGold.Should().Be(20000 - Price / 2);
        _world.GoldOf("rider").Should().Be(Price / 2 + Price);
        _hunters.Riding.Should().BeEmpty();
        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Lord_gives_up_after_four_days()
    {
        StartRide();
        _hunters.Rider = null;

        PassDays(4);

        _hunters.Riding.Should().BeEmpty();
        _hunt.Bounty!.State.Should().Be(BountyState.Quiet);
    }

    [Fact]
    public void Lord_leaves_the_player_who_joined_a_kingdom()
    {
        StartRide();
        _hunters.IsPlayerFree = false;

        PassDay();

        _hunters.Riding.Should().BeEmpty();
    }

    [Fact]
    public void Lord_can_be_paid_or_beaten()
    {
        StartRide();
        _hunt.BuyRiderOff();
        _world.PlayerGold.Should().Be(20000 - Price);
        _hunt.Bounty!.Rider.Should().BeNull();

        _hunt.SendRiderNow();
        _hunt.OnRiderBeaten();

        _hunters.Riding.Should().BeEmpty();
        _hunters.Dismissed.Should().NotContain("rider", "a real lord never vanishes");
    }

    [Fact]
    public void Killed_captain_does_not_end_the_hunt()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCaptainBeaten();

        _captains.Kill(_captains.Waiting!);

        _hunters.Killed.Should().Equal(Captain);
        _hunt.Bounty!.State.Should().Be(BountyState.Quiet);
    }

    [Fact]
    public void Feigned_death_ends_the_hunt_until_the_truth_comes_out()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCaptainBeaten();
        _captains.PretendDeath(_captains.Waiting!);

        _hunt.Bounty.Should().BeNull();
        _playerHunt.IsDeceivedByPlayer(Customer).Should().BeTrue();

        PassDays(31);
        _playerHunt.IsDeceivedByPlayer(Customer).Should().BeFalse();
        _world.RememberedBy(Customer).Should().Contain("игрок жив");
    }

    [Fact]
    public void Truth_comes_out_at_once_when_the_customer_meets_the_player()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCaptainBeaten();
        _captains.PretendDeath(_captains.Waiting!);

        _playerHunt.OnMetAlive(Customer);

        _playerHunt.IsDeceivedByPlayer(Customer).Should().BeFalse();
        _world.RelationWithPlayer(Customer).Should().Be(-5);
    }

    [Fact]
    public void Captured_player_can_pay_the_customer()
    {
        Capture();

        _hunt.PayForPeace();

        _world.PlayerGold.Should().Be(20000 - Price);
        _world.RelationWithPlayer(Customer).Should().Be(-40);
        _hunt.Bounty.Should().BeNull();
        _book.Grudges.Between(Customer, PlayerHunt.Player, _world.Today).Should().BeEmpty();
    }

    [Fact]
    public void Poor_player_pays_no_more_than_there_is()
    {
        _world.Gold[PlayerHunt.Player] = 700;
        Capture();

        _hunt.PayForPeace();

        _world.PlayerGold.Should().Be(0);
    }

    [Fact]
    public void Proud_player_loses_the_purse_and_the_hunt_is_over()
    {
        Capture();

        _hunt.Endure().Should().Be(Price / 2);

        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Escape_on_the_way_does_not_end_the_hunt()
    {
        Capture();

        _hunt.OnPlayerFree();

        _hunt.Bounty!.State.Should().Be(BountyState.Quiet);
        _hunters.Dismissed.Should().Equal(Captain);
    }

    [Fact]
    public void Release_after_the_talk_changes_nothing()
    {
        Capture();
        _hunt.Endure();
        var news = _world.News.Count;

        _hunt.OnPlayerFree();

        _world.News.Should().HaveCount(news);
    }

    [Fact]
    public void Beaten_customer_takes_the_price_back()
    {
        _hunt.StartNow(Customer);
        _hunt.OnCustomerBeaten();
        _hunt.Bounty.Should().NotBeNull("the player does not know the customer yet");

        _hunt.LearnCustomer();
        _hunt.OnCustomerBeaten();
        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Customer_who_wins_himself_takes_the_money_and_calms_down()
    {
        Offend(-60);
        _hunt.StartNow(Customer);
        _hunt.LearnCustomer();

        _hunt.OnPlayerCaptured(Customer).Should().BeFalse();

        _world.PlayerGold.Should().Be(20000 - Price);
        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Stranger_who_captures_the_player_has_nothing_to_do_with_the_hunt()
    {
        _hunt.StartNow(Customer);

        _hunt.OnPlayerCaptured("stranger").Should().BeFalse();

        _hunt.Bounty!.State.Should().Be(BountyState.Chasing);
    }

    [Fact]
    public void Hunt_ends_when_the_customer_dies_or_becomes_an_ally()
    {
        _hunt.StartNow(Customer);
        _hunt.OnDied(Customer);
        _hunt.Bounty.Should().BeNull();

        _hunt.StartNow(Customer);
        _hunters.IsEnemy = false;
        PassDay();
        _hunt.Bounty.Should().BeNull();
    }

    [Fact]
    public void Hunt_survives_saving()
    {
        _hunt.StartNow(Customer);
        _hunt.LearnCustomer();
        _book.Leaving.Add("old");

        var book = EventBook.Read(_book.Write());

        book.Bounty.Should().BeEquivalentTo(_hunt.Bounty);
        book.Leaving.Should().Equal("old");
    }

    private void Offend(int relation)
    {
        _world.Relations[Customer] = relation;
        _book.Grudges.Add(new Grudge(Customer, PlayerHunt.Player, GrudgeCause.Captivity, "", Grudge.Heavy, _world.Today));
    }

    private void Capture()
    {
        Offend(-60);
        _hunt.StartNow(Customer);
        _hunt.OnPlayerCaptured(Captain).Should().BeTrue();
    }

    private void StartRide()
    {
        _hunters.Rider = "rider";
        _hunt.StartNow(Customer);
        _hunt.BuyCaptainOff();
        _world.Gold[PlayerHunt.Player] = 20000;
        _hunt.SendRiderNow().Should().Be("rider");
        _hunters.Riding.Should().Equal("rider");
    }

    private void PassDay()
    {
        _world.Today++;
        _playerHunt.StartDay();
        _hunt.StartDay();
    }

    private void PassDays(int days)
    {
        for (var day = 0; day < days; day++)
        {
            PassDay();
        }
    }

    private void PassDaysUntil(Func<bool> isDone)
    {
        for (var day = 0; day < Year && !isDone(); day++)
        {
            PassDay();
        }

        isDone().Should().BeTrue();
    }
}
