using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordFacts
{
    public string Name { get; set; } = "";

    public bool IsFemale { get; set; }

    public int Age { get; set; }

    public string Culture { get; set; } = "";

    public string? Clan { get; set; }

    public bool IsClanLeader { get; set; }

    public string? Realm { get; set; }

    public string? RealmLeader { get; set; }

    public bool IsRealmLeader { get; set; }

    public IReadOnlyDictionary<PersonalityTrait, int> Personality { get; set; } = new Dictionary<PersonalityTrait, int>();

    public IReadOnlyList<string> ClanLands { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> Family { get; set; } = Array.Empty<string>();

    public string Date { get; set; } = "";

    public string? InSettlement { get; set; }

    public string? NearSettlement { get; set; }

    public string? HeadingTo { get; set; }

    public string? BesiegedBy { get; set; }

    public string? Besieging { get; set; }

    public EnemyTroop? EnemyNearby { get; set; }

    public IReadOnlyList<NewsItem> News { get; set; } = Array.Empty<NewsItem>();

    public PlayerFacts Player { get; set; } = new();
}
