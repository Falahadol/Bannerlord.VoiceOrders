using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Events;

public sealed class CaughtCaptains
{
    private readonly EventBook _book;
    private readonly IEventWorld _world;
    private readonly IHunters _hunters;
    private readonly HuntOnPlayer _hunt;

    public CaughtCaptains(EventBook book, IEventWorld world, IHunters hunters, HuntOnPlayer hunt)
    {
        _book = book;
        _world = world;
        _hunters = hunters;
        _hunt = hunt;
    }

    public CaughtCaptain? Waiting => _book.CaughtCaptains.FirstOrDefault(captain => !captain.IsBound);

    public CaughtCaptain? Find(string person) => _book.CaughtCaptains.FirstOrDefault(captain => captain.Person == person);

    public Tip? FindTip(string target) => _book.Tips.FirstOrDefault(tip => tip.Target == target);

    public void NameCustomer(CaughtCaptain captain)
    {
        if (captain.IsSentAfterPlayer)
        {
            if (_hunt.IsCustomer(captain.Customer))
            {
                _hunt.LearnCustomer();
            }
        }
        else if (FindTip(captain.Target) is null)
        {
            _book.Tips.Add(new Tip(captain.Customer, captain.Target));
        }
    }

    public void PassTip(Tip tip)
    {
        _book.Tips.Remove(tip);
        _book.Grudges.Add(new Grudge(tip.Target, tip.Customer, GrudgeCause.SentHunter, "", Grudge.Heavy, _world.Today));
        _world.ChangeRelationBetween(tip.Target, tip.Customer, -5);
        _world.ChangeRelation(tip.Target, 5);
        _world.Remember(tip.Target, $"игрок узнал и сказал тебе, кто нанимал охотников за тобой: {_world.NameOf(tip.Customer)}");
    }

    public bool CanPretendDeath(CaughtCaptain captain) => captain.IsSentAfterPlayer && _hunt.IsCustomer(captain.Customer);

    public void PretendDeath(CaughtCaptain captain)
    {
        LetGo(captain);
        _hunt.PretendDeath();
    }

    public void Spare(CaughtCaptain captain)
    {
        if (_hunt.IsCustomer(captain.Customer) && captain.IsSentAfterPlayer)
        {
            _hunt.MakeFriend(_world.NameOf(captain.Person));
        }

        LetGo(captain);
    }

    public void Bind(CaughtCaptain captain)
    {
        captain.IsBound = true;
        _hunters.Bind(captain.Person);
    }

    public void Kill(CaughtCaptain captain)
    {
        _book.CaughtCaptains.Remove(captain);
        _hunters.Kill(captain.Person);
    }

    public void OnFree(string person)
    {
        if (Find(person) is { } captain)
        {
            LetGo(captain);
        }
    }

    public void OnDied(string person)
    {
        _book.CaughtCaptains.RemoveAll(captain => captain.Person == person);
        _book.Tips.RemoveAll(tip => tip.Customer == person || tip.Target == person);
    }

    private void LetGo(CaughtCaptain captain)
    {
        _book.CaughtCaptains.Remove(captain);
        _hunters.Dismiss(captain.Person);
    }
}
