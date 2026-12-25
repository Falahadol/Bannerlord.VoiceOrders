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
    private const int MaxRelatives = 16;
    private const int MaxStoryLength = 500;

    private static readonly Dictionary<PersonalityTrait, (string VeryPositive, string Positive, string Negative, string VeryNegative)> TraitNames = new()
    {
        [PersonalityTrait.Mercy] = ("жалеешь всех, даже врагов", "жалеешь людей", "людей не жалеешь, шутишь зло", "чужая беда тебя не трогает, над слабыми смеёшься"),
        [PersonalityTrait.Valor] = ("не робеешь ни перед кем, любишь риск", "не робеешь", "осторожничаешь", "боишься за свою шкуру, от опасных дел отговариваешься"),
        [PersonalityTrait.Honor] = ("слово держишь всегда, лжи не терпишь", "говоришь прямо", "хитришь и недоговариваешь", "врёшь легко, никому не веришь"),
        [PersonalityTrait.Generosity] = ("щедр, последним поделишься", "не жадничаешь", "жалеешь каждую монету", "жаден, во всём ищешь выгоду себе"),
        [PersonalityTrait.Calculating] = ("думаешь на много ходов вперёд, лишнего не скажешь", "всё взвешиваешь", "вспыльчив и нетерпелив", "горяч, злишься с полуслова, говоришь не подумав")
    };

    private static readonly Dictionary<SpeechManner, string> MannerNames = new()
    {
        [SpeechManner.Curt] = "коротко и сухо, без любезностей",
        [SpeechManner.Ironic] = "с насмешкой, любишь поддеть собеседника",
        [SpeechManner.Earnest] = "открыто и от души, без насмешек",
        [SpeechManner.Softspoken] = "негромко и вежливо, голоса не повышаешь"
    };

    private static readonly Dictionary<PoliticalView, string> ViewNames = new()
    {
        [PoliticalView.Egalitarian] = "простых людей тоже надо слушать, знать слишком много о себе думает",
        [PoliticalView.Oligarchic] = "страной должны управлять старые знатные кланы, а не один правитель",
        [PoliticalView.Authoritarian] = "правитель должен быть сильным, а кланы — слушаться"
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
            lord.Knowledge.Count > 0 ? $"Ты знаешь:\n- {string.Join("\n- ", lord.Knowledge)}" : "",
            Line("Твой отряд", lord.Party),
            Line("Хозяин твоего каравана", lord.CaravanOwner),
            Line("Твой нрав", DescribePersonality(lord.Personality)),
            Line("Ты говоришь", lord.Manner is { } manner ? MannerNames[manner] : null),
            Line("Ты считаешь", lord.View is { } view ? ViewNames[view] : null),
            lord.Story is { Length: > 0 } story ? $"Что о тебе рассказывают: {PlainText.Shorten(story, MaxStoryLength)}" : "",
            lord.IsRealmLeader ? "" : Line("Твой правитель", lord.RealmLeader),
            Line("Земли твоего клана", List(lord.ClanLands)),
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
        if (lord.Family is { } family)
        {
            lines.AddRange(DescribeFamily(family, lord.IsFemale));
        }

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
            .Select(trait => NameTrait(TraitNames[trait.Key], trait.Value)));

    private static string NameTrait((string VeryPositive, string Positive, string Negative, string VeryNegative) names, int level) => level switch
    {
        >= StrongTrait => names.VeryPositive,
        > 0 => names.Positive,
        > -StrongTrait => names.Negative,
        _ => names.VeryNegative
    };

    private static IEnumerable<string> DescribeFamily(IReadOnlyList<Relative> family, bool isFemale)
    {
        if (family.Count > 0)
        {
            yield return "Твоя родня:";
        }

        foreach (var relative in family.Take(MaxRelatives))
        {
            yield return $"- {DescribeRelative(relative)}";
        }

        if (family.Count > MaxRelatives)
        {
            yield return "- есть и другая родня, подальше";
        }

        var absent = CloseKin(isFemale).Where(kin => family.All(relative => relative.Kinship != kin.Kinship)).Select(kin => kin.Absent).ToList();
        if (absent.Count > 0)
        {
            yield return $"У тебя нет: {string.Join(", ", absent)}.";
        }

        foreach (var (kinship, about) in new[] { ("отец", "О своём отце"), ("мать", "О своей матери") })
        {
            if (family.All(relative => relative.Kinship != kinship))
            {
                yield return $"{about} ты говорить не любишь: не называй имени и не объясняй.";
            }
        }
    }

    private static IEnumerable<(string Kinship, string Absent)> CloseKin(bool isFemale) => new[]
    {
        isFemale ? ("муж", "мужа") : ("жена", "жены"),
        ("сын", "сыновей"), ("дочь", "дочерей"), ("брат", "братьев"), ("сестра", "сестёр")
    };

    private static string DescribeRelative(Relative relative) => Join(
        $"{relative.Kinship} {relative.Name}",
        relative.IsPlayer ? "это твой собеседник" : null,
        relative.IsDead ? relative.IsFemale ? "умерла" : "умер" : null,
        relative.Age is { } age && !relative.IsDead ? $"возраст {SpelledNumber.Of(age)}" : null,
        relative.Spouse is null ? null : $"{(relative.IsFemale ? "муж" : "жена")}: {relative.Spouse}",
        relative.Clan is null ? null : $"клан: {relative.Clan}",
        relative.IsPrisoner ? "сейчас в плену" : null,
        relative.Place is null || relative.IsPrisoner ? null : $"сейчас здесь: {relative.Place}");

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
