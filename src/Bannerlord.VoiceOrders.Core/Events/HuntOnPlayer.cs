using System;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class HuntOnPlayer
{
    private const string Player = PlayerHunt.Player;
    private const int GreatestRelation = -40;
    private const int RestDays = 84;
    private const int DaysAfterDefeat = 10;
    private const int LongestDays = 60;
    private const int RumourDay = 2;
    private const int FirstSquadDay = 5;
    private const int MaxSquads = 3;
    private const int ChaseDays = 14;
    private const int LeastPause = 14;
    private const int GreatestPause = 20;
    private const int PauseAfterBribe = 30;
    private const int FirstRevealDay = 7;
    private const int LastRevealDay = 30;
    private const int RideDays = 4;
    private const int PauseAfterRide = 30;
    private const int CalmAfterRide = 3;
    private const double DailyChance = 0.1;
    private const double RiderChance = 0.15;
    private const double FirstStrength = 0.8;
    private const double Growth = 1.15;
    private const double GreatestStrength = 1.3;

    private readonly EventBook _book;
    private readonly IEventWorld _world;
    private readonly IHunters _hunters;
    private readonly Random _random;

    public HuntOnPlayer(EventBook book, IEventWorld world, IHunters hunters, Random random)
    {
        _book = book;
        _world = world;
        _hunters = hunters;
        _random = random;
    }

    public Bounty? Bounty => _book.Bounty;

    public double PersuasionChance => Math.Min(0.8, 0.15 + _hunters.PlayerCharm / 400.0);

    public bool IsCaptain(string person) => Bounty is { } bounty && bounty.Captain == person;

    public bool IsRider(string person) => Bounty is { } bounty && bounty.Rider == person;

    public bool IsCustomer(string person) => Bounty is { } bounty && bounty.Customer == person;

    public bool IsKnownCustomer(string person) => Bounty is { IsCustomerKnown: true } bounty && bounty.Customer == person;

    public void StartDay()
    {
        if (Bounty is not { } bounty)
        {
            LookForCustomer();
            return;
        }

        if (bounty.State == BountyState.PlayerCaptured)
        {
            return;
        }

        if (!_hunters.IsStillEnemy(bounty.Customer))
        {
            Close("Награды за вашу голову больше нет: теперь вы с заказчиком по одну сторону.");
            return;
        }

        if (_world.Today - bounty.StartedOn >= LongestDays)
        {
            Close("Награду за вашу голову сняли: заказчик устал платить.");
            return;
        }

        if (!bounty.IsRumourHeard && _world.Today - bounty.StartedOn >= RumourDay)
        {
            bounty.IsRumourHeard = true;
            _world.Tell($"Ходит слух: за вашу голову назначили цену, {bounty.Price} динаров. Знакомые лорды могут знать, кто платит.");
        }

        if (bounty.State == BountyState.Chasing && _world.Today - bounty.StateSince >= ChaseDays)
        {
            _world.Tell("Охотники за вашей головой потеряли след и повернули назад.");
            LetCaptainGo(bounty, PickPause());
        }
        else if (bounty.State == BountyState.Quiet && bounty.Squads < MaxSquads && _world.Today >= bounty.NextSquadOn && _hunters.IsPlayerReachable && !IsRecentlyBeaten())
        {
            SendSquad(bounty);
        }
        else if (bounty.State == BountyState.LordChasing && (_world.Today - bounty.StateSince >= RideDays || !_hunters.IsPlayerFree))
        {
            _world.Tell($"{_world.NameOf(bounty.Rider!)} больше не гонится за вами.");
            EndRide();
        }
        else if (IsRiderPossible(bounty) && _random.NextDouble() < RiderChance)
        {
            SendRider(bounty);
        }
    }

    public Bounty Calm()
    {
        var bounty = Bounty!;
        if (bounty.State == BountyState.Chasing)
        {
            LetCaptainGo(bounty, PickPause());
        }

        bounty.IsRumourHeard = true;
        return bounty;
    }

    public string? SendRiderNow()
    {
        if (Bounty is { State: BountyState.Quiet } bounty)
        {
            SendRider(bounty);
        }

        return Bounty?.Rider;
    }

    public void EndRide()
    {
        if (Bounty is not { Rider: { } rider } bounty)
        {
            return;
        }

        bounty.Rider = null;
        bounty.NextRiderOn = _world.Today + PauseAfterRide;
        bounty.NextSquadOn = Math.Max(bounty.NextSquadOn, _world.Today + CalmAfterRide);
        Enter(bounty, BountyState.Quiet);
        _hunters.StopRiding(rider);
    }

    public void BuyRiderOff()
    {
        var bounty = Demand(BountyState.LordChasing);
        _world.TakeFromPlayer(bounty.Rider, bounty.Price);
        _world.Remember(bounty.Rider!, $"игрок откупился от тебя: заплатил {bounty.Price}, и ты не стал везти его к заказчику");
        EndRide();
    }

    public bool ShameRider(double bonus)
    {
        var bounty = Demand(BountyState.LordChasing);
        if (!bounty.IsHunterPersuadable)
        {
            return false;
        }

        bounty.IsHunterPersuadable = false;
        if (_random.NextDouble() >= PersuasionChance + bonus)
        {
            return false;
        }

        _world.Remember(bounty.Rider!, "ты гнался за игроком ради награды, но он тебя пристыдил, и ты уехал");
        EndRide();
        return true;
    }

    public void OnRiderBeaten()
    {
        if (Bounty is { Rider: { } rider })
        {
            _world.Remember(rider, "ты погнался за игроком ради награды, а он тебя разбил");
            _world.Tell("Лорды услышат об этом бое. Месяц за вами никто из них не поедет.");
            EndRide();
        }
    }

    public void StartNow(string customer)
    {
        Begin(customer, ContractTerms.PriceFor(_world.PlayerClanTier, int.MaxValue)!.Value);
        Bounty!.IsRumourHeard = true;
        SendSquad(Bounty);
    }

    public void LearnCustomer()
    {
        if (Bounty is { IsCustomerKnown: false } bounty)
        {
            bounty.IsCustomerKnown = true;
            _world.Tell($"Теперь вы знаете, кто платит за вашу голову: {_world.NameOf(bounty.Customer)}.");
        }
    }

    public void BuyCaptainOff()
    {
        var bounty = Demand(BountyState.Chasing);
        _world.TakeFromPlayer(bounty.Captain!, bounty.BuyOffPrice);
        _world.Tell("Охотники уезжают. Заказчик потерял задаток и не скоро найдёт новых.");
        LetCaptainGo(bounty, PauseAfterBribe);
    }

    public bool PersuadeCaptain()
    {
        var bounty = Demand(BountyState.Chasing);
        if (!bounty.IsHunterPersuadable)
        {
            return false;
        }

        bounty.IsHunterPersuadable = false;
        if (_random.NextDouble() >= PersuasionChance)
        {
            return false;
        }

        LetCaptainGo(bounty, PickPause());
        return true;
    }

    public void OnCaptainBeaten()
    {
        if (Bounty is { State: BountyState.Chasing, Captain: { } captain } bounty)
        {
            _book.CaughtCaptains.Add(new CaughtCaptain(captain, bounty.Customer, Player, bounty.Price));
            bounty.Captain = null;
            Pause(bounty, PickPause());
        }
    }

    public void OnCaptainLost()
    {
        if (Bounty is { Captain: not null } bounty)
        {
            bounty.Captain = null;
            Pause(bounty, PickPause());
        }
    }

    public void MakeFriend(string name)
    {
        if (Bounty is { } bounty)
        {
            bounty.Friend = name;
        }
    }

    public void PretendDeath()
    {
        if (Bounty is not { } bounty)
        {
            return;
        }

        _book.Secrets.Add(new Secret(SecretKind.PlayerDeath, bounty.Customer, Player, _world.Today + _random.Next(FirstRevealDay, LastRevealDay + 1)));
        _world.Remember(bounty.Customer, "тебе принесли весть, что игрок мёртв, и ты заплатил за это. Пока ты в это веришь");
        Close("Для заказчика вы мертвы. Охота окончена, пока правда не вышла наружу.");
    }

    public bool OnPlayerCaptured(string captor)
    {
        _book.PlayerBeatenOn = _world.Today;
        if (Bounty is not { } bounty)
        {
            return false;
        }

        if (bounty.Captain == captor)
        {
            Enter(bounty, BountyState.PlayerCaptured);
            _world.Tell($"Вас везут к заказчику: {_world.NameOf(bounty.Customer)}.");
            return true;
        }

        if (bounty.Rider == captor)
        {
            OnPlayerBeatenByRider(bounty);
            return false;
        }

        if (IsKnownCustomer(captor))
        {
            OnPlayerBeatenByCustomer();
        }

        return false;
    }

    public void OnPlayerFree()
    {
        if (Bounty is { State: BountyState.PlayerCaptured } bounty)
        {
            _world.Tell("Вы на свободе. Награда за вашу голову остаётся.");
            LetCaptainGo(bounty, PickPause());
        }
    }

    public int PriceOfPeace() => Bounty is { } bounty ? Math.Min(bounty.Price, _world.PlayerGold) : 0;

    public bool CanPayInFull() => Bounty is { } bounty && _world.PlayerGold >= bounty.Price;

    public void PayForPeace()
    {
        if (Bounty is not { } bounty)
        {
            return;
        }

        var paid = PriceOfPeace();
        _world.TakeFromPlayer(bounty.Customer, paid);
        _world.Remember(bounty.Customer, $"игрок заплатил тебе за обиду {paid}, и вы помирились");
        MakePeace(bounty, 20);
    }

    public bool Apologize()
    {
        if (Bounty is not { IsApologyHeard: false } bounty)
        {
            return false;
        }

        bounty.IsApologyHeard = true;
        if (_random.NextDouble() >= PersuasionChance)
        {
            _world.Remember(bounty.Customer, "игрок просил прощения, но ты не поверил");
            return false;
        }

        _world.Remember(bounty.Customer, "игрок попросил прощения, и ты снял награду за его голову");
        MakePeace(bounty, 10);
        return true;
    }

    public int Endure()
    {
        var bounty = Demand(BountyState.PlayerCaptured);
        var taken = Math.Min(bounty.Price / 2, _world.PlayerGold);
        _world.TakeFromPlayer(bounty.Customer, taken);
        _world.Remember(bounty.Customer, "игрока привезли к тебе связанным, ты отомстил и больше ничего не требуешь");
        _book.Grudges.Settle(bounty.Customer, Player);
        Close("Заказчик отомстил. Охота окончена.");
        return taken;
    }

    public void OnCustomerBeaten()
    {
        if (Bounty is { IsCustomerKnown: true } bounty)
        {
            _world.Remember(bounty.Customer, "ты платил за голову игрока, но игрок сам пришёл и разбил тебя. Награду ты снял");
            Close("Заказчик разбит и снимает награду за вашу голову.");
        }
    }

    public void OnDied(string person)
    {
        if (IsCustomer(person))
        {
            Close("Тот, кто платил за вашу голову, умер. Охота окончена.");
        }
        else if (IsRider(person))
        {
            EndRide();
        }
        else if (IsCaptain(person))
        {
            OnCaptainLost();
        }
    }

    public void OnCustomerGone()
    {
        if (Bounty is not null)
        {
            Close("Заказчику теперь не до вас. Охотники вас отпускают.");
        }
    }

    private void LookForCustomer()
    {
        if ((_book.LastBountyEnd is { } last && _world.Today - last < RestDays) || IsRecentlyBeaten() || !_hunters.IsPlayerReachable)
        {
            return;
        }

        foreach (var customer in _book.Grudges.FindHaters(Player, _world.Today))
        {
            if (_world.RelationWithPlayer(customer) <= GreatestRelation
                && _hunters.CanOrder(customer)
                && ContractTerms.PriceFor(_world.PlayerClanTier, _world.GoldOf(customer)) is { } price
                && _random.NextDouble() < DailyChance)
            {
                Begin(customer, price);
                return;
            }
        }
    }

    private void Begin(string customer, int price)
    {
        _book.Bounty = new Bounty(customer, price, _world.Today) { NextSquadOn = _world.Today + FirstSquadDay };
        _world.Remember(customer, $"ты назначил награду за голову игрока: {price}");
    }

    private void SendSquad(Bounty bounty)
    {
        var strength = Math.Min(GreatestStrength, FirstStrength * Math.Pow(Growth, bounty.Squads));
        if (_hunters.Send(bounty.Customer, strength) is not { } captain)
        {
            return;
        }

        if (bounty.Friend is { } friend)
        {
            bounty.Friend = null;
            _world.Mark(captain);
            _book.Mark ??= new MapMark(captain, _world.Today + 2);
            _world.Tell($"{friend} возвращает долг и предупреждает: за вами едет новый отряд. Место отмечено на карте.");
        }
        else
        {
            _world.Tell($"Крестьяне видели чужой отряд. Люди спрашивали о вас, во главе {_world.NameOf(captain)}.");
        }

        bounty.Captain = captain;
        bounty.Squads++;
        bounty.IsHunterPersuadable = true;
        Enter(bounty, BountyState.Chasing);
    }

    private bool IsRiderPossible(Bounty bounty) =>
        bounty is { State: BountyState.Quiet, IsRumourHeard: true }
        && _world.Today - bounty.StartedOn >= FirstSquadDay
        && _world.Today >= bounty.NextRiderOn
        && _hunters is { IsPlayerFree: true, IsPlayerReachable: true }
        && !IsRecentlyBeaten();

    private void SendRider(Bounty bounty)
    {
        if (_hunters.FindRider(bounty.Customer) is not { } rider)
        {
            return;
        }

        bounty.Rider = rider;
        bounty.IsHunterPersuadable = true;
        Enter(bounty, BountyState.LordChasing);
        _hunters.Ride(rider);
        _world.Remember(rider, $"ты решил взять награду за голову игрока: {bounty.Price}");
        _world.Tell($"Ходит слух: {_world.NameOf(rider)} хочет получить награду за вашу голову и ищет вас.");
    }

    private void OnPlayerBeatenByRider(Bounty bounty)
    {
        var rider = bounty.Rider!;
        var taken = Math.Min(bounty.Price / 2, _world.PlayerGold);
        _world.TakeFromPlayer(rider, taken);
        _world.Transfer(bounty.Customer, rider, Math.Min(bounty.Price, _world.GoldOf(bounty.Customer)));
        _world.Remember(rider, $"ты победил игрока и получил награду: {bounty.Price}. С него ты взял {taken}");
        _world.Remember(bounty.Customer, $"игрока разбили за твои деньги. Победитель: {_world.NameOf(rider)}. Ты отомщён");
        _book.Grudges.Settle(bounty.Customer, Player);
        Close($"{_world.NameOf(rider)} забирает {taken} динаров и получает награду. Заказчик доволен, охота окончена.");
    }

    private void OnPlayerBeatenByCustomer()
    {
        var bounty = Bounty!;
        var taken = PriceOfPeace();
        _world.TakeFromPlayer(bounty.Customer, taken);
        _world.Remember(bounty.Customer, $"игрок напал на тебя за награду, но ты победил и забрал {taken}. Ты отомщён");
        _book.Grudges.Settle(bounty.Customer, Player);
        Close($"Заказчик забирает {taken} динаров и считает дело законченным. Охота окончена.");
    }

    private void MakePeace(Bounty bounty, int relation)
    {
        _world.ChangeRelation(bounty.Customer, relation);
        _book.Grudges.Settle(bounty.Customer, Player);
        Close("Вы помирились с заказчиком. Награды за вашу голову больше нет.");
    }

    private void LetCaptainGo(Bounty bounty, int pause)
    {
        var captain = bounty.Captain;
        bounty.Captain = null;
        Pause(bounty, pause);
        if (captain is not null)
        {
            _hunters.Dismiss(captain);
        }
    }

    private void Pause(Bounty bounty, int days)
    {
        bounty.NextSquadOn = _world.Today + days;
        Enter(bounty, BountyState.Quiet);
    }

    private void Enter(Bounty bounty, BountyState state)
    {
        bounty.State = state;
        bounty.StateSince = _world.Today;
    }

    private void Close(string news)
    {
        var captain = Bounty?.Captain;
        var rider = Bounty?.Rider;
        _book.Bounty = null;
        _book.LastBountyEnd = _world.Today;
        _world.Tell(news);
        if (captain is not null)
        {
            _hunters.Dismiss(captain);
        }

        if (rider is not null)
        {
            _hunters.StopRiding(rider);
        }
    }

    private int PickPause() => _random.Next(LeastPause, GreatestPause + 1);

    private bool IsRecentlyBeaten() => _book.PlayerBeatenOn is { } day && _world.Today - day < DaysAfterDefeat;

    private Bounty Demand(BountyState state) =>
        Bounty is { } bounty && bounty.State == state ? bounty : throw new InvalidOperationException($"The hunt is not {state}.");
}
