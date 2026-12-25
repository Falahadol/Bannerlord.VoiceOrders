using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace Bannerlord.VoiceOrders;

internal static class OccupationName
{
    private static readonly Dictionary<Occupation, string> Names = new()
    {
        [Occupation.Tavernkeeper] = "трактирщик",
        [Occupation.Mercenary] = "наёмник, ищешь нанимателя",
        [Occupation.GoodsTrader] = "торговец товарами",
        [Occupation.ArenaMaster] = "распорядитель арены",
        [Occupation.Villager] = "крестьянин",
        [Occupation.Soldier] = "воин",
        [Occupation.Townsfolk] = "горожанин",
        [Occupation.RansomBroker] = "посредник при выкупе пленников",
        [Occupation.Weaponsmith] = "оружейник",
        [Occupation.Armorer] = "бронник",
        [Occupation.HorseTrader] = "торговец лошадьми",
        [Occupation.TavernWench] = "служанка в таверне",
        [Occupation.TavernGameHost] = "устраиваешь настольные игры в таверне",
        [Occupation.Bandit] = "разбойник",
        [Occupation.Wanderer] = "странник, продаёшь свои умения",
        [Occupation.Artisan] = "ремесленник",
        [Occupation.Merchant] = "торговец",
        [Occupation.Preacher] = "проповедник",
        [Occupation.Headman] = "деревенский староста",
        [Occupation.GangLeader] = "главарь городской банды",
        [Occupation.RuralNotable] = "зажиточный землевладелец",
        [Occupation.PrisonGuard] = "тюремный страж",
        [Occupation.Guard] = "стражник",
        [Occupation.ShopWorker] = "работник мастерской",
        [Occupation.Musician] = "музыкант",
        [Occupation.Gangster] = "боец уличной банды",
        [Occupation.Blacksmith] = "кузнец",
        [Occupation.CaravanGuard] = "охранник каравана",
        [Occupation.ShipWright] = "корабел"
    };

    public static string? Of(Occupation occupation) => Names.TryGetValue(occupation, out var name) ? name : null;
}
