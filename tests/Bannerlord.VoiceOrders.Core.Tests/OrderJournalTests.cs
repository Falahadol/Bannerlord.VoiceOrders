using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Execution;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class OrderJournalTests
{
    private const string NoCavalryFirst = """{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]},{"formations":["Infantry"],"steps":[{"order":"Charge"}]}]}""";

    private readonly FakeModels _models;
    private readonly FakeBattlefield _field = new();
    private readonly List<string> _lines = new();
    private readonly List<string> _log = new();
    private readonly OrderJournal _journal;
    private readonly PlanExecutor _executor;
    private TimeSpan _now;

    public OrderJournalTests()
    {
        _models = new FakeModels(() => _now);
        _journal = new OrderJournal(_lines.Add, _log.Add, () => new DateTime(2026, 12, 24, 9, 5, 7));
        _executor = new PlanExecutor(_field, _ => { });
        _field.Own.Add(new FakeTroop(FormationKind.Infantry, 0, 0));
        _field.Enemies.Add(new FakeTroop(FormationKind.Infantry, 0, 300));
    }

    [Fact]
    public async Task Skipped_part_is_written_with_the_phrase_the_answer_and_the_reason()
    {
        await Order("Конница и пехота, вперёд на врага.", NoCavalryFirst);

        _lines.Should().Equal($"2026-12-24 09:05:07\theard: Конница и пехота, вперёд на врага.\tQwen: {NoCavalryFirst}\tplan: Cavalry: Charge; Infantry: Charge\tnot done: Cavalry: no such troops under your command");
    }

    [Fact]
    public async Task Order_carried_out_in_full_is_not_written()
    {
        await Order("Пехота, вперёд на врага.", """{"groups":[{"formations":["Infantry"],"steps":[{"order":"Charge"}]}]}""");

        _lines.Should().BeEmpty();
    }

    [Fact]
    public async Task Order_that_concerns_nobody_is_written()
    {
        await Order("Кроме пехоты, все в бой.", """{"groups":[{"formations":["All"],"except":["Infantry"],"steps":[{"order":"Charge"}]}]}""");

        _lines.Should().ContainSingle().Which.Should().EndWith("not done: All except Infantry: nobody is left for this order");
    }

    [Fact]
    public async Task Part_skipped_later_is_written_under_its_own_order()
    {
        await Order("Пехота, через пять секунд бейте конницу.", """{"groups":[{"formations":["Infantry"],"steps":[{"order":"Charge","target":{"side":"Enemy","formation":"Cavalry"},"waitFor":{"event":"Elapsed","seconds":5}}]}]}""");
        _lines.Should().BeEmpty("nothing is skipped yet");

        _executor.Tick(6);
        _journal.Write();

        _lines.Should().ContainSingle().Which.Should().Contain("heard: Пехота, через пять секунд бейте конницу.").And.EndWith("not done: Infantry: the enemy has no Cavalry");
        _log.Should().Equal("2026-12-24 09:05:07\tlater\theard: Пехота, через пять секунд бейте конницу.\tnot done: Infantry: the enemy has no Cavalry");
    }

    [Fact]
    public async Task Order_understood_without_the_model_has_no_answer_of_it()
    {
        await Order("Конница, стоять.", null);

        _models.QwenRequests.Should().Be(0);
        _lines.Should().ContainSingle().Which.Should().Contain("\tQwen: -\t");
    }

    [Fact]
    public async Task Speech_that_whisper_did_not_hear_is_not_written()
    {
        _models.WhisperFails();
        Fail(await Interpret());
        _models.Hears("");
        Fail(await Interpret());

        _lines.Should().BeEmpty("there is nothing to learn from");
    }

    [Fact]
    public async Task Order_takes_one_line_whatever_the_model_answers()
    {
        _models.Hears("Копайте ров.");
        _models.QwenAnswer = "{\r\n\t\"groups\":\n[]}";

        var order = await Interpret();
        _journal.NotDone(order, "this is\nnot an order");
        _journal.NotDone(order, "twice");
        _journal.NotDone(order, "twice");
        _journal.Write();
        _journal.Write();

        _lines.Should().Equal("2026-12-24 09:05:07\theard: Копайте ров.\tQwen: { \"groups\": []}\tplan: none\tnot done: this is not an order; twice");
    }

    [Fact]
    public async Task Every_order_is_written_with_its_outcome_and_durations()
    {
        _field.Own.Add(new FakeTroop(FormationKind.Cavalry, 50, 0) { Number = 4 });
        _field.Own.Add(new FakeTroop(FormationKind.Cavalry, 80, 0) { Number = 3 });
        _now = Seconds(11.8);
        var timing = new SpeechTiming(Seconds(9), Seconds(11), () => _now);
        _models.Hears(() =>
        {
            _now += Seconds(0.25);
            return Task.FromResult("Конница и лекари, вперёд на врага.");
        });
        var answer = new TaskCompletionSource<string>();
        _models.QwenSays(answer.Task);
        var interpretation = Interpret();
        (await Eventually.IsTrue(() => _models.QwenRequests == 1)).Should().BeTrue();
        _now += Seconds(3);
        answer.SetResult("""{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]},{"formations":["Group7"],"steps":[{"order":"Charge"}]}]}""");
        var order = await interpretation;
        _now += Seconds(0.05);

        _journal.Heard(order, timing);
        _executor.Start(order.Meaning!, null, 0, null, reason => _journal.NotDone(order, reason), troops => _journal.Given(order, troops));
        _journal.Write();

        _log.Should().Equal("2026-12-24 09:05:07\torder\theard: Конница и лекари, вперёд на врага.\tunderstood by: Qwen\tplan: Cavalry: Charge; Group7: Charge\tgiven to: Cavalry -> 3, 4\tnot done: Group7: no such troops under your command\tspeech 2.00 s, end of speech 0.80 s, Whisper 0.25 s, Qwen 3.00 s, total 4.10 s");
    }

    [Theory]
    [InlineData("Пехота, стоять.", "dictionary\tplan: Infantry: StandYourGround\tgiven to: -\tnot done: -")]
    [InlineData("Первые лучники…", "dictionary\tplan: none\tgiven to: -\tnot done: say the order")]
    [InlineData("", "-\tplan: none\tgiven to: -\tnot done: no speech was heard")]
    public async Task Order_that_did_not_need_the_model_has_no_time_of_it(string phrase, string outcome)
    {
        _models.Hears(phrase);
        var order = await Interpret();

        _journal.Heard(order, new SpeechTiming(default, default, () => default));
        if (order.Problem is { } problem)
        {
            _journal.NotDone(order, problem);
        }

        _journal.Write();

        _log.Should().ContainSingle().Which.Should().Contain($"understood by: {outcome}\tspeech").And.Contain("Qwen -, total");
        _lines.Should().BeEmpty();
    }

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    private Task<Interpretation<VoicePlan>> Interpret() =>
        _models.Interpreter.InterpretOrderAsync(new Utterance(new byte[SpeechFormat.BytesPerSecond]), null, CancellationToken.None);

    private void Fail(Interpretation<VoicePlan> order)
    {
        _journal.NotDone(order, order.Problem!);
        _journal.Write();
    }

    private async Task Order(string phrase, string? answer)
    {
        _models.Hears(phrase);
        _models.QwenAnswer = answer;
        var order = await Interpret();
        _executor.Start(order.Meaning!, null, 0, null, reason => _journal.NotDone(order, reason));
        _journal.Write();
    }
}
