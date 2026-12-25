namespace Bannerlord.VoiceOrders.Core.Events;

public interface IEventWorld
{
    double Today { get; }

    int PlayerGold { get; }

    int PlayerClanTier { get; }

    int GoldOf(string person);

    int RelationWithPlayer(string person);

    int ClanTierOf(string person);

    string NameOf(string person);

    bool IsFemale(string person);

    void ChangeRelation(string person, int amount);

    void Pay(string from, int amount);

    void TakeFromPlayer(string? to, int amount);

    void Transfer(string from, string? to, int amount);

    void ChangeRelationBetween(string person, string other, int amount);

    void Mention(string news);

    void Remember(string person, string what);

    void Tell(string news);

    void LetEscape(string person);

    void Free(string person, string holder);

    void Mark(string person);

    void Unmark(string person);
}
