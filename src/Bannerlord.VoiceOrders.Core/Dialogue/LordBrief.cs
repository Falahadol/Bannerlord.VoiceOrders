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
        [PersonalityTrait.Mercy] = ("милосердие", "жестокость"),
        [PersonalityTrait.Valor] = ("храбрость", "осторожность"),
        [PersonalityTrait.Honor] = ("честность", "бесчестность"),
        [PersonalityTrait.Generosity] = ("щедрость", "скупость"),
        [PersonalityTrait.Calculating] = ("расчётливость", "порывистость")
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
            Line("Характер", DescribePersonality(lord.Personality)),
            lord.IsRealmLeader ? "" : Line("Твой правитель", lord.RealmLeader),
            Line("Земли твоего клана", List(lord.ClanLands)),
            Line("Твоя семья", List(lord.Family)),
            $"Сейчас: {lord.Date}.",
            $"Ты {DescribeSituation(lord)}.",
            $"Собеседник: {DescribePlayer(lord.Player)}.",
            $"{(lord.Player.HasMetLord ? "Вы знакомы" : "Раньше вы не встречались")}. Твоё отношение к нему: {NameRelation(lord.Player.Relation)} ({lord.Player.Relation}). Между вами {(lord.Player.IsAtWarWithLord ? "война" : "мир")}.",
            lord.Enemies.Count > 0 ? $"Твоя сторона воюет, враги: {List(lord.Enemies)}." : "Твоя сторона ни с кем не воюет."
        };
        lines.AddRange(DescribeNews(lord.News));
        return string.Join("\n", lines.Where(line => line.Length > 0));
    }

    private static string DescribeLord(LordFacts lord) => Join(
        lord.Name,
        lord.IsFemale ? "женщина" : "мужчина",
        $"возраст {lord.Age}",
        $"народ: {lord.Culture}",
        lord.Clan is null ? null : $"клан: {lord.Clan}{(lord.IsClanLeader ? " (ты его глава)" : "")}",
        lord.Realm is null ? null : $"королевство: {lord.Realm}{(lord.IsRealmLeader ? " (ты его правитель)" : "")}");

    private static string DescribePersonality(IReadOnlyDictionary<PersonalityTrait, int> personality) => string.Join(
        ", ",
        personality
            .Where(trait => trait.Value != 0)
            .Select(trait => (trait.Value > 0 ? TraitNames[trait.Key].Positive : TraitNames[trait.Key].Negative) + (Math.Abs(trait.Value) >= StrongTrait ? " (сильно)" : "")));

    private static string DescribeSituation(LordFacts lord) => Join(
        lord.IsPrisoner ? lord.IsPrisonerOfPlayer ? "в плену у собеседника" : "в плену" : null,
        lord.InSettlement is null ? "в поле" : $"в поселении {lord.InSettlement}",
        lord.InSettlement is null && lord.NearSettlement is not null ? $"рядом {lord.NearSettlement}" : null,
        lord.HeadingTo is null || lord.HeadingTo == lord.InSettlement ? null : $"путь держишь в {lord.HeadingTo}",
        lord.Troops > 0 ? $"воинов в отряде: {lord.Troops}" : null,
        lord.IsWounded ? "ранен" : null);

    private static string DescribePlayer(PlayerFacts player) => Join(
        player.Name,
        $"клан: {player.Clan}, ранг {player.ClanTier}",
        player switch
        {
            { Realm: null } => "никому не служит",
            { IsRealmLeader: true } => $"правитель, королевство: {player.Realm}",
            { IsMercenary: true } => $"наёмник, королевство: {player.Realm}",
            _ => $"вассал, королевство: {player.Realm}"
        },
        $"воинов с ним: {player.Troops}");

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
            .Select(item => $"- {NameDay(item.DaysAgo)}: {PlainText.Shorten(item.Text, MaxNewsLength)}")
            .ToList();
        return chosen.Count > 0 ? chosen.Prepend("Новости:") : chosen;
    }

    private static string NameDay(int daysAgo) => daysAgo switch
    {
        <= 0 => "сегодня",
        1 => "вчера",
        _ => $"{daysAgo} дн. назад"
    };

    private static string NameRelation(int relation) => Relations.First(range => relation >= range.Least).Name;

    private static string Line(string title, string? content) => string.IsNullOrEmpty(content) ? "" : $"{title}: {content}.";

    private static string List(IReadOnlyList<string> names) =>
        names.Count > MaxListed ? $"{string.Join(", ", names.Take(MaxListed))} и другие" : string.Join(", ", names);

    private static string Join(params string?[] parts) => string.Join(", ", parts.Where(part => part is not null));
}
