using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public static class LordBrief
{
    private const int MaxNews = 5;
    private const int MaxNewsLength = 200;
    private const int MaxListed = 6;
    private const int StrongTrait = 2;

    private static readonly Dictionary<PersonalityTrait, (string Positive, string Negative)> TraitNames = new()
    {
        [PersonalityTrait.Mercy] = ("жалеешь людей", "людей не жалеешь, шутишь зло"),
        [PersonalityTrait.Valor] = ("не робеешь", "осторожничаешь"),
        [PersonalityTrait.Honor] = ("говоришь прямо", "хитришь и недоговариваешь"),
        [PersonalityTrait.Generosity] = ("не жадничаешь", "жалеешь каждую монету"),
        [PersonalityTrait.Calculating] = ("всё взвешиваешь", "вспыльчив и нетерпелив")
    };

    private static readonly (int Least, string Name)[] Relations =
    {
        (60, "близкая дружба"), (30, "дружба"), (10, "приязнь"), (-9, "ровное"), (-29, "неприязнь"), (-59, "вражда"), (int.MinValue, "ненависть")
    };

    public static string Describe(LordFacts lord)
    {
        var lines = new List<string>
        {
            $"О тебе: {DescribeLord(lord)}.",
            Line("Твои мастерские", List(lord.Workshops)),
            Line("Лучше всего умеешь", List(lord.Skills)),
            Line("Твои кварталы", List(lord.Alleys)),
            Line("Ты управляешь поселением", lord.GovernorOf),
            Line("Ты поддерживаешь клан", lord.SupporterOf),
            Line("Твоя забота сейчас", lord.Trouble),
            Line("Твой отряд", lord.Party),
            Line("Хозяин твоего каравана", lord.CaravanOwner),
            Line("Твой нрав", DescribePersonality(lord.Personality)),
            lord.IsRealmLeader ? "" : Line("Твой правитель", lord.RealmLeader),
            Line("Земли твоего клана", List(lord.ClanLands)),
            Line("Твоя семья", List(lord.Family)),
            $"Сейчас: {lord.Date}.",
            $"Ты {DescribePlace(lord)}.",
            Line("Эти земли под властью", lord.LocalRealm),
            Line("Владелец поселения", lord.LocalLord),
            Line("Известные люди здесь", List(lord.LocalNotables)),
            Line("Деревня производит", lord.VillageProduce),
            lord.IsVillageLooted ? "Деревню недавно разграбили." : "",
            lord.IsHungerHere ? "Здесь голод: еды не хватает." : "",
            Line("На здешнем рынке дешевле обычного", List(lord.CheapGoods)),
            Line("На здешнем рынке дороже обычного", List(lord.ExpensiveGoods)),
            DescribeDanger(lord),
            $"Собеседник: {lord.Player.Name}, клан: {lord.Player.Clan}, ранг {lord.Player.ClanTier}.",
            DescribeAcquaintance(lord.Player)
        };
        lines.AddRange(DescribeNews(lord.News));
        return JoinLines(lines);
    }

    public static string Describe(LordState state) => JoinLines(new[]
    {
        "Справка на этот миг:",
        Line("О тебе", DescribeCondition(state)),
        $"Собеседник {DescribeService(state)}, воинов с ним: {SpelledNumber.Of(state.PlayerTroops)}.",
        $"Твоё отношение к нему: {NameRelation(state.Relation)} ({state.Relation}). Между вами {(state.IsAtWarWithPlayer ? "война" : "мир")}.",
        state.Enemies.Count > 0 ? $"Твоя сторона воюет, враги: {List(state.Enemies)}." : "Твоя сторона ни с кем не воюет."
    });

    private static string DescribeAcquaintance(PlayerFacts player) => player.HasMetLord switch
    {
        true => "Вы знакомы.",
        false => "Раньше вы не встречались.",
        null => ""
    };

    private static string DescribeLord(LordFacts lord) => Join(
        lord.Name,
        lord.IsFemale ? "женщина" : "мужчина",
        lord.Age is { } age ? $"возраст {SpelledNumber.Of(age)}" : null,
        $"народ: {lord.Culture}",
        lord.Trade is null ? null : $"занятие: {lord.Trade}",
        lord.Clan is null ? null : $"клан: {lord.Clan}{(lord.IsClanLeader ? " (ты его глава)" : "")}",
        lord.Realm is null ? null : $"королевство: {lord.Realm}{(lord.IsRealmLeader ? " (ты его правитель)" : "")}");

    private static string DescribePersonality(IReadOnlyDictionary<PersonalityTrait, int> personality) => string.Join(
        ", ",
        personality
            .Where(trait => trait.Value != 0)
            .Select(trait => (trait.Value > 0 ? TraitNames[trait.Key].Positive : TraitNames[trait.Key].Negative) + (Math.Abs(trait.Value) >= StrongTrait ? " (очень)" : "")));

    private static string DescribePlace(LordFacts lord) => Join(
        lord.InSettlement is null ? "в поле" : $"в поселении {lord.InSettlement}",
        lord.InSettlement is null && lord.NearSettlement is not null ? $"рядом {lord.NearSettlement}" : null,
        lord.HeadingTo is null || lord.HeadingTo == lord.InSettlement ? null : $"путь держишь в {lord.HeadingTo}");

    private static string DescribeDanger(LordFacts lord) => lord switch
    {
        { BesiegedBy: { } besieger } => $"Прямо сейчас вас здесь осаждает враг: {besieger}.",
        { Besieging: { } target } => $"Прямо сейчас ты осаждаешь {target}.",
        { EnemyNearby: { } enemy } => $"Прямо сейчас рядом враг: {enemy.Name}, воинов: {SpelledNumber.Of(enemy.Troops)}.",
        _ => ""
    };

    private static string DescribeCondition(LordState state) => Join(
        state.IsPrisoner ? state.IsPrisonerOfPlayer ? "ты в плену у собеседника" : "ты в плену" : null,
        state.Troops > 0 ? $"воинов в отряде: {SpelledNumber.Of(state.Troops)}" : null,
        state.IsWounded ? "ты ранен" : null);

    private static string DescribeService(LordState state) => state switch
    {
        { PlayerRealm: null } => "никому не служит",
        { IsPlayerRealmLeader: true } => $"правитель, королевство: {state.PlayerRealm}",
        { IsPlayerMercenary: true } => $"наёмник, королевство: {state.PlayerRealm}",
        _ => $"вассал, королевство: {state.PlayerRealm}"
    };

    private static IEnumerable<string> DescribeNews(IReadOnlyList<NewsItem> news)
    {
        var chosen = news
            .Where(item => item.Text.Length > 0)
            .GroupBy(item => item.Text)
            .Select(same => same.OrderBy(item => item.Circle).First())
            .OrderBy(item => item.Circle)
            .ThenBy(item => item.DaysAgo)
            .Take(MaxNews)
            .OrderBy(item => item.DaysAgo)
            .Select(item => $"- {PastDay.Name(item.DaysAgo)}: {PlainText.Shorten(item.Text, MaxNewsLength)}")
            .ToList();
        return chosen.Count > 0 ? chosen.Prepend("Новости:") : chosen;
    }

    private static string NameRelation(int relation) => Relations.First(range => relation >= range.Least).Name;

    private static string Line(string title, string? content) => string.IsNullOrEmpty(content) ? "" : $"{title}: {content}.";

    private static string List(IReadOnlyList<string> names) =>
        names.Count > MaxListed ? $"{string.Join(", ", names.Take(MaxListed))} и другие" : string.Join(", ", names);

    private static string JoinLines(IEnumerable<string> lines) => string.Join("\n", lines.Where(line => line.Length > 0));

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(part => part is not null));
}
