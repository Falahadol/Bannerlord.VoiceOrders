using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordFacts
{
    public string Name { get; set; } = "";

    public bool IsFemale { get; set; }

    public int? Age { get; set; }

    public string Culture { get; set; } = "";

    public string? Trade { get; set; }

    public IReadOnlyList<string> Workshops { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> Skills { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> Alleys { get; set; } = Array.Empty<string>();

    public string? GovernorOf { get; set; }

    public string? SupporterOf { get; set; }

    public string? Trouble { get; set; }

    public IReadOnlyList<string> Knowledge { get; set; } = Array.Empty<string>();

    public string? Party { get; set; }

    public string? CaravanOwner { get; set; }

    public string? LocalRealm { get; set; }

    public string? LocalLord { get; set; }

    public IReadOnlyList<string> LocalNotables { get; set; } = Array.Empty<string>();

    public string? VillageProduce { get; set; }

    public bool IsVillageLooted { get; set; }

    public bool IsHungerHere { get; set; }

    public IReadOnlyList<string> CheapGoods { get; set; } = Array.Empty<string>();

    public IReadOnlyList<string> ExpensiveGoods { get; set; } = Array.Empty<string>();

    public string? Clan { get; set; }

    public bool IsClanLeader { get; set; }

    public string? Realm { get; set; }

    public string? RealmLeader { get; set; }

    public bool IsRealmLeader { get; set; }

    public IReadOnlyDictionary<PersonalityTrait, int> Personality { get; set; } = new Dictionary<PersonalityTrait, int>();

    public SpeechManner? Manner { get; set; }

    public PoliticalView? View { get; set; }

    public string? Story { get; set; }

    public IReadOnlyList<string> ClanLands { get; set; } = Array.Empty<string>();

    public IReadOnlyList<Relative>? Family { get; set; }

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
