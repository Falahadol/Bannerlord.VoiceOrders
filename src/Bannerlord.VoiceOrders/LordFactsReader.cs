using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace Bannerlord.VoiceOrders;

internal static class LordFactsReader
{
    private const float NewsLifetimeInDays = 7;
    private const int SkillsListed = 3;

    public static LordFacts Read(Hero lord)
    {
        var clan = lord.Clan;
        var realm = clan?.Kingdom;
        return new LordFacts
        {
            Name = Text(lord.Name),
            IsFemale = lord.IsFemale,
            Age = (int)lord.Age,
            Culture = Text(lord.Culture?.Name),
            Clan = TextOrNull(clan?.Name),
            IsClanLeader = clan?.Leader == lord,
            Realm = TextOrNull(realm?.Name),
            RealmLeader = TextOrNull(realm?.Leader?.Name),
            IsRealmLeader = realm is not null && realm.Leader == lord,
            Personality = ReadPersonality(lord),
            ClanLands = clan?.Fiefs.Select(fief => Text(fief.Name)).ToList() ?? new List<string>(),
            Manner = ReadManner(lord),
            View = ReadView(lord),
            Story = TextOrNull(lord.EncyclopediaText),
            Skills = ReadBestSkills(lord),
            Family = FamilyTree.Of(lord).Select(relative => ReadRelative(lord, relative.Kinship, relative.Hero)).ToList(),
            Date = ReadDate(CampaignTime.Now),
            InSettlement = TextOrNull(lord.CurrentSettlement?.Name),
            NearSettlement = TextOrNull(lord.LastKnownClosestSettlement?.Name),
            HeadingTo = lord.IsPrisoner ? null : TextOrNull(lord.PartyBelongedTo?.TargetSettlement?.Name),
            BesiegedBy = TextOrNull(lord.CurrentSettlement?.SiegeEvent?.BesiegerCamp?.LeaderParty?.Name),
            Besieging = TextOrNull(lord.PartyBelongedTo?.BesiegedSettlement?.Name),
            EnemyNearby = FindEnemyNearby(lord),
            News = ReadNewsOf(lord),
            Trouble = Events.HuntCampaign.Current?.DescribeTrouble(lord),
            Knowledge = Events.HuntCampaign.Current?.DescribeKnowledge(lord) ?? Array.Empty<string>(),
            Player = ReadPlayer(lord.HasMet)
        };
    }

    public static PlayerFacts ReadPlayer(bool? hasMetLord) => new()
    {
        Name = Text(Hero.MainHero.Name),
        Clan = Text(Clan.PlayerClan.Name),
        ClanTier = Clan.PlayerClan.Tier,
        HasMetLord = hasMetLord
    };

    public static LordState ReadState(Hero lord)
    {
        var state = ReadPlayerState(lord.MapFaction);
        state.Troops = lord.IsPrisoner ? 0 : CountOwnTroops(lord.PartyBelongedTo);
        state.IsWounded = lord.IsWounded;
        state.IsPrisoner = lord.IsPrisoner;
        state.IsPrisonerOfPlayer = lord.IsPrisoner && lord.PartyBelongedToAsPrisoner == PartyBase.MainParty;
        state.Relation = (int)lord.GetRelationWithPlayer();
        return state;
    }

    public static int CountOwnTroops(MobileParty? party) => party is null || party == MobileParty.MainParty ? 0 : party.MemberRoster.TotalManCount;

    public static LordState ReadPlayerState(IFaction? side)
    {
        var player = Hero.MainHero;
        var realm = player.Clan.Kingdom;
        return new LordState
        {
            Enemies = ReadEnemies(side),
            PlayerRealm = TextOrNull(realm?.Name),
            IsPlayerRealmLeader = realm is not null && realm.Leader == player,
            IsPlayerMercenary = player.Clan.IsUnderMercenaryService,
            PlayerTroops = MobileParty.MainParty?.MemberRoster.TotalManCount ?? 0,
            IsAtWarWithPlayer = side?.IsAtWarWith(player.MapFaction) ?? false
        };
    }

    private static IReadOnlyDictionary<PersonalityTrait, int> ReadPersonality(Hero lord) => new Dictionary<PersonalityTrait, int>
    {
        [PersonalityTrait.Mercy] = lord.GetTraitLevel(DefaultTraits.Mercy),
        [PersonalityTrait.Valor] = lord.GetTraitLevel(DefaultTraits.Valor),
        [PersonalityTrait.Honor] = lord.GetTraitLevel(DefaultTraits.Honor),
        [PersonalityTrait.Generosity] = lord.GetTraitLevel(DefaultTraits.Generosity),
        [PersonalityTrait.Calculating] = lord.GetTraitLevel(DefaultTraits.Calculating)
    };

    private static SpeechManner? ReadManner(Hero lord)
    {
        var persona = lord.CharacterObject.GetPersona();
        return persona == DefaultTraits.PersonaCurt ? SpeechManner.Curt
            : persona == DefaultTraits.PersonaIronic ? SpeechManner.Ironic
            : persona == DefaultTraits.PersonaEarnest ? SpeechManner.Earnest
            : persona == DefaultTraits.PersonaSoftspoken ? SpeechManner.Softspoken
            : null;
    }

