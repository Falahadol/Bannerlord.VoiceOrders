using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LordBriefTests
{
    [Fact]
    public void Everything_known_is_told()
    {
        var lord = new LordFacts
        {
            Name = "Дертерт",
            Age = 46,
            Culture = "Вландия",
            Clan = "дей Меройк",
            IsClanLeader = true,
            Realm = "Вландия",
            RealmLeader = "Ингальтер",
            Personality = new Dictionary<PersonalityTrait, int> { [PersonalityTrait.Valor] = 2, [PersonalityTrait.Honor] = 0, [PersonalityTrait.Generosity] = -1 },
            ClanLands = new[] { "Саргот" },
            Family = new[] { "жена Лизенна", "сын Тибо" },
            Date = "лето, 12-й день, 1087 год, день",
            NearSettlement = "Оритан",
            HeadingTo = "Саргот",
            Troops = 87,
            Enemies = new[] { "Баттания" },
            News = new[] { new NewsItem("<a href=\"x\">Тибо</a> взят в плен.", 5, NewsCircle.Family) },
            Player = new PlayerFacts { Name = "Игрок", Clan = "Вороны", ClanTier = 2, Realm = "Стургия", IsMercenary = true, Troops = 54, HasMetLord = true, Relation = -10 }
        };

        LordBrief.Describe(lord).Should().Be(string.Join(
            "\n",
            "О тебе: Дертерт, мужчина, возраст 46, народ: Вландия, клан: дей Меройк (ты его глава), королевство: Вландия.",
            "Характер: храбрость (сильно), скупость.",
            "Твой правитель: Ингальтер.",
            "Земли твоего клана: Саргот.",
            "Твоя семья: жена Лизенна, сын Тибо.",
            "Сейчас: лето, 12-й день, 1087 год, день.",
            "Ты в поле, рядом Оритан, путь держишь в Саргот, воинов в отряде: 87.",
            "Собеседник: Игрок, клан: Вороны, ранг 2, наёмник, королевство: Стургия, воинов с ним: 54.",
            "Вы знакомы. Твоё отношение к нему: неприязнь (-10). Между вами мир.",
            "Твоя сторона воюет, враги: Баттания.",
            "Новости:",
            "- 5 дн. назад: Тибо взят в плен."));
    }

    [Fact]
    public void Unknown_is_left_out()
    {
        var brief = LordBrief.Describe(new LordFacts { Name = "Дертерт", InSettlement = "Саргот", HeadingTo = "Саргот", IsPrisoner = true, IsPrisonerOfPlayer = true });

        brief.Should().Contain("Ты в плену у собеседника, в поселении Саргот.").And.Contain("никому не служит").And.Contain("ни с кем не воюет");
        brief.Should().NotContain("Новости").And.NotContain("Характер").And.NotContain("правитель").And.NotContain("семья");
    }

    [Fact]
    public void Close_news_push_out_distant_ones()
    {
        var news = Enumerable.Range(0, 5)
            .Select(day => new NewsItem($"Далёкое {day}.", day, NewsCircle.Realm))
            .Append(new NewsItem("Родное.", 6, NewsCircle.Family))
            .Append(new NewsItem("Родное.", 6, NewsCircle.Realm))
            .ToList();

        var brief = LordBrief.Describe(new LordFacts { News = news });

        brief.Should().EndWith("- сегодня: Далёкое 0.\n- вчера: Далёкое 1.\n- 2 дн. назад: Далёкое 2.\n- 3 дн. назад: Далёкое 3.\n- 6 дн. назад: Родное.");
    }
}
