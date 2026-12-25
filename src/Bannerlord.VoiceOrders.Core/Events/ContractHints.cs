using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders.Core.Events;

public static class ContractHints
{
    private const string Rumour = "vo_rumour_ask";
    private const string Accusation = "vo_feud_start";

    private static readonly Dictionary<string, string> Hints = new()
    {
        ["vo_hunt_ask"] = "игрок ищет работу или предлагает помочь против твоего врага",
        ["vo_hunt_take"] = "игрок соглашается на работу",
        ["vo_hunt_more"] = "игрок торгуется: просит добавить денег",
        ["vo_hunt_advance"] = "игрок просит задаток",
        ["vo_hunt_no"] = "игрок отказывается от работы",
        ["vo_hunt_deliver"] = "игрок отдаёт пленника и ждёт плату",
        ["vo_hunt_escaped"] = "игрок просит половину платы",
        ["vo_hunt_again"] = "игрок просит время, чтобы поймать снова",
        ["vo_hunt_where"] = "игрок спрашивает, где сейчас тот, кого ты ищешь",
        ["vo_hunt_cancel"] = "игрок бросает работу",
        ["vo_prey_start"] = "игрок говорит, что его за тобой послали",
        ["vo_prey_fight"] = "игрок нападает или требует ехать с ним",
        ["vo_prey_name"] = "игрок выдаёт заказчика",
        ["vo_prey_warn"] = "игрок отпускает тебя насовсем и даром",
        ["vo_prey_sell"] = "игрок отпустит тебя за деньги: откупись",
        ["vo_prey_fake"] = "игрок предлагает обман: будто ты мёртв",
        ["vo_prey_fake_no"] = "игрок предлагает обман: будто ты мёртв",
        ["vo_prey_peace"] = "игрок предлагает мир с заказчиком",
        ["vo_prey_peace_no"] = "игрок предлагает мир с заказчиком",
        ["vo_prey_later"] = "игрок откладывает разговор, но охоту не бросает",
        ["vo_prey_freedom"] = "игрок отпустит тебя за деньги: откупись",
        ["vo_prey_sell_yes"] = "игрок берёт деньги",
        ["vo_prey_sell_no"] = "игрок отказывается от денег",
        ["vo_captain_buy"] = "игрок предлагает тебе деньги, чтобы ты уехал, или спрашивает, сколько ты хочешь",
        ["vo_captain_poor"] = "игрок предлагает тебе деньги, чтобы ты уехал, или спрашивает, сколько ты хочешь",
        ["vo_captain_persuade"] = "игрок убеждает тебя, что он прав, и уговаривает уехать без денег",
        ["vo_captain_fight"] = "игрок отказывается ехать и принимает бой",
        ["vo_beaten_spare"] = "игрок отпускает тебя живым",
        ["vo_beaten_dead"] = "игрок просит сказать заказчику, что он мёртв",
        ["vo_beaten_kill"] = "игрок убивает тебя",
        ["vo_audience_pay"] = "игрок платит за обиду",
        ["vo_audience_sorry"] = "игрок просит прощения",
        ["vo_audience_endure"] = "игрок грубит, не платит и не извиняется",
        [Rumour] = "игрок спрашивает, кто назначил за него награду, кто послал за ним охотников",
        [Accusation] = "игрок обвиняет тебя: это ты его заказал, ты послал за ним охотников",
        ["vo_feud_fight"] = "игрок нападает на тебя",
        ["vo_feud_pay"] = "игрок платит за обиду",
        ["vo_feud_sorry"] = "игрок просит прощения",
        ["vo_feud_later"] = "игрок откладывает разговор"
    };

    public static bool IsAboutOwnBounty(TalkOption option) => option.Id is Rumour or Accusation;

    public static string? For(string option) => Hints.TryGetValue(option, out var hint) ? hint : null;
}
