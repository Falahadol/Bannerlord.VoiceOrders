using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class Confirmation
{
    private const string GeneratedIdPrefix = "adg:";
    private const string Agreement = "да|решено|согласен|согласна|подтверждаю|договорились|по рукам";
    private const string Refusal = "нет|не надо|не нужно|не стоит|отмена|отставить|передумал|передумала|я передумал|я передумала";

    private static readonly Dictionary<string, string> Consequences = new()
    {
        ["vo_hunt_take"] = "Это уговор на тридцать дней.",
        ["vo_hunt_cancel"] = "Задаток придётся вернуть.",
        ["vo_prey_fight"] = "Начнётся бой.",
        ["vo_prey_warn"] = "Заказчик об этом узнает.",
        ["vo_prey_sell_yes"] = "Заказчик об этом узнает.",
        ["vo_captain_buy"] = "Деньги уйдут сразу.",
        ["vo_rider_pay"] = "Деньги уйдут сразу.",
        ["vo_squad_buy"] = "Деньги уйдут сразу.",
        ["vo_squad_fight"] = "Начнётся бой.",
        ["vo_delivery_pay"] = "Деньги уйдут сразу.",
        ["vo_order_take"] = "Половина уйдёт сразу.",
        ["vo_order_recall"] = "Задаток пропадёт.",
        ["vo_beaten_kill"] = "Пленник умрёт.",
        ["vo_audience_pay"] = "Деньги уйдут сразу.",
        ["vo_feud_pay"] = "Деньги уйдут сразу.",
        ["vo_feud_fight"] = "Начнётся бой. Если проиграете, живым могут и не отпустить.",
        ["main_option_discussions_2"] = "Влияние спишется сразу.",
        ["player_is_leaving_surrender"] = "Вы попадёте в плен.",
        ["player_prisoner_talk_let_go"] = "Пленник сразу уйдёт.",
        ["talk_lord_defeat_to_lord_release"] = "Побеждённый сразу уйдёт.",
        ["talk_lord_defeat_to_lord_release_noncom"] = "Побеждённый сразу уйдёт.",
        ["mercenary_recruit_accept"] = "Деньги спишутся сразу.",
        ["mercenary_recruit_accept_some"] = "Деньги спишутся сразу.",
        ["common_encounter_ultimatum"] = "Если они не сдадутся, начнётся бой.",
        ["bandit_start_defender_3"] = "Вы сдаётесь на их милость.",
        ["player_want_to_fire_mercenary"] = "Договор с наёмниками закончится сразу.",
        ["player_wants_to_sponsor_call_to_war_proposals"] = "Деньги спишутся сразу, и начнётся война."
    };

    private static readonly Regex Yes = OnlyWords(Agreement);
    private static readonly Regex No = OnlyWords(Refusal);

    public static string? QuestionFor(TalkOption option)
    {
        if (Consequences.TryGetValue(option.Id, out var consequence))
        {
            return Ask(option, consequence);
        }

        return option.Id.StartsWith(GeneratedIdPrefix, StringComparison.Ordinal) ? Ask(option, "Возможно, этого уже не отменить.") : null;
    }

    public static bool IsYes(string phrase) => !SpokenText.IsQuestion(phrase) && Yes.IsMatch(SpokenText.Normalize(phrase));

    public static bool IsNo(string phrase) => No.IsMatch(SpokenText.Normalize(phrase));

    private static string Ask(TalkOption option, string consequence) => $"Вы говорите: «{option.Answer.Text}» {consequence} Решено?";

    private static Regex OnlyWords(string words) => new($"^(?:{words})(?:,? (?:{words}|милорд|миледи))*$", RegexOptions.CultureInvariant);
}
