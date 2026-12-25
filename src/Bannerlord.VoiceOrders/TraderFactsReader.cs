using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Bannerlord.VoiceOrders;

internal static class TraderFactsReader
{
    private const int GoodsListed = 3;
    private const float UsualPrice = 1;

    public static LordFacts Read(Hero merchant)
    {
        var facts = LordFactsReader.Read(merchant);
        facts.Trade = "торговец";
        facts.Workshops = merchant.OwnedWorkshops.Select(workshop => LordFactsReader.Text(workshop.Name)).ToList();
        AddSurroundings(facts, merchant.CurrentSettlement, merchant.MapFaction);
        return facts;
    }

    public static LordFacts Read(CharacterObject trader, MobileParty? caravan)
    {
        var settlement = caravan is null ? Settlement.CurrentSettlement : caravan.CurrentSettlement;
        var facts = new LordFacts
        {
            Name = LordFactsReader.Text(trader.Name),
            IsFemale = trader.IsFemale,
            Culture = LordFactsReader.Text(trader.Culture?.Name),
            Trade = ConversationPartner.TradeOf(trader),
            CaravanOwner = LordFactsReader.TextOrNull(caravan?.Owner?.Name),
            Date = LordFactsReader.ReadDate(CampaignTime.Now),
            InSettlement = LordFactsReader.TextOrNull(settlement?.Name),
            HeadingTo = LordFactsReader.TextOrNull(caravan?.TargetSettlement?.Name),
            BesiegedBy = LordFactsReader.TextOrNull(settlement?.SiegeEvent?.BesiegerCamp?.LeaderParty?.Name),
            Player = LordFactsReader.ReadPlayer(null)
        };
        AddSurroundings(facts, settlement, caravan?.MapFaction ?? settlement?.MapFaction);
        return facts;
    }

    public static LordState ReadState(MobileParty? caravan)
    {
        var state = LordFactsReader.ReadPlayerState(caravan is null ? Settlement.CurrentSettlement?.MapFaction : caravan.MapFaction);
        state.Troops = caravan?.MemberRoster.TotalManCount ?? 0;
        return state;
    }

    private static void AddSurroundings(LordFacts facts, Settlement? settlement, IFaction? side)
    {
        facts.LocalRealm = LordFactsReader.TextOrNull(settlement?.MapFaction?.Name);
        facts.News = LordFactsReader.ReadNews((told, _) => FindCircle(told, settlement, side));
        if (settlement?.Town is { } town)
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