    private static PoliticalView? ReadView(Hero lord)
    {
        var views = new[]
        {
            (View: PoliticalView.Egalitarian, Level: lord.GetTraitLevel(DefaultTraits.Egalitarian)),
            (View: PoliticalView.Oligarchic, Level: lord.GetTraitLevel(DefaultTraits.Oligarchic)),
            (View: PoliticalView.Authoritarian, Level: lord.GetTraitLevel(DefaultTraits.Authoritarian))
        };
        var strongest = views.OrderByDescending(view => view.Level).First();
        return strongest.Level > 0 ? strongest.View : null;
    }

    private static List<string> ReadBestSkills(Hero hero) =>
        TaleWorlds.CampaignSystem.Extensions.Skills.All
            .Where(skill => hero.GetSkillValue(skill) > 0)
            .OrderByDescending(hero.GetSkillValue)
            .Take(SkillsListed)
            .Select(skill => Text(skill.Name))
            .ToList();

    private static Relative ReadRelative(Hero lord, string kinship, Hero relative) => new()
    {
        Kinship = kinship,
        Name = Text(relative.Name),
        Age = (int)relative.Age,
        IsFemale = relative.IsFemale,
        IsDead = relative.IsDead,
        IsPrisoner = relative.IsPrisoner,
        IsPlayer = relative == Hero.MainHero,
        Spouse = relative.Spouse == lord ? null : TextOrNull(relative.Spouse?.Name),
        Clan = relative.Clan == lord.Clan ? null : TextOrNull(relative.Clan?.Name),
        Place = TextOrNull(relative.CurrentSettlement?.Name)
    };

    private static IReadOnlyList<string> ReadEnemies(IFaction? side) =>
        side?.FactionsAtWarWith
            .Where(enemy => enemy.IsKingdomFaction || enemy == Hero.MainHero.MapFaction)
            .Select(enemy => Text(enemy.Name))
            .ToList()
        ?? new List<string>();

    private static EnemyTroop? FindEnemyNearby(Hero lord)
    {
        if (MobileParty.MainParty is not { } player || lord.MapFaction is not { } side)
        {
            return null;
        }

        var ownTroops = lord.PartyBelongedTo is { } own ? CountTroops(own) : 0;
        var enemies = new List<MobileParty>();
        var search = MobileParty.StartFindingLocatablesAroundPosition(player.GetPosition2D, player.SeeingRange);
        while (MobileParty.FindNextLocatable(ref search) is { } party)
        {
            if (party != player && party.IsVisible && party.IsLordParty && party.AttachedTo is null && side.IsAtWarWith(party.MapFaction))
            {
                enemies.Add(party);
            }
        }

        var strongest = enemies.OrderByDescending(CountTroops).FirstOrDefault();
        return strongest is not null && CountTroops(strongest) >= ownTroops
            ? new EnemyTroop(Text(strongest.Army?.Name ?? strongest.Name), CountTroops(strongest))
            : null;
    }

    private static int CountTroops(MobileParty party) =>
        party.Army is { } army && army.LeaderParty == party ? army.TotalManCount : party.MemberRoster.TotalManCount;

    private static IReadOnlyList<NewsItem> ReadNewsOf(Hero lord)
    {
        var family = FamilyTree.CloseOf(lord).Where(relative => relative.Hero.IsAlive).Select(relative => relative.Hero).Append(lord).ToList();
        return ReadNews((told, time) => IsHiddenByCaptivity(lord, time) ? null : FindCircle(told, lord, family));
    }

    public static IReadOnlyList<NewsItem> ReadNews(Func<IEncyclopediaLog, CampaignTime, NewsCircle?> findCircle)
    {
        var news = new List<NewsItem>();
        var log = Campaign.Current.LogEntryHistory.GameActionLogs;
        for (var index = log.Count - 1; index >= 0 && log[index].GameTime.ElapsedDaysUntilNow <= NewsLifetimeInDays; index--)
        {
            var entry = log[index];
            if (entry is IEncyclopediaLog told && findCircle(told, entry.GameTime) is { } circle)
            {
                news.Add(new NewsItem(Text(told.GetEncyclopediaText()), (int)entry.GameTime.ElapsedDaysUntilNow, circle));
            }
        }

        return news;
    }

    private static bool IsHiddenByCaptivity(Hero lord, CampaignTime time) => lord.IsPrisoner && time > lord.CaptivityStartTime;

    private static NewsCircle? FindCircle(IEncyclopediaLog told, Hero lord, IEnumerable<Hero> family)
    {
        if (family.Any(told.IsVisibleInEncyclopediaPageOf))
        {
            return NewsCircle.Family;
        }

        if (lord.Clan is { } clan && told.IsVisibleInEncyclopediaPageOf(clan))
        {
            return NewsCircle.Clan;
        }

        return lord.Clan?.Kingdom is { } realm && told.IsVisibleInEncyclopediaPageOf(realm) ? NewsCircle.Realm : null;
    }

    public static string ReadDate(CampaignTime now)
    {
        var season = now.GetSeasonOfYear switch
        {
            CampaignTime.Seasons.Spring => "весна",
            CampaignTime.Seasons.Summer => "лето",
            CampaignTime.Seasons.Autumn => "осень",
            CampaignTime.Seasons.Winter => "зима",
            var unknown => throw new ArgumentOutOfRangeException(nameof(now), unknown, "unknown season")
        };
        return $"{season}, {now.GetDayOfSeason + 1}-й день, {now.GetYear} год, {(now.IsNightTime ? "ночь" : "день")}";
    }

    public static string Text(TextObject? text) => PlainText.From(text?.ToString() ?? "");

    public static string? TextOrNull(TextObject? text) => text is null ? null : Text(text);
}
