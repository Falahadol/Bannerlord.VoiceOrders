using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Bannerlord.VoiceOrders;

internal static class CommonerFactsReader
{
    private const int GoodsListed = 3;
    private const int SkillsListed = 3;
    private const float UsualPrice = 1;

    public static LordFacts Read(Hero commoner)
    {
        var facts = LordFactsReader.Read(commoner);
        facts.Trade = commoner.IsPlayerCompanion ? "спутник собеседника, служишь в его клане" : OccupationName.Of(commoner.Occupation);
        facts.Skills = commoner.IsWanderer ? ReadBestSkills(commoner) : new List<string>();
        facts.Workshops = commoner.OwnedWorkshops.Select(workshop => LordFactsReader.Text(workshop.Name)).ToList();
        facts.Alleys = commoner.OwnedAlleys.Select(alley => LordFactsReader.Text(alley.Name)).ToList();
        facts.GovernorOf = LordFactsReader.TextOrNull(commoner.GovernorOf?.Name);
        facts.SupporterOf = LordFactsReader.TextOrNull(commoner.SupporterOf?.Name);
        facts.Trouble = LordFactsReader.TextOrNull(commoner.Issue?.Title);
        AddSurroundings(facts, commoner.CurrentSettlement, commoner.MapFaction);
        return facts;
    }

    public static LordFacts Read(IAgent agent, MobileParty? party)
    {
        var character = (CharacterObject)agent.Character;
        var settlement = party is null ? Settlement.CurrentSettlement : party.CurrentSettlement;
        var facts = new LordFacts
        {
            Name = LordFactsReader.Text(character.Name),
            IsFemale = character.IsFemale,
            Age = (int)agent.Age,
            Culture = LordFactsReader.Text(character.Culture?.Name),
            Trade = party is { IsCaravan: true } ? "ведёшь торговый караван" : OccupationName.Of(character.Occupation),
            Party = LordFactsReader.TextOrNull(party?.Name),
            CaravanOwner = party is { IsCaravan: true } ? LordFactsReader.TextOrNull(party.Owner?.Name) : null,
            Date = LordFactsReader.ReadDate(CampaignTime.Now),
            InSettlement = LordFactsReader.TextOrNull(settlement?.Name),
            HeadingTo = LordFactsReader.TextOrNull(party?.TargetSettlement?.Name),
            BesiegedBy = LordFactsReader.TextOrNull(settlement?.SiegeEvent?.BesiegerCamp?.LeaderParty?.Name),
            Player = LordFactsReader.ReadPlayer(null)
        };
        AddSurroundings(facts, settlement, party?.MapFaction ?? settlement?.MapFaction);
        return facts;
    }

    public static LordState ReadState(MobileParty? party)
    {
        var state = LordFactsReader.ReadPlayerState(party is null ? Settlement.CurrentSettlement?.MapFaction : party.MapFaction);
        state.Troops = LordFactsReader.CountOwnTroops(party);
        return state;
    }

    private static List<string> ReadBestSkills(Hero hero) =>
        Skills.All
            .Where(skill => hero.GetSkillValue(skill) > 0)
            .OrderByDescending(hero.GetSkillValue)
            .Take(SkillsListed)
            .Select(skill => LordFactsReader.Text(skill.Name))
            .ToList();

    private static void AddSurroundings(LordFacts facts, Settlement? settlement, IFaction? side)
    {
        facts.News = LordFactsReader.ReadNews((told, _) => FindCircle(told, settlement, side));
        if (settlement is null)
        {
            return;
        }

        facts.LocalRealm = LordFactsReader.TextOrNull(settlement.MapFaction?.Name);
        facts.LocalLord = LordFactsReader.TextOrNull(settlement.OwnerClan?.Leader?.Name);
        facts.LocalNotables = settlement.Notables
            .Select(notable => (Name: LordFactsReader.Text(notable.Name), Trade: OccupationName.Of(notable.Occupation)))
            .Where(notable => notable.Name != facts.Name)
            .Select(notable => notable.Trade is null ? notable.Name : $"{notable.Name} ({notable.Trade})")
            .ToList();
        facts.IsHungerHere = settlement.IsStarving;
        if (settlement.Village is { } village)
        {
            facts.VillageProduce = LordFactsReader.TextOrNull(village.VillageType?.PrimaryProduction?.Name);
            facts.IsVillageLooted = village.VillageState == Village.VillageStates.Looted;
        }

        if (settlement.Town is { } town)
        {
            var prices = ItemCategories.All
                .Where(category => category.IsTradeGood)
                .Select(category => (Name: LordFactsReader.Text(category.GetName()), Price: town.MarketData.GetPriceFactor(category)))
                .OrderBy(goods => goods.Price)
                .ToList();
            facts.CheapGoods = prices.Where(goods => goods.Price < UsualPrice).Take(GoodsListed).Select(goods => goods.Name).ToList();
            facts.ExpensiveGoods = prices.Where(goods => goods.Price > UsualPrice).Reverse().Take(GoodsListed).Select(goods => goods.Name).ToList();
        }
    }

    private static NewsCircle? FindCircle(IEncyclopediaLog told, Settlement? settlement, IFaction? side)
    {
        if (settlement is not null && told.IsVisibleInEncyclopediaPageOf(settlement))
        {
            return NewsCircle.Clan;
        }

        return side is Kingdom realm && told.IsVisibleInEncyclopediaPageOf(realm) ? NewsCircle.Realm : null;
    }
}
