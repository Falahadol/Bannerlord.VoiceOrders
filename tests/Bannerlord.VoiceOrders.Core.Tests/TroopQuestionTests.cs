using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Battle;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class TroopQuestionTests
{
    private const string Phrase = "Стрелки слева, прекратить огонь.";

    private readonly FakeModels _models = new();
    private readonly FakeBattlefield _field = new();

    public TroopQuestionTests()
    {
        Add(FormationKind.Infantry, 1, 0);
        Add(FormationKind.Ranged, 2, -50);
        Add(FormationKind.Ranged, 4, 50);
        _field.Enemies.Add(new FakeTroop(FormationKind.Infantry, 0, 300));
    }

    [Fact]
    public async Task Described_troop_is_found_among_those_of_its_kind()
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")), Chosen("Group2"));

        var order = await Interpret(Phrase);

        order.Meaning!.Describe().Should().Be("Group2: HoldFire");
        _models.LastQuestion.Should().Be("Отряды:\n2 — лучники, 50 чел., слева 50 м, стоит\n4 — лучники, 50 чел., справа 50 м, стоит\n\nПриказ: стрелки слева.");
    }

    [Fact]
    public async Task Only_the_question_and_the_schema_differ_from_the_first_request()
    {
        _models.QwenSays(Orders(Group("стрелки", "Ranged")));
        await Interpret(Phrase);
        var first = JObject.Parse(_models.LastQwenRequest);

        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")), Chosen("Group2"));
        await Interpret(Phrase);
        var second = JObject.Parse(_models.LastQwenRequest);

        second.SelectToken("messages[0]")!.ToString().Should().Be(first.SelectToken("messages[0]")!.ToString(), "the server has already read these rules");
        second.SelectToken("response_format.json_schema.schema.items.properties.who.items.enum")!.Values<string>()
            .Should().Equal("Group2", "Group4", "Ranged");
    }

    [Theory]
    [InlineData("стрелки", "Ranged", "the kind alone means all of them")]
    [InlineData("Эй, а лучники", "Ranged", "a call adds nothing to the name")]
    [InlineData("", "Ranged", "there is nothing to ask about")]
    [InlineData("вторые лучники", "Ranged2", "the number is already known")]
    [InlineData("отряд справа", "Group4", "the troop is already known")]
    [InlineData("пехота слева", "Infantry", "there is only one such troop")]
    [InlineData("конница слева", "Cavalry", "there are no such troops")]
    [InlineData("все, кто слева", "All", "it is not a kind")]
    [InlineData("лучники и пехота слева", "Ranged\",\"Infantry", "there is more than one kind")]
    public async Task Clear_address_is_not_asked_about(string to, string who, string because)
    {
        _models.QwenSays(Orders(Group(to, who)));

        var order = await Interpret(Phrase);

        _models.QwenRequests.Should().Be(1, because);
        order.TroopChoices.Should().BeEmpty();
    }

    [Theory]
    [InlineData("стрелки слева", "Ranged2", "it means the second archers, not the second troop")]
    [InlineData("стрелки слева", "Ranged4", "there are only two such troops")]
    [InlineData("отряд лучников слева", "Group1", "the first troop is infantry")]
    [InlineData("стрелки слева", "Group7", "there is no such troop")]
    public async Task Invented_number_is_asked_about(string to, string who, string because)
    {
        _models.QwenSays(Orders(Group(to, who)), Chosen("Group2"));

        var order = await Interpret(Phrase);

        order.Meaning!.Describe().Should().Be("Group2: HoldFire", because);
        _models.QwenRequests.Should().Be(2);
    }

    [Theory]
    [InlineData("Ranged2")]
    [InlineData("Ranged4")]
    [InlineData("Group1")]
    public async Task Invented_number_is_dropped_even_when_no_troop_is_chosen(string who)
    {
        _models.QwenSays(Orders(Group("стрелки слева", who)), Chosen("Ranged"));
        (await Interpret(Phrase)).Meaning!.Describe().Should().Be("Ranged: HoldFire");

        _models.QwenSays(Orders(Group("стрелки слева", who)));
        (await Interpret(Phrase)).Meaning!.Describe().Should().Be("Ranged: HoldFire", "the server has failed");

        _models.QwenSays(Orders(Group("стрелки слева", who)));
        _models.QwenHangs();
        (await Interpret(Phrase)).Meaning!.Describe().Should().Be("Ranged: HoldFire", "the server is late");
    }

    [Theory]
    [InlineData("пехота слева", "Infantry3", "Infantry", "there is only one such troop")]
    [InlineData("пехота слева", "Group2", "Infantry", "there is only one such troop")]
    [InlineData("лучники", "Ranged1", "Ranged", "the kind alone means all of them")]
    [InlineData("конница слева", "Group2", "Cavalry", "archers must not obey instead")]
    public async Task Invented_number_is_dropped_without_a_question(string to, string who, string expected, string because)
    {
        _models.QwenSays(Orders(Group(to, who)));

        (await Interpret(Phrase)).Meaning!.Describe().Should().Be($"{expected}: HoldFire", because);
        _models.QwenRequests.Should().Be(1);
    }

    [Theory]
    [InlineData("вторые лучники слева", "Ranged2")]
    [InlineData("лучники из второго отряда", "Ranged2")]
    [InlineData("лучники номер два", "Ranged2")]
    [InlineData("2-я группа лучников слева", "Ranged2")]
    [InlineData("пехота из третьей группы", "Group4")]
    [InlineData("лучники справа", "Group4")]
    [InlineData("те, кто справа", "Group4")]
    [InlineData("пехота и лучники справа", "Group4")]
    [InlineData("", "Ranged2")]
    public async Task Number_that_may_be_right_is_kept(string to, string who)
    {
        _models.QwenSays(Orders(Group(to, who)));

        (await Interpret(Phrase)).Meaning!.Describe().Should().Be($"{who}: HoldFire");
        _models.QwenRequests.Should().Be(1);
    }

    [Theory]
    [InlineData("первые лучники", "Ranged1", "вторые", "Ranged", "Ranged1: HoldFire; Ranged2 or Group2: HoldFire")]
    [InlineData("первая группа", "Group1", "вторая", "Ranged2", "Group1: HoldFire; Group2: HoldFire")]
    public async Task Number_that_follows_from_the_words_before_is_kept(string first, string firstWho, string second, string secondWho, string expected)
    {
        _models.QwenSays(Orders(Group(first, firstWho), Group(second, secondWho)));

        (await Interpret(Phrase)).Meaning!.Describe().Should().Be(expected);
        _models.QwenRequests.Should().Be(1);
    }

    [Fact]
    public async Task Horse_archers_are_not_taken_for_archers()
    {
        Add(FormationKind.HorseArcher, 5, -80);
        Add(FormationKind.HorseArcher, 6, 80);
        _models.QwenSays(Orders(Group("конные лучники слева", "Group2")), Chosen("Group5"));

        (await Interpret(Phrase)).Meaning!.Describe().Should().Be("Group5: HoldFire");
    }

    [Fact]
    public async Task Nothing_is_asked_without_a_report()
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")));

        var order = await _models.Interpreter.InterpretOrderAsync(Phrase, Phrase, null, CancellationToken.None);

        order.Meaning!.Describe().Should().Be("Ranged: HoldFire");
        _models.QwenRequests.Should().Be(1);
    }

    [Theory]
    [InlineData("""[{"to":"стрелки слева","who":["Ranged"],"do":[]}]""")]
    [InlineData("""[{"to":"стрелки слева","who":["Group1"],"do":[]}]""")]
    [InlineData("""[{"to":"стрелки слева","who":[],"do":[]}]""")]
    [InlineData("""{"who":"Group2"}""")]
    [InlineData("[{\"to\":\"стрел")]
    [InlineData("")]
    public async Task Order_goes_to_the_whole_kind_when_no_troop_is_chosen(string answer)
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")), answer);

        var order = await Interpret(Phrase);

        order.Problem.Should().BeNull();
        order.Meaning!.Describe().Should().Be("Ranged: HoldFire");
    }

    [Fact]
    public async Task Order_is_not_lost_when_the_server_fails()
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")));

        var order = await Interpret(Phrase);

        order.Meaning!.Describe().Should().Be("Ranged: HoldFire");
        order.TroopChoices.Single().Problem.Should().Be("Qwen failed: out of memory");
    }

    [Fact]
    public async Task Order_does_not_wait_long_for_the_choice()
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")));
        _models.QwenHangs();
        var clock = Stopwatch.StartNew();

        var order = await Interpret(Phrase);

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
        order.Meaning!.Describe().Should().Be("Ranged: HoldFire");
        order.TroopChoices.Single().Problem.Should().Be("Qwen did not answer within 1.5 s");
    }

    [Fact]
    public async Task Cancelled_order_is_not_carried_out_by_the_whole_kind()
    {
        _models.QwenSays(Orders(Group("стрелки слева", "Ranged")));
        _models.QwenHangs();
        using var cancellation = new CancellationTokenSource();
        var order = _models.Interpreter.InterpretOrderAsync(Phrase, Phrase, Report(), cancellation.Token);
        (await Eventually.IsTrue(() => _models.QwenRequests == 2)).Should().BeTrue();

        cancellation.Cancel();

        await order.Invoking(async cancelled => await cancelled).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Every_described_troop_is_asked_about_in_turn()
    {
        _models.QwenSays(
            Orders(Group("стрелки слева", "Ranged"), Group("пехота", "Infantry"), Group("стрелки справа", "Ranged")),
            Chosen("Group2"),
            Chosen("Group4"));

        var order = await Interpret(Phrase);

        order.Meaning!.Describe().Should().Be("Group2: HoldFire; Infantry: HoldFire; Group4: HoldFire");
        _models.QwenRequests.Should().Be(3);
    }

    [Fact]
    public async Task Choice_is_written_in_the_journal()
    {
        var now = TimeSpan.Zero;
        var models = new FakeModels(() => now);
        var answer = new TaskCompletionSource<string>();
        models.QwenSays(Orders(Group("стрелки слева", "Ranged"), Group("стрелки справа", "Ranged")));
        models.QwenSays(answer.Task);
        var interpretation = models.Interpreter.InterpretOrderAsync(Phrase, Phrase, Report(), CancellationToken.None);
        (await Eventually.IsTrue(() => models.QwenRequests == 2)).Should().BeTrue();
        now += TimeSpan.FromSeconds(0.25);
        answer.SetResult(Chosen("Group2"));
        var order = await interpretation;
        var notDone = new List<string>();
        var every = new List<string>();
        var journal = new OrderJournal(notDone.Add, every.Add, () => default);

        journal.Heard(order, new SpeechTiming(default, default, () => default));
        journal.NotDone(order, "reason");
        journal.Write();

        const string choices = "\twhich troop: стрелки слева -> Group2, 0.25 s\twhich troop: стрелки справа -> Qwen failed: out of memory, 0.00 s\tplan: Group2: HoldFire; Ranged: HoldFire\t";
        every.Should().ContainSingle().Which.Should().Contain(choices).And.Contain("Qwen 0.00 s", "the time of the second question is written apart");
        notDone.Should().ContainSingle().Which.Should().Contain(choices);
    }

    private static string Orders(params string[] groups) => $"[{string.Join(",", groups)}]";

    private static string Group(string to, string who) => $$"""{"to":"{{to}}","who":["{{who}}"],"do":[{"wait":null,"do":"HoldFire"}]}""";

    private static string Chosen(string troop) => $$"""[{"to":"стрелки","who":["{{troop}}"],"do":[]}]""";

    private void Add(FormationKind kind, int number, float x) => _field.Own.Add(new FakeTroop(kind, x, 0) { Number = number });

    private BattleReport Report() => BattleReport.Of(_field, new Viewpoint(new FieldVector(0, 0), FakeTroop.North));

    private Task<Interpretation<VoicePlan>> Interpret(string phrase) =>
        _models.Interpreter.InterpretOrderAsync(phrase, phrase, Report(), CancellationToken.None);
}
