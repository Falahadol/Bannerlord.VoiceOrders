using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SimpleOrdersTests
{
    [Theory]
    [InlineData("Первые лучники…", true)]
    [InlineData("Первые лучники?", true)]
    [InlineData("Пехота и конница.", true)]
    [InlineData("Третья группа.", true)]
    [InlineData("Второй отряд лучников", true)]
    [InlineData("Все", true)]
    [InlineData("Все, кроме первых лучников", true)]
    [InlineData("Лучники, огонь", false)]
    [InlineData("Те, кто у тарана", false)]
    [InlineData("Лучники вчера", false)]
    [InlineData("Огонь", false)]
    [InlineData("", false)]
    public void Name_without_an_order_is_told_from_an_order(string phrase, bool isName) =>
        SimpleOrders.NamesOnlyTroops(phrase).Should().Be(isName);

    public static IEnumerable<object[]> Phrases =>
        PhraseSets.Orders.Select(plan => plan.Phrase).Distinct().Select(phrase => new object[] { phrase });

    public static IEnumerable<object[]> TalkAboutOrders =>
        PhraseSets.Read<JArray>("keyword.ru.json")
            .Where(phrase => phrase.Value<string>("kind") == "nearMiss")
            .Select(phrase => new object[] { phrase.Value<string>("text")! });

    [Theory]
    [MemberData(nameof(Phrases))]
    public void Phrase_is_either_unknown_or_understood_exactly_as_expected(string phrase)
    {
        foreach (var expected in PhraseSets.Orders.Where(plan => plan.Phrase == phrase))
        {
            foreach (var heard in new[] { phrase, phrase + ".", phrase.ToLowerInvariant(), phrase.Replace(",", "") })
            {
                if (Find(heard) is { } found)
                {
                    expected.Steps.Should().Equal(new[] { found }, "the phrase was heard as '{0}'", heard);
                }
            }
        }
    }

    [Fact]
    public void Most_simple_phrases_need_no_model()
    {
        var simple = PhraseSets.Orders.Where(plan => plan.IsSimple).ToList();

        simple.Count(plan => Find(plan.Phrase) is not null).Should().BeGreaterThan(simple.Count * 3 / 4);
    }

    [Theory]
    [MemberData(nameof(TalkAboutOrders))]
    public void Talk_about_orders_is_unknown(string talk) => Find(talk).Should().BeNull();

    [Theory]
    [InlineData("В атаку!", "Charge")]
    [InlineData("Атакуй.", "Charge")]
    [InlineData("Атакуйте.", "Charge")]
    [InlineData("Атаковать.", "Charge")]
    [InlineData("Вперёд!", "Charge")]
    [InlineData("Вперед!", "Charge")]
    [InlineData("Медленно вперёд.", "Advance")]
    [InlineData("Стреляйте.", "FireAtWill")]
    [InlineData("Не стреляйте.", "HoldFire")]
    [InlineData("Целься!", "TakeAim")]
    [InlineData("Натянуть луки.", "TakeAim")]
    [InlineData("Приготовьтесь к залпу.", "TakeAim")]
    [InlineData("Залп по моей команде.", "TakeAim")]
    [InlineData("Пли!", "Volley")]
    [InlineData("Залп!", "Volley")]
    [InlineData("Дайте залп!", "Volley")]
    [InlineData("Стрелять залпами.", "FireInVolleys")]
    [InlineData("Стреляйте по готовности.", "FireAtWill")]
    [InlineData("В ближний бой!", "Melee")]
    [InlineData("Переключиться на ближний бой.", "Melee")]
    [InlineData("Врукопашную!", "Melee")]
    [InlineData("В мечи!", "Melee")]
    [InlineData("Прекратить огонь.", "HoldFire")]
    [InlineData("Построиться клином.", "ArrangementVee")]
    [InlineData("Отступаем!", "FallBack")]
    [InlineData("Уходим с поля боя.", "Retreat")]
    [InlineData("Идите туда.", "Move")]
    [InlineData("Туда!", "Move")]
    [InlineData("Ко мне!", "FollowMe")]
    [InlineData("Ни с места!", "StandYourGround")]
    public void Command_alone_names_no_troops(string phrase, string order) => Find(phrase).Should().Be($": {order}");

    [Theory]
    [InlineData("Огонь! Огонь!", ": FireAtWill")]
    [InlineData("Конница, вперёд, в атаку!", "Cavalry: Charge")]
    [InlineData("Лучники, отойдите назад.", "Ranged: FallBack")]
    public void Command_said_twice_is_still_one_command(string phrase, string expected) => Find(phrase).Should().Be(expected);

    [Theory]
    [InlineData("пехота в атаку", "Infantry")]
    [InlineData("Копейщики, в атаку.", "Infantry")]
    [InlineData("Стрелки, в атаку.", "Ranged")]
    [InlineData("Рыцари, в атаку.", "Cavalry")]
    [InlineData("Конные лучники, в атаку.", "HorseArcher")]
    [InlineData("Все в атаку.", "All")]
    [InlineData("Войско, в атаку.", "All")]
    [InlineData("Пехоте атаковать.", "Infantry")]
    [InlineData("Лучники и конница, в атаку.", "Ranged, Cavalry")]
    [InlineData("Конница и лучники, в атаку.", "Cavalry, Ranged")]
    [InlineData("В атаку, конница!", "Cavalry")]
    [InlineData("В атаку, пехота и первая группа!", "Infantry, Group1")]
    [InlineData("В атаку все!", "All")]
    [InlineData("Первая группа, в атаку.", "Group1")]
    [InlineData("Первой группе атаковать.", "Group1")]
    [InlineData("Группа один, в атаку.", "Group1")]
    [InlineData("Группа номер один, в атаку.", "Group1")]
    [InlineData("Группа первая, в атаку.", "Group1")]
    [InlineData("Группа 1 в атаку.", "Group1")]
    [InlineData("1 группа, в атаку.", "Group1")]
    [InlineData("1-я группа, в атаку.", "Group1")]
    [InlineData("1я группа, в атаку.", "Group1")]
    [InlineData("Второй отряд, в атаку.", "Group2")]
    [InlineData("Третий отряд, в атаку.", "Group3")]
    [InlineData("Третья группа, в атаку.", "Group3")]
    [InlineData("Отряд три, в атаку.", "Group3")]
    [InlineData("Четвёртая группа, в атаку.", "Group4")]
    [InlineData("Пятая группа, в атаку.", "Group5")]
    [InlineData("Шестой отряд, в атаку.", "Group6")]
    [InlineData("Седьмая группа, в атаку.", "Group7")]
    [InlineData("8-й отряд, в атаку.", "Group8")]
    [InlineData("Первая и вторая группы, в атаку.", "Group1, Group2")]
    [InlineData("Первая группа и вторая группа, в атаку.", "Group1, Group2")]
    [InlineData("Группы один и два, в атаку.", "Group1, Group2")]
    [InlineData("1 и 2 группы, в атаку.", "Group1, Group2")]
    [InlineData("Первая, и вторая, и пятая группы, в атаку.", "Group1, Group2, Group5")]
    [InlineData("Первая, вторая и пятая группы, в атаку.", "Group1, Group2, Group5")]
    [InlineData("Группы один, два и пять, в атаку.", "Group1, Group2, Group5")]
    [InlineData("Пехота, лучники и вторая группа, в атаку.", "Infantry, Ranged, Group2")]
    [InlineData("Первая и вторая группы и лучники, в атаку.", "Group1, Group2, Ranged")]
    [InlineData("Первая группа и первая группа, в атаку.", "Group1")]
    public void Troops_are_named_before_or_after_the_command(string phrase, string troops) => Find(phrase).Should().Be($"{troops}: Charge");

    [Theory]
    [InlineData("Первая группа лучников, в атаку!", "Ranged1")]
    [InlineData("В атаку, первая группа лучников!", "Ranged1")]
    [InlineData("1-я группа лучников, в атаку.", "Ranged1")]
    [InlineData("Второй группе стрелков атаковать.", "Ranged2")]
    [InlineData("Второй отряд конницы, в атаку.", "Cavalry2")]
    [InlineData("Третий отряд пехоты, в атаку.", "Infantry3")]
    [InlineData("Четвёртая группа копейщиков, в атаку.", "Infantry4")]
    [InlineData("Первая группа конных лучников, в атаку.", "HorseArcher1")]
    [InlineData("Первые лучники, в атаку.", "Ranged1")]
    [InlineData("1-е лучники, в атаку.", "Ranged1")]
    [InlineData("Первым лучникам атаковать.", "Ranged1")]
    [InlineData("Третьи рыцари, в атаку.", "Cavalry3")]
    [InlineData("Вторые конные стрелки, в атаку.", "HorseArcher2")]
    [InlineData("Вторая пехота, в атаку.", "Infantry2")]
    [InlineData("Второй пехоте атаковать.", "Infantry2")]
    [InlineData("Третья конница, в атаку.", "Cavalry3")]
    [InlineData("Третьей кавалерии атаковать.", "Cavalry3")]
    [InlineData("Первая и вторая группы лучников, в атаку.", "Ranged1, Ranged2")]
    [InlineData("Первая группа лучников и вторая группа, в атаку.", "Ranged1, Group2")]
    [InlineData("Первые лучники и конница, в атаку.", "Ranged1, Cavalry")]
    public void Troops_of_a_kind_are_named_by_their_number(string phrase, string troops) => Find(phrase).Should().Be($"{troops}: Charge");

    [Theory]
    [InlineData("Первыми идут лучники.")]
    [InlineData("Первыми лучники, в атаку.")]
    [InlineData("Первым лучники, в атаку.")]
    [InlineData("Первой пехота, в атаку.")]
    [InlineData("Сначала лучники, в атаку.")]
    [InlineData("Лучники первые, в атаку.")]
    public void Turn_of_the_troops_is_not_their_number(string phrase) => Find(phrase).Should().BeNull();

    [Theory]
    [InlineData("Пятая группа лучников, в атаку.")]
    [InlineData("Группа лучников, в атаку.")]
    [InlineData("Две группы лучников, в атаку.")]
    [InlineData("Атакуйте второй отряд конницы.")]
    [InlineData("Первая группа, лучники, в атаку.")]
    [InlineData("")]
    [InlineData("Конница.")]
    [InlineData("Первая группа.")]
    [InlineData("Так, отступаем!")]
    [InlineData("В атаку?")]
    [InlineData("Не стоять.")]
    [InlineData("Не в атаку.")]
    [InlineData("Кругом!")]
    [InlineData("Вторая, в атаку.")]
    [InlineData("Девятая группа, в атаку.")]
    [InlineData("Группа ноль, в атаку.")]
    [InlineData("2 группы, в атаку.")]
    [InlineData("Две группы, в атаку.")]
    [InlineData("Все, кроме конницы, в атаку.")]
    [InlineData("Все, кроме второй группы, в атаку.")]
    [InlineData("Все и пехота, в атаку.")]
    [InlineData("Все лучники, огонь.")]
    [InlineData("Пехота, лучники, в атаку.")]
    [InlineData("Их пехота, стена щитов.")]
    public void Unclear_phrase_is_unknown(string phrase) => Find(phrase).Should().BeNull();

    [Theory]
    [InlineData("Пехота стоит.")]
    [InlineData("Лучники стреляют.")]
    [InlineData("Конница отступила.")]
    [InlineData("Они в атаку пошли.")]
    public void Story_about_the_troops_is_unknown(string phrase) => Find(phrase).Should().BeNull();

    [Theory]
    [InlineData("Клином и в атаку.")]
    [InlineData("Стена щитов, стоять.")]
    [InlineData("Пехота, вперёд, лучники, огонь.")]
    [InlineData("Наступаем, держим строй.")]
    [InlineData("Через минуту в атаку.")]
    public void Several_steps_and_conditions_are_unknown(string phrase) => Find(phrase).Should().BeNull();

    [Theory]
    [InlineData("Атакуйте лучников.")]
    [InlineData("Атакуйте третий отряд.")]
    [InlineData("Атакуйте первую группу.")]
    [InlineData("Огонь по коннице.")]
    [InlineData("Стреляйте по коням.")]
    [InlineData("Стреляйте туда.")]
    [InlineData("Пехота, в атаку на лучников.")]
    [InlineData("За мной конница.")]
    [InlineData("Отойти на двадцать метров.")]
    public void Target_is_never_taken_for_the_troops_under_command(string phrase) => Find(phrase).Should().BeNull();

    private static string? Find(string phrase) =>
        SimpleOrders.Find(phrase)?.Groups.Single() is { } group
            ? $"{string.Join(", ", group.Formations)}{Excepted(group)}: {group.Steps.Single().Order}{Object(group.Steps.Single())}"
            : null;

    private static string Excepted(GroupPlan group) =>
        group.Except.Count == 0 ? "" : new JArray(group.Except.Select(formation => formation.ToString())).ToString();

    private static string Object(PlanStep step)
    {
        if (step.Object is not { } siegeObject)
        {
            return "";
        }

        var fields = new JObject { ["kind"] = siegeObject.Kind.ToString() };
        if (siegeObject.Side is { } side)
        {
            fields["side"] = side.ToString();
        }

        if (siegeObject.Every)
        {
            fields["every"] = true;
        }

        return new JProperty("object", fields).ToString();
    }
}
