using System;
using System.IO;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PlayerHuntTests
{
    private const string Customer = "customer";
    private const string Target = "target";
    private const int Price = 5000;

    private readonly FakeEventWorld _world = new();
    private readonly EventBook _book = new();
    private readonly PlayerHunt _hunt;

    public PlayerHuntTests() => _hunt = new PlayerHunt(_book, _world, new Random(1));

    [Fact]
    public void Lord_offers_work_only_when_the_offender_is_unbearable()
    {
        Offend(2);
        FindOffer().Should().BeNull("one serious offence is not enough");

        Offend(2);
        FindOffer()!.Price.Should().Be(Price);
    }

    [Fact]
    public void Offence_is_forgotten_in_time()
    {
        Offend(Grudge.Heavy);
        _world.Today += 85;

        FindOffer().Should().BeNull();
    }

    [Theory]
    [InlineData(2, 60000, 5000)]
    [InlineData(2, 9000, 3000)]
    [InlineData(0, 60000, 1000)]
    [InlineData(6, 60000, 20000)]
    [InlineData(2, 2900, null)]
    public void Price_depends_on_the_clan_and_the_purse(int tier, int gold, int? price) => ContractTerms.PriceFor(tier, gold).Should().Be(price);

    [Fact]
    public void Price_can_be_raised_twice_at_most()
    {
        var offer = new Offer(Customer, Target, Price, 0);

        offer.Haggle(1, new Random(1)).Should().BeTrue();
        offer.Haggle(1, new Random(1)).Should().BeTrue();
        offer.Price.Should().Be(6500);
        offer.CanHaggle.Should().BeFalse();
    }

    [Fact]
    public void Refused_raise_ends_the_haggling()
    {
        var offer = new Offer(Customer, Target, Price, 0);

        offer.Haggle(0, new Random(1)).Should().BeFalse();
        offer.Price.Should().Be(Price);
        offer.CanHaggle.Should().BeFalse();
    }

    [Fact]
    public void Haggling_is_not_started_anew_by_asking_again()
    {
        Offend(Grudge.Heavy);
        FindOffer()!.Haggle(0, new Random(1));

        FindOffer()!.CanHaggle.Should().BeFalse();
    }

    [Fact]
    public void Whole_price_is_paid_for_the_living_target()
    {
        Take(withAdvance: true);
        _world.PlayerGold.Should().Be(1000 + Price / 4);

        _hunt.OnTargetCaptured();
        _hunt.Deliver(isAtWar: false).Should().Be(Price - Price / 4);

        _world.PlayerGold.Should().Be(1000 + Price);
        _world.Relations[Customer].Should().Be(15);
        _world.Relations[Target].Should().Be(-10, "the player only did the job");
        _hunt.Contract.Should().BeNull();
        _book.Grudges.Between(Target, Customer, _world.Today).Should().ContainSingle(grudge => grudge.Strength == Grudge.Heavy, "the customer is to blame");
        _book.Grudges.All.Should().NotContain(grudge => grudge.Offender == PlayerHunt.Player);
    }

    [Fact]
    public void Delivered_target_is_free_in_ten_days()
    {
        Take();
        _hunt.OnTargetCaptured();
        _hunt.Deliver(isAtWar: false);

        PassDays(9);
        _world.Freed.Should().BeEmpty();
        PassDays(1);
        _world.Freed.Should().Equal(Target);
    }

    [Fact]
    public void Prisoner_of_war_stays_where_the_game_keeps_him()
    {
        Take();
        _hunt.OnTargetCaptured();
        _hunt.Deliver(isAtWar: true);

        PassDays(20);
        _world.Freed.Should().BeEmpty();
    }

    [Fact]
    public void Beaten_target_is_worth_a_half()
    {
        Take();
        _hunt.OnTargetBeaten();

        _hunt.TakeHalf().Should().Be(Price / 2);
        _world.Relations[Target].Should().Be(-5);
        _world.Relations[Customer].Should().Be(8);
    }

    [Fact]
    public void Resentment_for_the_defeat_and_the_captivity_is_not_summed()
    {
        Take();
        _hunt.OnPlayerBeaten();
        _hunt.OnTargetCaptured();
        _hunt.OnTargetBeaten();

        _world.Relations[Target].Should().Be(-10);
        _hunt.Contract!.State.Should().Be(ContractState.Captured, "the battle ends after the capture");
    }

    [Fact]
    public void Escaped_prisoner_is_worth_a_half()
    {
        Take();
        _hunt.OnTargetCaptured();
        _hunt.OnTargetEscaped();

        _hunt.TakeHalf().Should().Be(Price / 2);
    }

    [Fact]
    public void Escaped_prisoner_may_be_caught_again_for_the_whole_price()
    {
        Take();
        _hunt.OnTargetCaptured();
        _hunt.OnTargetEscaped();
        _hunt.Resume();
        _hunt.OnTargetCaptured();

        _hunt.Deliver(isAtWar: false).Should().Be(Price);
    }

    [Fact]
    public void Escape_becomes_likelier_every_day()
    {
        const int hunts = 4000;
        var random = new Random(7);
        var escaped = new int[8];
        for (var hunt = 0; hunt < hunts; hunt++)
        {
            for (var night = 0; night < 7; night++)
            {
                if (random.NextDouble() < 0.05 || random.NextDouble() < ContractTerms.ExtraEscapeChance(night))
                {
                    escaped[night + 1]++;
                    break;
                }
            }
        }

        (escaped.Take(4).Sum() / (double)hunts).Should().BeInRange(0.2, 0.3, "about a quarter runs away in three days");
        (escaped.Sum() / (double)hunts).Should().BeInRange(0.65, 0.8, "about three quarters run away in a week");
    }

    [Fact]
    public void Long_captivity_ends_in_an_escape()
    {
        Take();
        _hunt.OnTargetCaptured();
        PassDays(1);
        _world.Escaped.Should().BeEmpty("the first night adds nothing to the chance of the game");

        PassDays(25);
        _world.Escaped.Should().Contain(Target);
    }

    [Fact]
    public void Accidental_death_in_the_battle_is_worth_a_half_and_nobody_blames_the_player()
    {
        Take();
        _hunt.OnTargetDied(isByPlayer: true);

        _hunt.TakeHalf().Should().Be(Price / 2);
        _world.Relations.Should().NotContainKey(Target);
        _book.Grudges.All.Should().NotContain(grudge => grudge.Offender == PlayerHunt.Player);
    }

    [Fact]
    public void Target_who_died_elsewhere_closes_the_contract()
    {
        Take();
        _hunt.OnTargetDied(isByPlayer: false);

        _hunt.Contract.Should().BeNull();
        _world.Relations.Should().NotContainKey(Customer);
    }

    [Fact]
    public void Fake_death_is_paid_for_and_revealed_within_a_month()
    {
        Take();
        _hunt.AgreeOnFakeDeath();
        _hunt.TakeHalf().Should().Be(Price / 2);
        _world.Relations[Customer].Should().Be(3);

        PassDays(30);
        _world.Relations[Customer].Should().Be(-12);
        _world.RememberedBy(Customer).Should().Contain("обманул");
    }

    [Fact]
    public void Money_from_both_sides_is_revealed_too()
    {
        Take(withAdvance: true);
        _hunt.SellOut();
        _world.PlayerGold.Should().Be(1000 + Price / 4 + Price);
        _hunt.Contract.Should().BeNull();

        PassDays(30);
        _world.Relations[Customer].Should().Be(-15);
    }

    [Fact]
    public void Captive_offers_twice_as_much()
    {
        Take();
        _hunt.PriceOfFreedom().Should().Be(Price);
        _hunt.OnTargetCaptured();
        _hunt.PriceOfFreedom().Should().Be(Price * 2);
    }

    [Fact]
    public void Warned_target_is_grateful()
    {
        Take();
        _hunt.Warn();

        _world.Relations[Target].Should().Be(15);
        _hunt.Contract.Should().BeNull();
        _book.Grudges.Between(Target, Customer, _world.Today).Should().NotBeEmpty();
    }

    [Fact]
    public void Reconciliation_ends_the_enmity()
    {
        Take();
        _hunt.Reconcile();

        _hunt.ReportPeace().Should().Be(Price / 4);
        _world.Relations[Target].Should().Be(10);
        _book.Grudges.All.Should().BeEmpty();
    }

    [Fact]
    public void Refusal_returns_the_advance()
    {
        Take(withAdvance: true);
        _hunt.Refuse();

        _world.PlayerGold.Should().Be(1000);
        _world.Relations[Customer].Should().Be(-5);
    }

    [Theory]
    [InlineData(false, -5)]
    [InlineData(true, -10)]
    public void Forgotten_contract_is_a_broken_word(bool withAdvance, int relation)
    {
        Take(withAdvance);
        PassDays(30);
        _hunt.Contract.Should().NotBeNull();
        PassDays(1);

        _hunt.Contract.Should().BeNull();
        _world.Relations[Customer].Should().Be(relation);
    }

    [Fact]
    public void There_is_time_to_report_after_the_job_is_done()
    {
        Take();
        PassDays(29);
        _hunt.OnTargetBeaten();
        PassDays(5);

        _hunt.TakeHalf().Should().Be(Price / 2);
    }

    [Fact]
    public void Next_contract_comes_in_a_month_and_from_another_lord()
    {
        Take();
        _hunt.OnTargetBeaten();
        _hunt.TakeHalf();
        _book.Grudges.Add(new Grudge("other", Target, GrudgeCause.Raid, "", Grudge.Heavy, _world.Today));
        _world.Gold["other"] = 60000;
        Offend(Grudge.Heavy);

        FindOffer("other").Should().BeNull();
        PassDays(30);
        FindOffer("other").Should().NotBeNull();
        FindOffer().Should().BeNull("the same lord waits for a year");
    }

    [Fact]
    public void Target_is_shown_on_the_map_for_a_day()
    {
        Take();
        _hunt.ShowTarget();
        _hunt.ShowTarget();
        _world.Marked.Should().Equal(Target);

        PassDays(1);
        _world.Marked.Should().BeEmpty();
    }

    [Fact]
    public void Book_survives_the_save_and_is_not_mixed_with_another_one()
    {
        Take(withAdvance: true);
        _hunt.ShowTarget();
        _hunt.OnTargetCaptured();
        var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var files = new EventBookFolder(folder, _ => { });
            files.StartSaving(_book, _world.Today);
            files.FinishSaving(true, "save 1");

            var loaded = files.Load("save 1", _world.Today);
            loaded.Write().Should().Be(_book.Write());
            loaded.Contract!.State.Should().Be(ContractState.Captured);
            files.Load("save 1", _world.Today + 1).Contract.Should().BeNull("this is another save under the same name");
            files.Load("save 2", _world.Today).Contract.Should().BeNull();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private void Offend(int strength) => _book.Grudges.Add(new Grudge(Customer, Target, GrudgeCause.Raid, "", strength, _world.Today));

    private Offer? FindOffer(string customer = Customer) => _hunt.FindOffer(customer, _ => true);

    private void Take(bool withAdvance = false)
    {
        Offend(Grudge.Heavy);
        var offer = FindOffer()!;
        if (withAdvance)
        {
            _hunt.AskAdvance(offer).Should().BeTrue();
        }

        _hunt.Take(offer);
    }

    private void PassDays(int days)
    {
        for (var day = 0; day < days; day++)
        {
            _world.Today++;
            _hunt.StartDay();
        }
    }
}
