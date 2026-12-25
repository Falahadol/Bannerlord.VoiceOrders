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
            Manner = SpeechManner.Ironic,
            View = PoliticalView.Authoritarian,
            Story = "Дертерт — нынешний король Вландии.",
            Family = new[]
            {
                new Relative { Kinship = "жена", Name = "Лизенна", IsFemale = true, Age = 40, Place = "Саргот" },
                new Relative { Kinship = "сын", Name = "Тибо", Age = 21, Spouse = "Ида", IsPrisoner = true, Place = "Омор" },
                new Relative { Kinship = "дочь", Name = "Арда", IsFemale = true, Age = 20, Clan = "Вороны", Spouse = "Игрок" },
                new Relative { Kinship = "зять", Name = "Игрок", IsPlayer = true },
                new Relative { Kinship = "отец", Name = "Моринг", IsDead = true, Age = 70 }
            },
            Date = "лето, 12-й день, 1087 год, день",
            NearSettlement = "Оритан",
            HeadingTo = "Саргот",
            News = new[] { new NewsItem("<a href=\"x\">Тибо</a> взят в плен.", 5, NewsCircle.Family) },
            Player = new PlayerFacts { Name = "Игрок", Clan = "Вороны", ClanTier = 2, HasMetLord = true }
        };

        LordBrief.Describe(lord).Should().Be(string.Join(
            "\n",
            "О тебе: Дертерт, мужчина, возраст сорок шесть, народ: Вландия, клан: дей Меройк (ты его глава), королевство: Вландия.",
            "Твой нрав: не робеешь ни перед кем, любишь риск, жалеешь каждую монету.",
            "Ты говоришь: с насмешкой, любишь поддеть собеседника.",
            "Ты считаешь: правитель должен быть сильным, а кланы — слушаться.",
            "Что о тебе рассказывают: Дертерт — нынешний король Вландии.",
            "Твой правитель: Ингальтер.",
            "Земли твоего клана: Саргот.",
            "Сейчас: лето, 12-й день, 1087 год, день.",
            "Ты в поле, рядом Оритан, путь держишь в Саргот.",
            "Собеседник: Игрок, клан: Вороны, ранг 2.",
            "Вы знакомы.",
            "Твоя родня:",
            "- жена Лизенна, возраст сорок, сейчас здесь: Саргот",
            "- сын Тибо, возраст двадцать один, жена: Ида, сейчас в плену",
            "- дочь Арда, возраст двадцать, муж: Игрок, клан: Вороны",
            "- зять Игрок, это твой собеседник",
            "- отец Моринг, умер",
            "У тебя нет: братьев, сестёр.",
            "О своей матери ты говорить не любишь: не называй имени и не объясняй.",
            "Новости:",
            "- 5 дн. назад: Тибо взят в плен."));
    }

    [Fact]
    public void Trader_knows_the_market_and_the_town()
    {
        var trader = new LordFacts
        {
            Name = "Арник",
            Culture = "Вландия",
            Trade = "торговец",
            Workshops = new[] { "Пивоварня" },
            LocalRealm = "Стургия",
            CheapGoods = new[] { "зерно" },
            ExpensiveGoods = new[] { "соль", "вино" },
            InSettlement = "Саногра"
        };

        LordBrief.Describe(trader).Should()
            .Contain("О тебе: Арник, мужчина, народ: Вландия, занятие: торговец.")
            .And.Contain("Твои мастерские: Пивоварня.")
            .And.Contain("Эти земли под властью: Стургия.")
            .And.Contain("На здешнем рынке дешевле обычного: зерно.")
            .And.Contain("На здешнем рынке дороже обычного: соль, вино.")
            .And.NotContain("встречались", "nobody remembers whether they have met a shopkeeper");
    }

    [Fact]
    public void Commoner_knows_the_neighbours_and_the_troubles()
    {
        var headman = new LordFacts
        {
            Name = "Олек",
            Trade = "деревенский староста",
            SupporterOf = "Вороны",
            Trouble = "Деревне нужны орудия труда",
            LocalLord = "Рагнвад",
            LocalNotables = new[] { "Вульф (зажиточный землевладелец)" },
            VillageProduce = "рыба",
            IsVillageLooted = true,
            IsHungerHere = true
        };

        LordBrief.Describe(headman).Should()
            .Contain("занятие: деревенский староста.")
            .And.Contain("Ты поддерживаешь клан: Вороны.")
            .And.Contain("Твоя забота сейчас: Деревне нужны орудия труда.")
            .And.Contain("Владелец поселения: Рагнвад.")
            .And.Contain("Известные люди здесь: Вульф (зажиточный землевладелец).")
            .And.Contain("Деревня производит: рыба.\nДеревню недавно разграбили.\nЗдесь голод: еды не хватает.");
    }

    [Fact]
    public void Companion_and_bandit_know_who_they_are()
    {
        var companion = LordBrief.Describe(new LordFacts { Name = "Свана", Skills = new[] { "Медицина", "Стрельба" }, GovernorOf = "Саногра" });
        companion.Should().Contain("Лучше всего умеешь: Медицина, Стрельба.").And.Contain("Ты управляешь поселением: Саногра.");

        LordBrief.Describe(new LordFacts { Name = "Мародёр", Party = "Мародёры" }).Should().Contain("Твой отряд: Мародёры.");
        LordBrief.Describe(new LordFacts { Name = "Главарь", Alleys = new[] { "Старый рынок" } }).Should().Contain("Твои кварталы: Старый рынок.");
    }

    [Fact]
    public void Nearest_danger_is_told()
    {
        var enemy = new EnemyTroop("Армия Дертерта", 640);

        LordBrief.Describe(new LordFacts { EnemyNearby = enemy }).Should().Contain("Прямо сейчас рядом враг: Армия Дертерта, воинов: шестьсот сорок.");
        LordBrief.Describe(new LordFacts { Besieging = "Саргот", EnemyNearby = enemy }).Should().Contain("Прямо сейчас ты осаждаешь Саргот.");
        LordBrief.Describe(new LordFacts { BesiegedBy = "Армия Дертерта", EnemyNearby = enemy }).Should()
            .Contain("Прямо сейчас вас здесь осаждает враг: Армия Дертерта.").And.NotContain("рядом враг", "it is the same enemy");
    }

    [Fact]
    public void Current_state_is_told_apart()
    {
        var state = new LordState { Troops = 87, IsWounded = true, Enemies = new[] { "Баттания" }, PlayerRealm = "Стургия", IsPlayerMercenary = true, PlayerTroops = 54, Relation = -10 };

        LordBrief.Describe(state).Should().Be(string.Join(
            "\n",
            "Справка на этот миг:",
            "О тебе: воинов в отряде: восемьдесят семь, ты ранен.",
            "Собеседник наёмник, королевство: Стургия, воинов с ним: пятьдесят четыре.",
            "Твоё отношение к нему: неприязнь (-10). Между вами мир.",
            "Твоя сторона воюет, враги: Баттания."));
    }

    [Fact]
    public void Captive_without_troops_and_enemies()
    {
        var state = LordBrief.Describe(new LordState { IsPrisoner = true, IsPrisonerOfPlayer = true });

        state.Should().Contain("О тебе: ты в плену у собеседника.").And.Contain("никому не служит").And.Contain("ни с кем не воюет");
    }

    [Fact]
    public void Unknown_is_left_out()
    {
        var brief = LordBrief.Describe(new LordFacts { Name = "Дертерт", InSettlement = "Саргот", HeadingTo = "Саргот" });

        brief.Should().Contain("Ты в поселении Саргот.");
        brief.Should().NotContain("Новости").And.NotContain("Характер").And.NotContain("правитель").And.NotContain("родня");
    }

    [Fact]
    public void Distant_relatives_of_a_big_family_are_not_listed()
    {
        var family = Enumerable.Range(1, 20).Select(number => new Relative { Kinship = "племянник", Name = $"Имя{number}" }).ToList();

        LordBrief.Describe(new LordFacts { Family = family }).Should().Contain("Имя16").And.NotContain("Имя17").And.Contain("есть и другая родня");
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
