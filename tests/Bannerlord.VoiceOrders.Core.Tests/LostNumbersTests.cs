using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LostNumbersTests
{
    [Theory]
    [InlineData("группы ")]
    [InlineData("все, кроме групп ")]
    public async Task Long_list_of_numbers_does_not_hold_the_order(string beginning)
    {
        var troops = beginning + string.Join(", ", Enumerable.Range(0, 16).Select(index => index % 8 + 1));
        var answer = new JArray(new JObject { ["to"] = troops, ["who"] = new JArray(), ["do"] = new JArray(new JObject { ["do"] = "Charge" }) }).ToString();

        var reading = Task.Run(() => (SimpleOrders.Find($"{troops}, обойдите их"), QwenClient.ReadPlan(answer, troops, null)));

        (await Task.WhenAny(reading, Task.Delay(TimeSpan.FromSeconds(5)))).Should().BeSameAs(reading, "the orders said later wait for this one");
    }

    private readonly FakeModels _models = new();
    private readonly FakeBattlefield _field = new();
    private readonly List<string> _messages = new();

    public static IEnumerable<object[]> ExamplesForTheModel
    {
        get
        {
            using var reader = new StreamReader(typeof(VoicePlan).Assembly.GetManifestResourceStream(
                typeof(VoicePlan).Assembly.GetManifestResourceNames().Single(name => name.EndsWith("system-prompt.txt")))!);
            return reader.ReadToEnd().Split('\n').Where(line => line.StartsWith("[{") && !line.Contains("\"do\":[]")).Select(line => new object[] { line.Trim() }).ToList();
        }
    }

    [Theory]
    [InlineData("Группа 6", "", "Group6")]
    [InlineData("4-я группа", "", "Group4")]
    [InlineData("Седьмой отряд", "", "Group7")]
    [InlineData("отряд номер два", "", "Group2")]
    [InlineData("третьей группе", "All", "Group3")]
    [InlineData("а третья группа", "", "Group3")]
    [InlineData("пусть вторая группа", "", "Group2")]
    [InlineData("Первая пехота", "Infantry", "Infantry1")]
    [InlineData("Первый отряд пехоты", "Infantry", "Infantry1")]
    [InlineData("вторые лучники", "Ranged", "Ranged2")]
    [InlineData("второй отряд конных лучников", "HorseArcher", "HorseArcher2")]
    [InlineData("первая и третья группы", "Group1", "Group1, Group3")]
    [InlineData("пехота и вторая группа", "Infantry", "Infantry, Group2")]
    [InlineData("вторая группа", "Group3", "Group2")]
    [InlineData("Вторая группа", "Cavalry2", "Group2")]
    [InlineData("третий отряд", "Ranged3", "Group3")]
    [InlineData("отряд номер два", "Infantry2", "Group2")]
    [InlineData("первая и вторая группы", "Ranged1, Ranged2", "Group1, Group2")]
    [InlineData("вторые лучники и третья группа", "Ranged2, Ranged3", "Ranged2, Group3")]
    [InlineData("второй отряд лучников", "Ranged2", "Ranged2")]
    public async Task Lost_number_is_taken_from_the_words_of_the_player(string to, string formations, string expected) =>
        (await Formations((to, formations))).Should().Equal(expected);

    [Theory]
    [InlineData("вторая", "Group2")]
    [InlineData("третий", "Group3")]
    public async Task Number_alone_names_a_group_unless_the_model_knows_better(string to, string group)
    {
        (await Formations(("командиры", ""), (to, "Infantry2"))).Should().Equal("", "Infantry2");
        (await Formations(("первая группа", "Group1"), (to, ""))).Should().Equal("Group1", group);
    }

    [Theory]
    [InlineData("первые лучники", "вторые", "Ranged2")]
    [InlineData("Первым лучникам", "вторым", "Ranged2")]
    [InlineData("1-е лучники", "2-е", "Ranged2")]
    [InlineData("первые лучники", "а третьи", "Ranged3")]
    [InlineData("первые лучники", "вторые и третьи", "Ranged2, Ranged3")]
    [InlineData("первые и вторые рыцари", "третьи", "Cavalry3")]
    [InlineData("лучники", "вторые", "Ranged2")]
    [InlineData("первая пехота", "вторая", "Infantry2")]
    [InlineData("первой пехоте", "второй", "Infantry2")]
    [InlineData("первая группа лучников", "вторая", "Ranged2")]
    [InlineData("первая и вторая группы лучников", "третья", "Ranged3")]
    [InlineData("первый отряд конницы", "второй", "Cavalry2")]
    [InlineData("первому отряду конницы", "второму", "Cavalry2")]
    [InlineData("первые лучники", "пятые", "Group5")]
    public async Task Number_alone_belongs_to_the_kind_named_before_if_they_agree(string first, string second, string expected)
    {
        foreach (var guess in new[] { "", "All", "Ranged", "Group2", expected })
        {
            var implied = (await Understand(Answer((first, "Infantry1"), (second, guess)))).Groups[1];

            string.Join(", ", implied.Formations).Should().Be(expected, "the model answered \"{0}\"", guess);
            implied.IsKindImplied.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData("первые лучники", "вторые лучники")]
    [InlineData("первые лучники", "вторая")]
    [InlineData("первая пехота", "вторые")]
    [InlineData("первые лучники и пехота", "вторая")]
    [InlineData("первые лучники и рыцари", "вторые")]
    [InlineData("первые лучники и вторая группа", "третья")]
    [InlineData("все, кроме первых лучников", "вторые")]
    public async Task Kind_is_not_implied_without_an_agreement(string first, string second)
    {
        var group = (await Understand(Answer((first, "Group1"), (second, "Ranged2")))).Groups[1];

        group.Formations.Should().Equal(FormationKind.Ranged2);
        group.IsKindImplied.Should().BeFalse();
    }

    [Theory]
    [InlineData("вторая группа", "третья", "Group3")]
    [InlineData("вторая группа", "а третья", "Group3")]
    [InlineData("вторая группа", "третий", "Group3")]
    [InlineData("Второй отряд", "третий", "Group3")]
    [InlineData("второй группе", "третьей", "Group3")]
    [InlineData("группа номер два", "третья", "Group3")]
    [InlineData("первая и вторая группы", "третья и пятая", "Group3, Group5")]
    public async Task Number_alone_after_a_numbered_group_is_a_group(string first, string second, string expected)
    {
        foreach (var guess in new[] { "", "All", "Cavalry", "Cavalry3", "Ranged3", expected })
        {
            (await Formations((first, "Group2"), (second, guess))).Last().Should().Be(expected, "the model answered \"{0}\"", guess);
        }
    }

    [Fact]
    public async Task Numbers_alone_stay_groups_until_another_troop_is_named() =>
        (await Formations(("вторая группа", "Group2"), ("третья", "Cavalry"), ("пятая", "Infantry1"), ("первые лучники", "Ranged1"), ("вторые", "Group2")))
            .Should().Equal("Group2", "Group3", "Group5", "Ranged1", "Ranged2");

    [Theory]
    [InlineData("вторая", "третья")]
    [InlineData("пехота и вторая группа", "третья")]
    [InlineData("вторая группа", "третьи")]
    [InlineData("вторая группа", "конница")]
    public async Task Other_words_after_a_group_stay_as_the_model_understood_them(string first, string second) =>
        (await Formations((first, "Group2"), (second, "Cavalry"))).Last().Should().Be("Cavalry");

    [Fact]
    public async Task Kind_is_carried_through_several_numbers() =>
        (await Formations(("первые лучники", "Ranged1"), ("вторые", "Group2"), ("третьи", "Group3"), ("конница", "Cavalry"), ("вторая", "Group2")))
            .Should().Equal("Ranged1", "Ranged2", "Ranged3", "Cavalry", "Cavalry2");

    [Fact]
    public async Task Named_group_is_a_group_even_after_a_number_within_a_kind() =>
        (await Formations(("первая группа лучников", "Ranged1"), ("вторая группа", "Ranged2"))).Should().Equal("Ranged1", "Group2");

    [Fact]
    public async Task Implied_kind_is_preferred_to_the_group_with_the_same_number()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Infantry, FormationKind.Ranged);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"))).Should().Equal(1, 3);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Group_with_the_same_number_obeys_when_the_implied_kind_has_no_such_troop()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Infantry);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"))).Should().Equal(1, 2);
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Named_kind_is_not_replaced_with_a_group()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Infantry);

        (await Obey(("первые лучники", "Ranged1"), ("вторые лучники", "Ranged2"))).Should().Equal(1);
        _messages.Should().Equal("Ranged2: no such troops under your command");
    }

    [Fact]
    public async Task Troop_named_in_another_part_does_not_stand_in_for_a_missing_one()
    {
        AddTroops(FormationKind.Infantry, FormationKind.Ranged);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"))).Should().Equal(new[] { 2 }, "the only archers are the second group");
        _messages.Should().Equal("Ranged2: no such troops under your command");
    }

    [Fact]
    public async Task Troop_named_in_a_later_part_does_not_stand_in_for_a_missing_one()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Infantry);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"), ("пехота", "Infantry"))).Should().Equal(1, 2);
        _messages.Should().ContainSingle();
    }

    [Fact]
    public async Task One_group_does_not_stand_in_twice()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Cavalry, FormationKind.Infantry);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"), ("первая пехота", "Infantry1"), ("вторая", "Infantry2"))).Should().Equal(1, 2, 3);
        _messages.Should().Equal("Infantry2: no such troops under your command");
    }

    [Fact]
    public async Task Order_for_everybody_does_not_occupy_the_troop_that_stands_in()
    {
        AddTroops(FormationKind.Ranged, FormationKind.Infantry, FormationKind.Cavalry);

        await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"), ("все", "All"));

        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Number_beyond_the_kind_is_looked_for_among_the_groups()
    {
        AddTroops(FormationKind.Infantry, FormationKind.Infantry, FormationKind.Infantry, FormationKind.Ranged, FormationKind.Cavalry);

        (await Obey(("первые лучники", "Ranged1"), ("пятые", ""))).Should().Equal(4, 5);
        (await Obey(("пятая группа", "Group5"), ("первые лучники", "Ranged1"), ("пятые", ""))).Should().Equal(5, 4);
        _messages.Should().Equal("Group5: no such troops under your command");
    }

    [Fact]
    public async Task Missing_troop_leaves_the_other_parts_of_the_phrase()
    {
        AddTroops(FormationKind.Ranged);

        (await Obey(("первые лучники", "Ranged1"), ("вторые", "Ranged2"))).Should().Equal(1);
        _messages.Should().Equal("Ranged2: no such troops under your command");
    }

    [Fact]
    public async Task Description_shows_what_may_stand_in() =>
        (await Understand(Answer(("первые лучники", "Ranged1"), ("вторые", "Ranged2")))).Describe()
            .Should().Be("Ranged1: Charge; Ranged2 or Group2: Charge");

    [Theory]
    [InlineData("все, кроме 6-й группы", "Group6")]
    [InlineData("Всем, кроме шестого отряда", "Group6")]
    [InlineData("все кроме 2-го отряда", "Group2")]
    [InlineData("все, кроме группы номер шесть", "Group6")]
    [InlineData("все, кроме первой и второй групп", "Group1, Group2")]
    [InlineData("все, кроме групп 1 и 2", "Group1, Group2")]
    [InlineData("все, кроме вторых лучников", "Ranged2")]
    [InlineData("все, кроме второй пехоты", "Infantry2")]
    [InlineData("все, кроме второй группы лучников", "Ranged2")]
    [InlineData("все, кроме первого и третьего отрядов конницы", "Cavalry1, Cavalry3")]
    [InlineData("все, кроме пехоты и второй группы", "Infantry, Group2")]
    [InlineData("все отряды, кроме второй группы", "Group2")]
    public async Task Lost_exception_is_taken_from_the_words_of_the_player(string to, string expected)
    {
        foreach (var (formations, except) in new[] { ("All", ""), ("", ""), ("All", "Group8"), ("All", "HorseArcher4"), ("Group6", ""), ("All", expected) })
        {
            var group = (await Understand(AnswerExcept(to, formations, except))).Groups.Single();

            string.Join(", ", group.Except).Should().Be(expected, "the model answered \"{0}\" except \"{1}\"", formations, except);
            string.Join(", ", group.Formations).Should().Match(named => named == "All" || named == "");
        }
    }

    [Theory]
    [InlineData("все, кроме третьей", "Group3")]
    [InlineData("все, кроме первого и второго", "Group1, Group2")]
    public async Task Exception_named_with_a_number_alone_is_a_group(string to, string expected) =>
        string.Join(", ", (await Understand(AnswerExcept(to, "All", ""))).Groups.Single().Except).Should().Be(expected);

    [Theory]
    [InlineData("все, кроме второй группы", "Group2")]
    [InlineData("все, кроме лучников", "")]
    [InlineData("все, кроме тех, что слева", "")]
    [InlineData("все, кроме второй", "Infantry2")]
    [InlineData("все", "Group2")]
    public async Task Other_exceptions_stay_as_the_model_understood_them(string to, string except) =>
        string.Join(", ", (await Understand(AnswerExcept(to, "All", except))).Groups.Single().Except).Should().Be(except);

    [Fact]
    public async Task Spared_group_gets_no_order()
    {
        AddTroops(FormationKind.Infantry, FormationKind.Ranged, FormationKind.Cavalry);

        new PlanExecutor(_field, _messages.Add).Start(await Understand(AnswerExcept("все, кроме 2-й группы", "All", "")), null, 0);

        Obeyed().Should().Equal(1, 3);
    }

    [Theory]
    [InlineData("все, кроме десятой группы", "")]
    [InlineData("все, кроме 10-й группы", "Group1")]
    [InlineData("все, кроме пятых лучников", "")]
    public async Task Exception_that_does_not_exist_gives_a_message_and_no_orders(string to, string except)
    {
        AddEveryTroop();

        new PlanExecutor(_field, _messages.Add).Start(await Understand(AnswerExcept(to, "All", except)), null, 0);

        _field.Orders.Should().BeEmpty("the player wanted to spare somebody");
        _messages.Should().Equal($"\"{to}\": there is no such troop");
    }

    [Theory]
    [InlineData("Ranged1")]
    [InlineData("Ranged")]
    public async Task Number_alone_is_unclear_after_a_number_within_a_kind(string archers) =>
        (await Formations(("первые лучники", archers), ("вторая", ""))).Should().Equal(
            new[] { "Ranged1", "" },
            "it may be the second group as well as the second archers");

    [Theory]
    [InlineData("", "")]
    [InlineData("пехота", "Infantry")]
    [InlineData("пехота", "")]
    [InlineData("лучники и конница", "Ranged")]
    [InlineData("командиры", "")]
    [InlineData("отряд", "")]
    [InlineData("две группы", "")]
    [InlineData("группа лучников", "Ranged")]
    [InlineData("первыми рыцари", "Cavalry")]
    [InlineData("первой пехота", "Infantry")]
    [InlineData("первой", "")]
    [InlineData("сначала лучники", "Ranged")]
    [InlineData("вторая группа и те, что слева", "")]
    [InlineData("вторая группа", "Group2")]
    [InlineData("вторая группа и лучники", "Group2")]
    [InlineData("вторая", "Ranged")]
    [InlineData("их вторая группа", "Cavalry")]
    public async Task Other_addresses_stay_as_the_model_understood_them(string to, string formations) =>
        (await Formations((to, formations))).Should().Equal(formations);

    [Theory]
    [MemberData(nameof(ExamplesForTheModel))]
    public async Task Examples_for_the_model_stay_as_they_are(string answer)
    {
        var expected = JArray.Parse(answer).Select(group => string.Join(", ", group["who"]!.Values<string>()));

        (await Formations(answer)).Should().Equal(expected);
    }

    [Fact]
    public async Task Answer_without_the_words_of_the_player_is_accepted() =>
        (await Formations("""{"groups":[{"formations":["Group1"],"steps":[{"order":"Charge"}]},{"to":null,"formations":[],"steps":[{"order":"Charge"}]}]}"""))
            .Should().Equal("Group1", "");

    [Theory]
    [InlineData("Десятая группа", "Group1")]
    [InlineData("десятая группа", "")]
    [InlineData("девятый отряд", "Group8")]
    [InlineData("группа 9", "")]
    [InlineData("группа номер 12", "Group2")]
    [InlineData("10-я группа", "Group1")]
    [InlineData("одиннадцатая группа", "Group1")]
    [InlineData("группа двадцать", "Group2")]
    [InlineData("двадцать первая группа", "Group1")]
    [InlineData("пятые лучники", "Ranged")]
    [InlineData("десятый отряд пехоты", "Infantry1")]
    [InlineData("первая и десятая группы", "Group1")]
    public async Task Number_that_does_not_exist_gives_a_message_and_no_orders(string to, string formations)
    {
        AddEveryTroop();
        var plan = await Understand(Answer((to, formations)));

        new PlanExecutor(_field, _messages.Add).Start(plan, null, 0);

        _field.Orders.Should().BeEmpty();
        _messages.Should().Equal($"\"{to}\": there is no such troop");
        plan.Describe().Should().Be($"\"{to}\": Charge");
    }

    [Fact]
    public async Task Implied_number_that_does_not_exist_gives_a_message()
    {
        AddEveryTroop();

        (await Obey(("первые лучники", "Ranged1"), ("десятые", "Ranged1"))).Should().Equal(2);
        _messages.Should().Equal("\"десятые\": there is no such troop");
    }

    [Fact]
    public async Task Troops_named_next_to_a_wrong_number_still_get_their_orders()
    {
        AddEveryTroop();
        var plan = await Understand(Answer(("десятая группа", "Group1"), ("конница", "Cavalry")));

        new PlanExecutor(_field, _messages.Add).Start(plan, null, 0);

        _field.Orders.Should().ContainSingle().Which.Troops.Single().Kind.Should().Be(FormationKind.Cavalry);
        _messages.Should().ContainSingle();
    }

    [Fact]
    public void Answer_without_empty_fields_and_repeated_words_means_the_same()
    {
        const string phrase = "Вторая группа, отступаем, стена щитов, когда враг будет в 50 метрах, все в атаку.";
        const string full = """{"isOrder":true,"groups":[{"to":"Вторая группа","formations":["Cavalry2"],"steps":[{"said":"отступаем","waitFor":null,"order":"Retreat"},{"said":"стена щитов","waitFor":null,"order":"ArrangementCloseOrder"}]},{"to":"","formations":[],"steps":[{"said":"все в атаку","waitFor":{"event":"EnemyWithin","meters":50},"order":"Charge"}]}]}""";
        const string shorter = """{"groups":[{"to":"Вторая группа","formations":["Cavalry2"],"steps":[{"order":"Retreat"},{"order":"ArrangementCloseOrder"}]},{"steps":[{"waitFor":{"event":"EnemyWithin","meters":50},"order":"Charge"}]}]}""";

        var plan = QwenClient.ReadPlan(shorter, phrase, null);

        plan.Describe().Should().Be(QwenClient.ReadPlan(full, phrase, null).Describe()).And.Contain(": FallBack");
        plan.Groups[1].IsForEveryone.Should().BeTrue();
    }

    private static string Answer(params (string To, string Formations)[] groups) =>
        new JObject
        {
            ["isOrder"] = true,
            ["groups"] = new JArray(groups.Select(group => new JObject
            {
                ["to"] = group.To,
                ["formations"] = new JArray(group.Formations.Split(new[] { ", " }, System.StringSplitOptions.RemoveEmptyEntries)),
                ["steps"] = new JArray(new JObject { ["said"] = "в атаку", ["order"] = "Charge" })
            }))
        }.ToString();

    private static string AnswerExcept(string to, string formations, string except)
    {
        var answer = JObject.Parse(Answer((to, formations)));
        answer["groups"]![0]!["except"] = new JArray(except.Split(new[] { ", " }, System.StringSplitOptions.RemoveEmptyEntries));
        return answer.ToString();
    }

    private async Task<IEnumerable<int>> Obey(params (string To, string Formations)[] groups)
    {
        _field.Orders.Clear();
        new PlanExecutor(_field, _messages.Add).Start(await Understand(Answer(groups)), null, 0);
        return Obeyed();
    }

    private IEnumerable<int> Obeyed() => _field.Orders.SelectMany(order => order.Troops).Select(troop => troop.Number).ToList();

    private void AddEveryTroop() => AddTroops(FormationKind.Infantry, FormationKind.Ranged, FormationKind.Cavalry, FormationKind.HorseArcher);

    private void AddTroops(params FormationKind[] kinds) =>
        _field.Own.AddRange(kinds.Select((kind, index) => new FakeTroop(kind, index * 50, 0) { Number = index + 1 }));

    private Task<IEnumerable<string>> Formations(params (string To, string Formations)[] groups) => Formations(Answer(groups));

    private async Task<IEnumerable<string>> Formations(string answer) =>
        (await Understand(answer)).Groups.Select(group => string.Join(", ", group.Formations));

    private async Task<VoicePlan> Understand(string answer)
    {
        _models.QwenAnswer = answer;
        var result = await _models.Interpreter.InterpretOrderAsync("the phrase", "the phrase", null, CancellationToken.None);
        result.Problem.Should().BeNull();
        return result.Meaning!;
    }
}
