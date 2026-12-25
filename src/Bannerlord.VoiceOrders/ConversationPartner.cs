using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Bannerlord.VoiceOrders;

internal static class ConversationPartner
{
    private static readonly Dictionary<Occupation, string> ShopTrades = new()
    {
        [Occupation.GoodsTrader] = "торговец товарами",
        [Occupation.Weaponsmith] = "оружейник",
        [Occupation.Armorer] = "бронник",
        [Occupation.HorseTrader] = "торговец лошадьми"
    };

    public static object? Current => (object?)Hero.OneToOneConversationHero ?? (Trader is null ? null : Campaign.Current.ConversationManager.OneToOneConversationAgent);

    public static bool CanTalkFreely => Hero.OneToOneConversationHero is { } hero ? hero.IsLord || hero.IsMerchant : Trader is not null;

    public static CharacterObject? Trader =>
        CharacterObject.OneToOneConversationCharacter is { IsHero: false } character && (ShopTrades.ContainsKey(character.Occupation) || Caravan is not null)
            ? character
            : null;

    public static MobileParty? Caravan => MobileParty.ConversationParty is { IsCaravan: true } caravan ? caravan : null;

    public static string TradeOf(CharacterObject trader) => ShopTrades.TryGetValue(trader.Occupation, out var trade) ? trade : "ведёт торговый караван";
}
