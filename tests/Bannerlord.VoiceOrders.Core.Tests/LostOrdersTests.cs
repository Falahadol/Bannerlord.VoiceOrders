using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class LostOrdersTests
{
    private const string Phrase = "Первые лучники, стреляйте, вторые пусть стоят.";

    private readonly FakeModels _models = new();

    [Fact]
    public async Task Lost_order_is_asked_for_again()
    {
        _models.QwenSays(
            Answer(Group("первые лучники", "Ranged1", "FireAtWill"), Group("вторые", "Ranged2")),
            Answer(Group("первые лучники", "Ranged1", "HoldFire"), Group("вторые", "Ranged2", "StandYourGround")));

        var order = await Interpret(Phrase);

        order.Meaning!.Describe().Should().StartWith("Ranged1: FireAtWill; Ranged2", "only the lost order is taken from the second answer").And.EndWith(": StandYourGround");
        _models.QwenRequests.Should().Be(2);
    }

    [Fact]
    public async Task Second_request_differs_only_in_the_demand_for_orders()
    {
        _models.QwenSays(Answer(Group("пехота", "Infantry", "Charge")));
        await Interpret(Phrase);
        var first = JObject.Parse(_models.LastQwenRequest);

        _models.QwenSays(Answer(Group("вторые", "Ranged2")), Answer(Group("вторые", "Ranged2", "StandYourGround")));
        await Interpret(Phrase);
        var second = JObject.Parse(_models.LastQwenRequest);

        OrderLists(first).Should().NotBeEmpty().And.OnlyContain(orders => (int)orders["minItems"]! == 0);
        OrderLists(second).Should().NotBeEmpty().And.OnlyContain(orders => (int)orders["minItems"]! == 1);
        OrderLists(second).ForEach(orders => orders["minItems"] = 0);
        JToken.DeepEquals(first, second).Should().BeTrue();
    }

    [Theory]
    [InlineData("Конница пусть стоит, где стоит.", "конница", "Cavalry")]
    [InlineData("Пусть третья группа побудет на месте.", "третья группа", "Group3")]
    [InlineData("Те, кто справа, пусть подождут.", "те, кто справа", "Group3")]
    public async Task Only_troop_gets_its_lost_order(string phrase, string to, string who)
    {
        _models.QwenSays(Answer(Group(to, who)), Answer(Group(to, who, "StandYourGround")));

        var order = await Interpret(phrase);

        order.IsUnfinished.Should().BeFalse();
        order.Meaning!.Describe().Should().Be($"{who}: StandYourGround");
    }

    [Theory]
    [InlineData("Те, кто справа.", "те, кто справа")]
    [InlineData("Эй, вы, лучники слева…", "лучники слева")]
    [InlineData("Ну, пусть лучники слева…", "лучники слева")]
    [InlineData("А теперь отряд, который сзади.", "отряд, который сзади")]
    public async Task Troop_that_is_only_named_waits_for_its_order(string phrase, string to)
    {
        _models.QwenSays(Answer(Group(to, "Group2")));

        var order = await Interpret(phrase);

        order.IsUnfinished.Should().BeTrue();
        _models.QwenRequests.Should().Be(1);
    }

    [Fact]
    public async Task Several_troops_that_are_only_named_wait_for_their_order()
    {
        _models.QwenSays(Answer(Group("те, кто справа", "Group2"), Group("те, кто слева", "Group3")));

        (await Interpret("Те, кто справа, и те, кто слева.")).IsUnfinished.Should().BeTrue();
        _models.QwenRequests.Should().Be(1);
    }

    [Theory]
    [InlineData("Пехота, бегом в атаку, лучники слева…", "лучники слева", "Ranged", "the words belong to the infantry")]
    [InlineData("Пехота, бегом в атаку, сейчас дверь открою.", "сейчас, дверь открою", "", "no troop is named")]
    [InlineData("Пехота, бегом в атаку, стрелки стоят.", "лучники", "Ranged", "it is not clear which words are the name")]
    public async Task Order_is_not_demanded_without_a_reason(string phrase, string to, string who, string because)
    {
        _models.QwenSays(Answer(Group("пехота", "Infantry", "Charge"), Group(to, who)));

        (await Interpret(phrase)).Meaning!.Describe().Should().Be("Infantry: Charge");
        _models.QwenRequests.Should().Be(1, because);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"to\":\"вто")]
    [InlineData("""[{"to":"вторые","who":[],"do":[{"wait":null,"do":"Charge"}]}]""")]
    [InlineData("""[{"to":"третьи","who":["Ranged3"],"do":[{"wait":null,"do":"Charge"}]}]""")]
    public async Task First_answer_stays_when_the_second_does_not_help(string answer)
    {
        _models.QwenSays(Answer(Group("первые лучники", "Ranged1", "FireAtWill"), Group("вторые", "Ranged2")), answer);

        var order = await Interpret(Phrase);

        order.Problem.Should().BeNull();
        order.Meaning!.Describe().Should().Be("Ranged1: FireAtWill");
    }

    [Fact]
    public async Task First_answer_stays_when_the_server_fails_or_is_late()
    {
        _models.QwenSays(Answer(Group("первые лучники", "Ranged1", "FireAtWill"), Group("вторые", "Ranged2")));
        (await Interpret(Phrase)).Meaning!.Describe().Should().Be("Ranged1: FireAtWill");

        _models.QwenSays(Answer(Group("вторые", "Ranged2")));
        _models.QwenHangs();
        var late = await Interpret(Phrase);

        late.IsUnfinished.Should().BeTrue();
        late.RestoredOrders!.Problem.Should().Be("Qwen did not answer within 1.5 s");
    }

    [Theory]
    [InlineData("Стрелки, цельтесь в их конницу.", """{"wait":null,"do":"ShootAt","obj":"Catapult"}""", "FireAtWill")]
    [InlineData("Стрелки, цельтесь по их лучникам.", """{"wait":null,"do":"ShootAt","obj":"Ram"},{"wait":null,"do":"ShootAt","obj":"Gate"}""", "FireAtWill")]
    [InlineData("Стрелки, бейте кого хотите.", """{"wait":null,"do":"ShootAt"}""", "FireAtWill")]
    [InlineData("Стрелки, цельтесь в их конницу через минуту.", """{"wait":{"Elapsed":60},"do":"ShootAt","obj":"Catapult"}""", "FireAtWill (after 60 s)")]
    public async Task Invented_machine_is_not_shot_at(string phrase, string steps, string expected)
    {
        _models.QwenSays(Orders("стрелки", "Ranged", steps));

        (await Interpret(phrase)).Meaning!.Describe().Should().Be($"Ranged: {expected}");
    }

    [Theory]
    [InlineData("Стрелки, цельтесь по этой катапульте врага.", "Ranged", "Catapult")]
    [InlineData("Стрелки, снимите тех, кто толкает таран.", "Ranged", "Ram")]
    [InlineData("Стрелки, бейте по их осадной машине.", "Ranged", "SiegeEngine")]
    [InlineData("Цельтесь в их конницу.", "", "Catapult")]
    public async Task Named_machine_and_own_guns_are_left_alone(string phrase, string who, string machine)
    {
        _models.QwenSays(Orders("стрелки", who, $$"""{"wait":null,"do":"ShootAt","obj":"{{machine}}"}"""));

        (await Interpret(phrase)).Meaning!.Describe().Should().EndWith($"ShootAt ({machine})");
    }

    [Fact]
    public async Task Corrections_are_written_in_the_journal()
    {
        _models.QwenSays(
            Answer(Group("стрелки", "Ranged", "ShootAt"), Group("конница", "Cavalry")),
            Answer(Group("стрелки", "Ranged", "ShootAt"), Group("конница", "Cavalry", "StandYourGround")));
        var order = await Interpret("Стрелки, цельтесь в их пехоту, конница пусть постоит.");
        var every = new List<string>();
        var journal = new OrderJournal(_ => { }, every.Add, () => default);

        journal.Heard(order, new SpeechTiming(default, default, () => default));
        journal.Write();

        every.Should().ContainSingle().Which.Should().Contain(
            "\tasked for the order: конница -> Cavalry: StandYourGround, 0.00 s\tno machine named: стрелки: ShootAt -> FireAtWill\tplan: Ranged: FireAtWill; Cavalry: StandYourGround\t");
    }

    private static List<JObject> OrderLists(JObject request) =>
        request.SelectTokens("response_format.json_schema.schema..do").OfType<JObject>().Where(orders => (string?)orders["type"] == "array").ToList();

    private static string Answer(params string[] groups) => $"[{string.Join(",", groups)}]";

    private static string Orders(string to, string who, string steps) =>
        $$"""[{"to":"{{to}}","who":[{{(who.Length > 0 ? $"\"{who}\"" : "")}}],"do":[{{steps}}] }]""";

    private static string Group(string to, string who, string? order = null) =>
        $$"""{"to":"{{to}}","who":[{{(who.Length > 0 ? $"\"{who}\"" : "")}}],"do":[{{(order is null ? "" : $"{{\"wait\":null,\"do\":\"{order}\"}}")}}] }""";

    private Task<Interpretation<VoicePlan>> Interpret(string phrase) => _models.Interpreter.InterpretOrderAsync(phrase, phrase, null, CancellationToken.None);
}
