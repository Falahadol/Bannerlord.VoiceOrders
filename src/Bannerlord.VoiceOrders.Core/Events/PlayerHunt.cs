using System;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class PlayerHunt
{
    public const string Player = "main_hero";

    private const int CaptureResentment = 10;
    private const int DefeatResentment = 5;
    private const int OfferDays = 7;
    private const int CaptivityDays = 10;
    private const int FirstRevealDay = 7;
    private const int LastRevealDay = 30;

    private readonly EventBook _book;
    private readonly IEventWorld _world;
    private readonly Random _random;

    public PlayerHunt(EventBook book, IEventWorld world, Random random)
    {
        _book = book;
        _world = world;
        _random = random;
    }

    public Contract? Contract => _book.Contract;

    public bool IsReadyForWork => Contract is null && (_book.LastContractDay is not { } last || _world.Today - last >= ContractTerms.RestDays);

    public bool IsHuntedByPlayer(string person) => Contract is { } contract && contract.Target == person;

    public bool IsCustomer(string person) => Contract is { } contract && contract.Customer == person;

    public Offer? FindOffer(string customer, Func<string, bool> isPossibleTarget)
    {
        var today = _world.Today;
        if (!IsReadyForWork || (_book.Customers.TryGetValue(customer, out var last) && today - last < ContractTerms.SameCustomerRestDays))
        {
            return null;
        }

        _book.Offers.RemoveAll(offer => today - offer.Day > OfferDays);
        if (_book.Offers.FirstOrDefault(offer => offer.Customer == customer && isPossibleTarget(offer.Target)) is { } known)
        {
            return known;
        }

        if (_book.Grudges.FindWorstOffender(customer, today, isPossibleTarget) is not { } target
            || ContractTerms.PriceFor(_world.ClanTierOf(target), _world.GoldOf(customer)) is not { } price)
        {
            return null;
        }

        var offer = new Offer(customer, target, price, today);
        _book.Offers.Add(offer);
        return offer;
    }

    public bool Haggle(Offer offer) => offer.Haggle(ContractTerms.HaggleChance(_world.RelationWithPlayer(offer.Customer), _world.PlayerClanTier), _random);

    public bool AskAdvance(Offer offer)
    {
        if (_world.RelationWithPlayer(offer.Customer) >= 0)
        {
            offer.AgreeOnAdvance();
        }

        return offer.HasAdvance;
    }

    public void Take(Offer offer)
    {
        _book.Offers.Clear();
        _book.Contract = new Contract(offer.Customer, offer.Target, offer.Price, offer.Advance, _world.Today);
        _book.LastContractDay = _world.Today;
        _book.Customers[offer.Customer] = _world.Today;
        if (offer.Advance > 0)
        {
            _world.Pay(offer.Customer, offer.Advance);
        }

        _world.Remember(offer.Customer, $"игрок взялся за твой заказ: {_world.NameOf(offer.Target)}, взять {Alive(offer.Target)}. Цена {offer.Price}, вперёд дано {offer.Advance}");
        _world.Tell($"Заказ принят: {_world.NameOf(offer.Target)}, взять {Alive(offer.Target)}. Цена {offer.Price}, срок 30 дней. Бой с этим человеком войны не начнёт.");
    }

    public void OnTargetBeaten()
    {
        if (Contract is not { State: ContractState.Searching or ContractState.Escaped } contract)
        {
            return;
        }

        contract.State = ContractState.Beaten;
        Resent(contract, DefeatResentment);
        _world.Remember(contract.Target, "игрок разбил твой отряд: ему за это платили");
    }

    public void OnPlayerBeaten()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        Resent(contract, DefeatResentment);
        _world.Remember(contract.Target, "игрок пришёл за тобой ради денег, а ты его разбил");
    }

    public void OnTargetCaptured()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        contract.State = ContractState.Captured;
        contract.NightsInCaptivity = 0;
        Resent(contract, CaptureResentment);
        _world.Remember(contract.Target, "игрок взял тебя в плен: ему за это платили");
        _world.Tell($"{_world.NameOf(contract.Target)} у вас. Теперь к заказчику: {_world.NameOf(contract.Customer)}. С каждым днём сбежать легче.");
    }

    public void OnTargetEscaped()
    {
        if (Contract is not { State: ContractState.Captured } contract)
        {
            return;
        }

        contract.State = ContractState.Escaped;
        _world.Tell($"{_world.NameOf(contract.Target)} на свободе. Можно взять половину платы или ловить снова.");
    }

    public void OnTargetReleasedByPlayer()
    {
        if (Contract is { State: ContractState.Captured } contract)
        {
            _world.ChangeRelation(contract.Target, 15);
            _world.Remember(contract.Target, "игрок отпустил тебя, хотя ему за тебя платили");
            Betray(contract, SecretKind.Warned);
        }
    }

    public void OnTargetDied(bool isByPlayer)
    {
        if (Contract is not { } contract)
        {
            return;
        }

        if (isByPlayer)
        {
            contract.State = ContractState.Dead;
            _world.Tell($"{_world.NameOf(contract.Target)} погибает. Заказчик ждал пленника, но половину заплатит.");
        }
        else if (!contract.IsWorkDone || contract.State == ContractState.Captured)
        {
            Close();
            _world.Tell($"{_world.NameOf(contract.Target)} погибает без вас. Заказ закрыт.");
        }
    }

    public void OnCustomerDied()
    {
        if (Contract is { } contract)
        {
            Close();
            _world.Tell($"Заказчик умер: {_world.NameOf(contract.Customer)}. Заказ закрыт.");
        }
    }

    public int Deliver(bool isAtWar)
    {
        var contract = Demand(ContractState.Captured);
        var paid = Settle(contract, contract.Price, 15);
        Blame(contract, Grudge.Heavy);
        if (!isAtWar)
        {
            _book.Captives.Add(new Captive(contract.Target, contract.Customer, _world.Today + CaptivityDays));
        }

        _world.Remember(contract.Customer, $"игрок привёз тебе {Alive(contract.Target)}, как и обещано: {_world.NameOf(contract.Target)}. Ты заплатил {paid}");
        _world.Remember(contract.Target, $"игрок отвёз тебя к заказчику. Заказчик: {_world.NameOf(contract.Customer)}");
        return paid;
    }

    public int TakeHalf()
    {
        var contract = Demand(ContractState.Beaten, ContractState.Escaped, ContractState.Dead, ContractState.FakeDeath);
        var paid = Settle(contract, contract.Price / 2, contract.State == ContractState.Beaten ? 8 : 3);
        if (contract.State == ContractState.FakeDeath)
        {
            _book.Secrets.Add(new Secret(SecretKind.FakeDeath, contract.Customer, contract.Target, PickRevealDay()));
            _world.Remember(contract.Customer, $"игрок сказал, что убил по твоему заказу: {_world.NameOf(contract.Target)}. Ты поверил и заплатил {paid}");
            return paid;
        }

        if (contract.State != ContractState.Dead && contract.IsCustomerNamed)
        {
            Blame(contract, 2);
        }

        _world.Remember(contract.Customer, $"{DescribeHalf(contract)} Ты заплатил {paid}");
        return paid;
    }

    public void ShowTarget()
    {
        if (Contract is { } contract)
        {
            Unmark();
            _book.Mark = new MapMark(contract.Target, _world.Today + 1);
            _world.Mark(contract.Target);
        }
    }

    public void Resume() => Demand(ContractState.Escaped).State = ContractState.Searching;

    public int ReportPeace()
    {
        var contract = Demand(ContractState.Reconciled);
        var paid = Settle(contract, contract.Price / 4, 5);
        _world.Remember(contract.Customer, $"игрок помирил вас: {_world.NameOf(contract.Target)} больше тебе не враг");
        return paid;
    }

    public void Refuse()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        var canReturn = _world.PlayerGold >= contract.Advance;
        if (canReturn && contract.Advance > 0)
        {
            _world.TakeFromPlayer(contract.Customer, contract.Advance);
        }

        _world.ChangeRelation(contract.Customer, canReturn ? -5 : -10);
        _world.Remember(contract.Customer, canReturn ? "игрок отказался от твоего заказа и ничего тебе не должен" : "игрок отказался от твоего заказа, а задаток не вернул");
        Close();
    }

    public void NameCustomer()
    {
        if (Contract is { IsCustomerNamed: false } contract)
        {
            contract.IsCustomerNamed = true;
            Blame(contract, 2);
            _world.Remember(contract.Target, $"игрок назвал того, кто заплатил за тебя: {_world.NameOf(contract.Customer)}");
        }
    }

    public void Warn()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        NameCustomer();
        _world.ChangeRelation(contract.Target, 15);
        _world.Remember(contract.Target, "игрок предупредил тебя о заказе и не тронул");
        Betray(contract, SecretKind.Warned);
    }

    public int PriceOfFreedom() =>
        Contract is { } contract ? Math.Min(contract.State == ContractState.Captured ? contract.Price * 2 : contract.Price, _world.GoldOf(contract.Target) / 2) : 0;

    public void SellOut()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        var paid = PriceOfFreedom();
        _world.Pay(contract.Target, paid);
        _world.Remember(contract.Target, $"игрок взял с тебя {paid} и оставил в покое");
        Betray(contract, SecretKind.SoldOut);
    }

    public void AgreeOnFakeDeath()
    {
        if (Contract is { } contract)
        {
            contract.State = ContractState.FakeDeath;
            _world.Remember(contract.Target, "вы с игроком сговорились: он скажет заказчику, что ты мёртв");
        }
    }

    public void Reconcile()
    {
        if (Contract is not { } contract)
        {
            return;
        }

        contract.State = ContractState.Reconciled;
        contract.IsCustomerNamed = true;
        _book.Grudges.Settle(contract.Customer, contract.Target);
        _book.Grudges.Settle(contract.Target, contract.Customer);
        _world.ChangeRelation(contract.Target, 10);
        _world.Remember(contract.Target, $"игрок мирит вас: {_world.NameOf(contract.Customer)} и ты. Ты согласен");
    }

    public void StartDay()
    {
        if (Contract is { State: ContractState.Captured } captured)
        {
            GuardCaptive(captured);
        }

        if (Contract is { } contract && contract.IsOverOn(_world.Today))
        {
            _world.ChangeRelation(contract.Customer, contract.Advance > 0 ? -10 : -5);
            _world.Remember(contract.Customer, contract.Advance > 0 ? "игрок взял задаток, а твой заказ не выполнил" : "игрок взялся за твой заказ и не выполнил");
            _world.Tell($"Срок заказа вышел: {_world.NameOf(contract.Target)}.");
            Close();
        }

        if (_book.Mark is { } mark && mark.Until <= _world.Today)
        {
            Unmark();
        }

        foreach (var secret in _book.Secrets.Where(secret => secret.Day <= _world.Today).ToList())
        {
            _book.Secrets.Remove(secret);
            Reveal(secret);
        }

        foreach (var captive in _book.Captives.Where(captive => captive.FreeOn <= _world.Today).ToList())
        {
            _book.Captives.Remove(captive);
            _world.Free(captive.Person, captive.Holder);
        }
    }

    public void Forget(string person)
    {
        _book.Grudges.Forget(person);
        _book.Offers.RemoveAll(offer => offer.Customer == person || offer.Target == person);
        _book.Secrets.RemoveAll(secret => secret.Customer == person);
        _book.Captives.RemoveAll(captive => captive.Person == person || captive.Holder == person);
    }

    private string Alive(string person) => _world.IsFemale(person) ? "живой" : "живым";

    private void GuardCaptive(Contract contract)
    {
        var chance = ContractTerms.ExtraEscapeChance(contract.NightsInCaptivity);
        contract.NightsInCaptivity++;
        if (_random.NextDouble() < chance)
        {
            _world.LetEscape(contract.Target);
            return;
        }

        if (contract.NightsInCaptivity is 2 or 4)
        {
            _world.Tell(contract.NightsInCaptivity == 2
                ? $"Стража говорит: {_world.NameOf(contract.Target)} всё косится на лошадей."
                : $"Ночью кто-то перетёр верёвку. {_world.NameOf(contract.Target)} сбежит, если не поспешить.");
        }
    }

    private void Reveal(Secret secret)
    {
        if (secret.Kind == SecretKind.PlayerDeath)
        {
            RevealThatPlayerIsAlive(secret.Customer);
            return;
        }

        var target = _world.NameOf(secret.Target);
        var what = secret.Kind switch
        {
            SecretKind.FakeDeath => $"игрок обманул тебя: {target} жив и здоров, а ты заплатил",
            SecretKind.SoldOut => $"игрок взял деньги с обеих сторон: и с тебя, и у цели. Цель: {target}",
            _ => $"игрок не стал выполнять твой заказ и предупредил цель: {target}"
        };
        _world.ChangeRelation(secret.Customer, secret.Kind == SecretKind.Warned ? -10 : -15);
        _world.Remember(secret.Customer, what);
        _book.Grudges.Add(new Grudge(secret.Customer, Player, GrudgeCause.Betrayal, target, 1, _world.Today));
        _world.Tell($"{_world.NameOf(secret.Customer)} узнаёт правду о вашем уговоре. Цель была: {target}.");
    }

    public bool IsDeceivedByPlayer(string customer) => _book.Secrets.Any(secret => secret.Kind == SecretKind.PlayerDeath && secret.Customer == customer);

    public void OnMetAlive(string customer)
    {
        if (_book.Secrets.RemoveAll(secret => secret.Kind == SecretKind.PlayerDeath && secret.Customer == customer) > 0)
        {
            RevealThatPlayerIsAlive(customer);
        }
    }

    private void RevealThatPlayerIsAlive(string customer)
    {
        _world.ChangeRelation(customer, -5);
        _world.Remember(customer, "игрок жив: тебя обманули, а ты заплатил за его смерть");
        _book.Grudges.Add(new Grudge(customer, Player, GrudgeCause.Betrayal, "", 1, _world.Today));
        _world.Tell($"{_world.NameOf(customer)} узнаёт, что вы живы. Над этой историей смеются во всех тавернах.");
    }

    private string DescribeHalf(Contract contract)
    {
        var target = _world.NameOf(contract.Target);
        return contract.State switch
        {
            ContractState.Beaten => $"игрок разбил по твоему заказу отряд, но пленника не привёз. Цель: {target}.",
            ContractState.Escaped => $"игрок почти довёз пленника, но тот сбежал. Цель: {target}.",
            _ => $"цель твоего заказа погибла в бою с игроком. Цель: {target}."
        };
    }

    private Contract Demand(params ContractState[] states) =>
        Contract is { } contract && states.Contains(contract.State) ? contract : throw new InvalidOperationException($"The contract is not {string.Join(" or ", states)}.");

    private int Settle(Contract contract, int whole, int relation)
    {
        var paid = Math.Min(Math.Max(0, whole - contract.Advance), _world.GoldOf(contract.Customer));
        if (paid > 0)
        {
            _world.Pay(contract.Customer, paid);
        }

        _world.ChangeRelation(contract.Customer, relation);
        _book.Grudges.Settle(contract.Customer, contract.Target);
        Close();
        return paid;
    }

    private void Resent(Contract contract, int resentment)
    {
        if (resentment > contract.Resentment)
        {
            _world.ChangeRelation(contract.Target, contract.Resentment - resentment);
            contract.Resentment = resentment;
        }
    }

    private void Blame(Contract contract, int strength) =>
        _book.Grudges.Add(new Grudge(contract.Target, contract.Customer, GrudgeCause.SentHunter, "", strength, _world.Today));

    private void Betray(Contract contract, SecretKind kind)
    {
        _book.Secrets.Add(new Secret(kind, contract.Customer, contract.Target, PickRevealDay()));
        Close();
    }

    private double PickRevealDay() => _world.Today + _random.Next(FirstRevealDay, LastRevealDay + 1);

    private void Close()
    {
        Unmark();
        _book.Contract = null;
    }

    private void Unmark()
    {
        if (_book.Mark is { } mark)
        {
            _book.Mark = null;
            _world.Unmark(mark.Person);
        }
    }
}
