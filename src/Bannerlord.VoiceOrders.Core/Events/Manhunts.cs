using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class Manhunts
{
    private const string Player = PlayerHunt.Player;
    private const int GatherDays = 3;
    private const int LongestDays = 30;
    private const int RestDays = 14;
    private const int OrderRestDays = 84;
    private const int LongestRoad = 3;
    private const int LongestRoadToPlayer = 10;
    private const int CaptivityDays = 10;
    private const int DiscountPercent = 85;
    private const double DailyChance = 0.15;
    private const double LeakChance = 1 / 3.0;
    private const double Strength = 1.2;
    private const double StrengthAgainstWarned = 0.9;

    private readonly EventBook _book;
    private readonly IEventWorld _world;
    private readonly ISquads _squads;
    private readonly Random _random;

    public Manhunts(EventBook book, IEventWorld world, ISquads squads, Random random)
    {
        _book = book;
        _world = world;
        _squads = squads;
        _random = random;
    }

    public IReadOnlyList<Manhunt> All => _book.Manhunts;

    public Manhunt? Order => _book.Manhunts.FirstOrDefault(hunt => hunt.IsByPlayer && hunt.State != ManhuntState.Held);

    public bool CanOrder => Order is null && (_book.LastOrderDay is not { } last || _world.Today - last >= OrderRestDays);

    public Manhunt? FindByCaptain(string person) => _book.Manhunts.FirstOrDefault(hunt => hunt.Captain == person);

    public Manhunt? FindByTarget(string person) => _book.Manhunts.FirstOrDefault(hunt => hunt.Target == person);

    public bool IsCustomer(string person) => _book.Manhunts.Any(hunt => hunt.Customer == person);

    public void StartDay()
    {
        foreach (var hunt in _book.Manhunts.ToList())
        {
            Continue(hunt);
        }

        if (_book.Manhunts.All(hunt => hunt.IsByPlayer) && (_book.LastManhuntDay is not { } last || _world.Today - last >= RestDays) && _random.NextDouble() < DailyChance)
        {
            LookForCustomer();
        }
    }

    public Manhunt? StartNow(string customer, string target)
    {
        var hunt = Begin(customer, target, PriceFor(target));
        Send(hunt);
        return hunt.State == ManhuntState.Chasing ? hunt : null;
    }

    public int PriceFor(string target, bool isDiscounted = false)
    {
        var price = ContractTerms.PriceFor(_world.ClanTierOf(target), int.MaxValue)!.Value;
        return isDiscounted ? price * DiscountPercent / 100 : price;
    }

    public bool AskDiscount(double chance) => _random.NextDouble() < chance;

    public Manhunt PlaceOrder(string target, int price)
    {
        var hunt = Begin(Player, target, price);
        _book.LastOrderDay = _world.Today;
        _world.TakeFromPlayer(null, hunt.Advance);
        _world.Tell($"Люди наняты. Цель: {_world.NameOf(target)}. Половина заплачена, вторая после дела.");
        return hunt;
    }

    public void Recall(Manhunt hunt)
    {
        _world.Tell("Вы отзываете охотников. Задаток остаётся у них.");
        Close(hunt);
    }

    public void OnTargetCaptured(string captain, string target)
    {
        if (FindByCaptain(captain) is not { State: ManhuntState.Chasing } hunt || hunt.Target != target)
        {
            return;
        }

        Enter(hunt, ManhuntState.Carrying);
        if (hunt.IsByPlayer)
        {
            _world.Tell($"Ваши охотники схватили цель: {_world.NameOf(target)}. Пленника везут к вам.");
            return;
        }

        BlameForCapture(hunt);
        _world.Mention($"Охотники за головами схватили цель: {_world.NameOf(target)}.");
    }

    public void Deliver(Manhunt hunt)
    {
        var paid = Math.Min(hunt.Rest, _world.GoldOf(hunt.Customer));
        _world.Transfer(hunt.Customer, null, paid);
        _squads.HandOver(hunt.Target, hunt.Customer);
        _book.Captives.Add(new Captive(hunt.Target, hunt.Customer, _world.Today + CaptivityDays));
        _book.Grudges.Settle(hunt.Customer, hunt.Target);
        _world.Remember(hunt.Customer, $"охотники привезли тебе пленника: {_world.NameOf(hunt.Target)}. Обида отомщена");
        _world.Remember(hunt.Target, $"охотники схватили тебя и отвезли к заказчику. Заказчик: {_world.NameOf(hunt.Customer)}");
        _world.Mention($"{_world.NameOf(hunt.Target)} в руках заказчика: {_world.NameOf(hunt.Customer)}.");
        Close(hunt);
    }

    public bool CanPlayerPay(Manhunt hunt) => _world.PlayerGold >= hunt.Rest;

    public void DeliverToPlayer(Manhunt hunt)
    {
        _world.TakeFromPlayer(hunt.Captain, hunt.Rest);
        _squads.HandOver(hunt.Target, Player);
        BlameForCapture(hunt);
        var captain = hunt.Captain!;
        hunt.Captain = null;
        Enter(hunt, ManhuntState.Held);
        _squads.Dismiss(captain);
        _world.Tell($"Пленник у вас: {_world.NameOf(hunt.Target)}. С каждым днём сбежать легче.");
    }

    public void LetTargetGo(Manhunt hunt, bool isThanksToPlayer)
    {
        if (isThanksToPlayer)
        {
            Thank(hunt, 10, "игрок освободил тебя от охотников за головами");
        }

        var target = hunt.Target;
        Close(hunt);
        _squads.Release(target);
    }

    public void BuyCaptainOff(Manhunt hunt)
    {
        _world.TakeFromPlayer(hunt.Captain, hunt.BuyOffPrice);
        if (hunt.State == ManhuntState.Carrying)
        {
            LetTargetGo(hunt, true);
            return;
        }

        Thank(hunt, 10, "игрок заплатил охотникам за головами, чтобы они от тебя отстали");
        Close(hunt);
    }

    public void Warn(Manhunt hunt)
    {
        hunt.IsTargetWarned = true;
        Thank(hunt, 5, "игрок предупредил тебя, что за тобой едут охотники за головами");
    }

    public void OnCaptainBeaten(Manhunt hunt, bool isByPlayer)
    {
        if (hunt.IsByPlayer)
        {
            _world.Tell($"Ваших охотников разбили. Цель на свободе: {_world.NameOf(hunt.Target)}.");
        }
        else
        {
            _world.Remember(hunt.Customer, $"охотники, которым ты платишь, разбиты. Деньги пропали, а цель на свободе: {_world.NameOf(hunt.Target)}");
            _world.Mention($"Охотники за головами разбиты. Их цель на свободе: {_world.NameOf(hunt.Target)}.");
        }

        if (hunt.State == ManhuntState.Chasing && _random.NextDouble() < LeakChance)
        {
            BlameCustomer(hunt, 2, 5);
            _world.Mention($"{_world.NameOf(hunt.Target)} теперь знает, кто нанял охотников.");
        }

        if (isByPlayer && !hunt.IsByPlayer)
        {
            Thank(hunt, hunt.State == ManhuntState.Carrying ? 10 : 5, "игрок разбил охотников за головами, которых послали за тобой");
            _book.CaughtCaptains.Add(new CaughtCaptain(hunt.Captain!, hunt.Customer, hunt.Target, hunt.Price));
            hunt.Captain = null;
        }

        Close(hunt);
    }

    public void OnTargetFree(string target)
    {
        foreach (var hunt in _book.Manhunts.Where(hunt => hunt.Target == target && hunt.State is ManhuntState.Carrying or ManhuntState.Held).ToList())
        {
            if (hunt.State == ManhuntState.Carrying)
            {
                Announce(hunt, $"Пленник ушёл от охотников за головами: {_world.NameOf(target)}.");
            }

            Close(hunt);
        }
    }

    public void OnTargetGone(Manhunt hunt)
    {
        if (hunt.IsByPlayer)
        {
            _world.Tell($"Ваши охотники опоздали: {_world.NameOf(hunt.Target)} теперь не в поле. Задаток пропал.");
        }

        Close(hunt);
    }

    public void OnDied(string person)
    {
        foreach (var hunt in _book.Manhunts.Where(hunt => hunt.Target == person || hunt.Customer == person || hunt.Captain == person).ToList())
        {
            var isPrisonerLeft = hunt.State == ManhuntState.Carrying && hunt.Target != person;
            var target = hunt.Target;
            Close(hunt);
            if (isPrisonerLeft)
            {
                _squads.Release(target);
            }
        }
    }

    private void Continue(Manhunt hunt)
    {
        var days = _world.Today - hunt.StateSince;
        switch (hunt.State)
        {
            case ManhuntState.Held:
                Guard(hunt);
                break;
            case ManhuntState.Carrying when hunt.IsByPlayer && days >= LongestRoadToPlayer:
                _world.Tell("Охотники устали вас искать и отпустили пленника.");
                LetTargetGo(hunt, false);
                break;
            case ManhuntState.Carrying when !hunt.IsByPlayer && days >= LongestRoad:
                Deliver(hunt);
                break;
            case ManhuntState.Gathering or ManhuntState.Chasing when _world.Today - hunt.StartedOn >= LongestDays:
                if (hunt.IsByPlayer)
                {
                    _world.Tell($"Месяц прошёл, а цель не поймали: {_world.NameOf(hunt.Target)}. Охотники разошлись.");
                }

                Close(hunt);
                break;
            case ManhuntState.Gathering when !_squads.CanHunt(hunt.Customer, hunt.Target):
                OnTargetGone(hunt);
                break;
            case ManhuntState.Gathering when days >= GatherDays:
                Send(hunt);
                break;
        }
    }

    private void Guard(Manhunt hunt)
    {
        var chance = ContractTerms.ExtraEscapeChance(hunt.NightsHeld);
        hunt.NightsHeld++;
        if (_random.NextDouble() < chance)
        {
            _world.LetEscape(hunt.Target);
        }
    }

    private void LookForCustomer()
    {
        var pairs = _book.Grudges.FindUnbearable(_world.Today).Where(pair => IsPossible(pair.Holder, pair.Offender)).ToList();
        if (pairs.Count == 0)
        {
            return;
        }

        var (customer, target) = pairs[_random.Next(pairs.Count)];
        var price = ContractTerms.PriceFor(_world.ClanTierOf(target), _world.GoldOf(customer))!.Value;
        var hunt = Begin(customer, target, price);
        _book.LastManhuntDay = _world.Today;
        _book.Offers.RemoveAll(offer => offer.Customer == customer);
        _world.Transfer(customer, null, hunt.Advance);
        _world.Remember(customer, $"ты нанял людей, чтобы поймать обидчика: {_world.NameOf(target)}. Цена {price}");
        _world.Mention($"Ходит слух: кто-то платит {price} динаров за пленника. Цель: {_world.NameOf(target)}.");
    }

    private bool IsPossible(string customer, string target) =>
        customer != Player
        && target != Player
        && _book.Contract?.Customer != customer
        && _book.Contract?.Target != target
        && _book.Bounty?.Customer != customer
        && FindByTarget(target) is null
        && ContractTerms.PriceFor(_world.ClanTierOf(target), _world.GoldOf(customer)) is not null
        && _squads.CanHunt(customer, target);

    private Manhunt Begin(string customer, string target, int price)
    {
        var hunt = new Manhunt(customer, target, price, _world.Today);
        _book.Manhunts.Add(hunt);
        return hunt;
    }

    private void Send(Manhunt hunt)
    {
        if (_squads.SendAfter(hunt.Customer, hunt.Target, hunt.IsTargetWarned ? StrengthAgainstWarned : Strength) is { } captain)
        {
            hunt.Captain = captain;
            Enter(hunt, ManhuntState.Chasing);
        }
    }

    private void Enter(Manhunt hunt, ManhuntState state)
    {
        hunt.State = state;
        hunt.StateSince = _world.Today;
    }

    private void Thank(Manhunt hunt, int relation, string why)
    {
        if (!hunt.IsByPlayer)
        {
            _world.ChangeRelation(hunt.Target, relation);
            _world.Remember(hunt.Target, why);
        }
    }

    private void BlameForCapture(Manhunt hunt)
    {
        BlameCustomer(hunt, Grudge.Heavy, 10);
        if (hunt.IsByPlayer)
        {
            _world.Remember(hunt.Target, "игрок нанял охотников за головами, и они привезли тебя к нему пленником");
        }
    }

    private void BlameCustomer(Manhunt hunt, int strength, int relation)
    {
        _book.Grudges.Add(new Grudge(hunt.Target, hunt.Customer, GrudgeCause.SentHunter, "", strength, _world.Today));
        if (hunt.IsByPlayer)
        {
            _world.ChangeRelation(hunt.Target, -relation);
        }
        else if (relation > 0)
        {
            _world.ChangeRelationBetween(hunt.Target, hunt.Customer, -relation);
        }
    }

    private void Announce(Manhunt hunt, string news)
    {
        if (hunt.IsByPlayer)
        {
            _world.Tell(news);
        }
        else
        {
            _world.Mention(news);
        }
    }

    private void Close(Manhunt hunt)
    {
        if (_book.Manhunts.Remove(hunt) && hunt.Captain is { } captain)
        {
            _squads.Dismiss(captain);
        }
    }
}
