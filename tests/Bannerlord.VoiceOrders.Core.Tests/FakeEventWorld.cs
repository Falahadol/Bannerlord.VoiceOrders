using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Events;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeEventWorld : IEventWorld
{
    public Dictionary<string, int> Gold { get; } = new() { [PlayerHunt.Player] = 1000, ["customer"] = 60000, ["target"] = 60000 };

    public Dictionary<string, int> Relations { get; } = new();

    public List<(string Person, string What)> Memories { get; } = new();

    public List<string> News { get; } = new();

    public List<string> Escaped { get; } = new();

    public List<string> Freed { get; } = new();

    public List<string> Marked { get; } = new();

    public List<(string Person, string Other, int Amount)> Quarrels { get; } = new();

    public double Today { get; set; } = 100;

    public int PlayerGold => Gold[PlayerHunt.Player];

    public int PlayerClanTier => 2;

    public int GoldOf(string person) => Gold.TryGetValue(person, out var gold) ? gold : 0;

    public int RelationWithPlayer(string person) => Relations.TryGetValue(person, out var relation) ? relation : 0;

    public int ClanTierOf(string person) => 2;

    public string NameOf(string person) => person;

    public bool IsFemale(string person) => false;

    public void ChangeRelation(string person, int amount) => Relations[person] = RelationWithPlayer(person) + amount;

    public void Pay(string from, int amount) => Move(from, PlayerHunt.Player, amount);

    public void TakeFromPlayer(string? to, int amount) => Move(PlayerHunt.Player, to ?? "nobody", amount);

    public void Transfer(string from, string? to, int amount) => Move(from, to ?? "nobody", amount);

    public void ChangeRelationBetween(string person, string other, int amount) => Quarrels.Add((person, other, amount));

    public void Mention(string news) => News.Add(news);

    public void Remember(string person, string what) => Memories.Add((person, what));

    public void Tell(string news) => News.Add(news);

    public void LetEscape(string person) => Escaped.Add(person);

    public void Free(string person, string holder) => Freed.Add(person);

    public void Mark(string person) => Marked.Add(person);

    public void Unmark(string person) => Marked.Remove(person);

    public string RememberedBy(string person) => string.Join(" | ", Memories.Where(memory => memory.Person == person).Select(memory => memory.What));

    private void Move(string from, string to, int amount)
    {
        Gold[from] = GoldOf(from) - amount;
        Gold[to] = GoldOf(to) + amount;
    }
}
