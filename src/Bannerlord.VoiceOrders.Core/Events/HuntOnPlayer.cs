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
    private const double DailyChance = 0.1;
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
    }

    public void StartNow(string customer)
    {
        Begin(customer, ContractTerms.PriceFor(_world.PlayerClanTier, int.MaxValue)!.Value);
        Bounty!.IsRumourHeard = true;
        SendSquad(Bounty);
    }

    public void LearnCustomer()
    {
        if (Bounty is { } bounty)
        {
            bounty.IsCustomerKnown = true;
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
        if (!bounty.IsCaptainPersuadable)
        {
            return false;
        }

        bounty.IsCaptainPersuadable = false;
        if (_random.NextDouble() >= PersuasionChance)
        {
            return false;
        }

        LetCaptainGo(bounty, PickPause());
        return true;
    }

    public void OnCaptainBeaten()
    {
        if (Bounty is { State: BountyState.Chasing } bounty)
        {
            Enter(bounty, BountyState.CaptainBeaten);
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

    public void SpareCaptain()
    {
        var bounty = Demand(BountyState.CaptainBeaten);
        bounty.Friend = _world.NameOf(bounty.Captain!);
        LetCaptainGo(bounty, PickPause());
    }

    public void KillCaptain()
    {
        var bounty = Demand(BountyState.CaptainBeaten);
        var captain = bounty.Captain!;
        bounty.Captain = null;
        Pause(bounty, PickPause());
        _hunters.Kill(captain);
    }

    public void AgreeOnDeath()
    {
        var bounty = Demand(BountyState.CaptainBeaten);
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
        bounty.IsCaptainPersuadable = true;
        Enter(bounty, BountyState.Chasing);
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
        _book.Bounty = null;
        _book.LastBountyEnd = _world.Today;
        _world.Tell(news);
        if (captain is not null)
        {
            _hunters.Dismiss(captain);
        }
    }

    private int PickPause() => _random.Next(LeastPause, GreatestPause + 1);

    private bool IsRecentlyBeaten() => _book.PlayerBeatenOn is { } day && _world.Today - day < DaysAfterDefeat;

    private Bounty Demand(BountyState state) =>
        Bounty is { } bounty && bounty.State == state ? bounty : throw new InvalidOperationException($"The hunt is not {state}.");
}
