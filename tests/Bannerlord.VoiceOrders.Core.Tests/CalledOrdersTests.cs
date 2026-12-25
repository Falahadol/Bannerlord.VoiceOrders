using System;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class CalledOrdersTests
{
    private const string TroopOnly = """{"isOrder":false,"awaitsOrder":true,"groups":[]}""";
    private const string NoOrder = """{"isOrder":false,"groups":[]}""";

    private readonly FakeModels _models = new() { QwenAnswer = """{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]}]}""" };
    private CalledOrders _orders;

    public CalledOrdersTests() => _orders = new CalledOrders(_models.Interpreter, new Keyword("Приказ"), MicrophoneMode.Keyword);

    [Fact]
    public async Task Order_after_the_keyword_is_understood()
    {
        var order = await Hear("Приказ, конница, атакуйте врага.", 0);

        order!.Phrase.Should().Be("Приказ, конница, атакуйте врага.");
        order.Meaning!.Describe().Should().Be("Cavalry: Charge");
        _models.LastQuestion.Should().Be("Конница, атакуйте врага.");
    }

    [Fact]
    public async Task Simple_order_needs_no_model()
    {
        _models.QwenAnswer = null;

        (await Hear("Приказ, пехота, стоять.", 0))!.Meaning!.Describe().Should().Be("Infantry: StandYourGround");

        await Hear("Приказ.", 5);
        (await Hear("Огонь!", 7))!.Meaning!.Describe().Should().Be("All: FireAtWill");
        _models.QwenRequests.Should().Be(0);
    }

    [Theory]
    [InlineData("Конница, атакуйте врага.")]
    [InlineData("Он приказал отступать.")]
    [InlineData("")]
    public async Task Speech_without_the_keyword_is_ignored(string phrase)
    {
        (await Hear(phrase, 0)).Should().BeNull();

        _models.QwenRequests.Should().Be(0);
    }

    [Theory]
    [InlineData("Конница, атакуйте врага.", "Cavalry: Charge", 1)]
    [InlineData("Приказ, конница, атакуйте врага.", "Cavalry: Charge", 1)]
    [InlineData("Пехота, стоять.", "Infantry: StandYourGround", 0)]
    public async Task Always_on_microphone_needs_no_keyword(string phrase, string plan, int questions)
    {
        KeepMicrophoneOn();

        var order = await Hear(phrase, 0);

        order!.Meaning!.Describe().Should().Be(plan);
        order.IsTalk.Should().BeFalse();
        _models.QwenRequests.Should().Be(questions);
    }

    [Fact]
    public async Task Talk_near_the_always_on_microphone_is_told_from_a_called_mistake()
    {
        KeepMicrophoneOn();
        _models.QwenAnswer = NoOrder;

        (await Hear("Чайник вскипел.", 0))!.IsTalk.Should().BeTrue();
        (await Hear("Приказ, чайник вскипел.", 5))!.IsTalk.Should().BeFalse("the player asked for an order and waits for an answer");
    }

    [Fact]
    public async Task Troop_named_without_the_keyword_waits_for_its_order()
    {
        KeepMicrophoneOn();

        (await Hear("Первые лучники…", 0))!.Problem.Should().Be("say the order");

        (await Hear("Огонь!", 3))!.Meaning!.Describe().Should().Be("Ranged1: FireAtWill");
    }

    [Fact]
    public async Task Fragment_without_the_keyword_is_ignored()
    {
        KeepMicrophoneOn();

        (await Hear("Фех.", 0, CalledOrders.LongestFragmentVoice)).Should().BeNull();

        _models.QwenRequests.Should().Be(0);
    }

    [Fact]
    public async Task Silent_model_is_reported_once_to_the_always_on_microphone()
    {
        KeepMicrophoneOn();
        _models.QwenAnswer = null;

        (await Hear("Конница, атакуйте врага.", 0))!.Problem.Should().NotBeNull();
        (await Hear("Чайник вскипел.", 6)).Should().BeNull();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(5.1, false)]
    public async Task Order_may_follow_the_keyword_after_a_pause(double pause, bool isOrder)
    {
        (await Hear("Приказ.", 0))!.Problem.Should().Be("say the order");

        var order = await Hear("Конница, атакуйте врага.", 1 + pause);

        (order?.Meaning is not null).Should().Be(isOrder);
        _models.QwenRequests.Should().Be(isOrder ? 1 : 0);
    }

    [Fact]
    public async Task Only_one_phrase_is_awaited()
    {
        await Hear("Приказ.", 0);
        await Hear("Конница, атакуйте врага.", 2);

        (await Hear("Ну и ну.", 4)).Should().BeNull();
    }

    [Fact]
    public async Task Keyword_repeated_after_a_pause_waits_anew()
    {
        await Hear("Приказ.", 0);
        await Hear("Приказ.", 4);

        (await Hear("Конница, атакуйте врага.", 9))!.Meaning.Should().NotBeNull();
        _models.LastQuestion.Should().Be("Конница, атакуйте врага.");
    }

    [Fact]
    public async Task Noise_after_the_keyword_does_not_replace_the_order()
    {
        await Hear("Приказ.", 0);
        await Hear("", 2);

        (await Hear("Конница, атакуйте врага.", 4))!.Meaning.Should().NotBeNull();
    }

    [Theory]
    [InlineData("Субтитры создавал DimaTorzok")]
    [InlineData("Продолжение следует...")]
    public async Task Invention_of_whisper_is_not_the_awaited_order(string invention)
    {
        await Hear("Приказ.", 0);

        (await Hear(invention, 2)).Should().BeNull();
        _models.QwenRequests.Should().Be(0);

        (await Hear("Конница, атакуйте врага.", 4))!.Meaning.Should().NotBeNull("the keyword still waits for the order");
    }

    [Theory]
    [InlineData("Пихать.")]
    [InlineData("Фех.")]
    [InlineData("Лучше.")]
    [InlineData("Поехали.")]
    public async Task Fragment_that_is_no_known_order_is_not_the_awaited_one(string fragment)
    {
        await Hear("Приказ.", 0);

        (await Hear(fragment, 2, CalledOrders.LongestFragmentVoice)).Should().BeNull();
        _models.QwenRequests.Should().Be(0);

        (await Hear("Конница, атакуйте врага.", 4))!.Meaning.Should().NotBeNull("the keyword still waits for the order");
    }

    [Theory]
    [InlineData("Огонь.")]
    [InlineData("Клин.")]
    [InlineData("Стой.")]
    [InlineData("Щиты.")]
    public async Task Known_order_may_be_as_short_as_a_fragment(string order)
    {
        await Hear("Приказ.", 0);

        (await Hear(order, 2, CalledOrders.LongestFragmentVoice))!.Meaning.Should().NotBeNull();
    }

    [Fact]
    public async Task Troop_named_as_fast_as_a_fragment_still_gets_the_order()
    {
        await Hear("Приказ.", 0);

        (await Hear("Пехота.", 2, CalledOrders.LongestFragmentVoice))!.Problem.Should().Be("say the order");

        (await Hear("В атаку!", 4))!.Meaning!.Describe().Should().Be("Infantry: Charge", "the others were not called");
    }

    [Fact]
    public async Task Unknown_phrase_longer_than_a_fragment_is_the_awaited_order()
    {
        await Hear("Приказ.", 0);

        (await Hear("На холм.", 2, CalledOrders.LongestFragmentVoice + TimeSpan.FromMilliseconds(20)))!.Meaning.Should().NotBeNull();
        _models.QwenRequests.Should().Be(1);
    }

    [Fact]
    public async Task Keyword_may_be_said_as_fast_as_a_fragment()
    {
        (await Hear("Приказ.", 0, CalledOrders.LongestFragmentVoice))!.Problem.Should().Be("say the order");
        (await Hear("Конница, атакуйте врага.", 2))!.Meaning.Should().NotBeNull();
    }

    [Fact]
    public async Task Fragment_does_not_prolong_the_wait()
    {
        await Hear("Приказ.", 0);
        await Hear("Фех.", 4, CalledOrders.LongestFragmentVoice);

        (await Hear("Конница, атакуйте врага.", 6.1)).Should().BeNull();
    }

    [Fact]
    public async Task Invention_does_not_prolong_the_wait()
    {
        await Hear("Приказ.", 0);
        await Hear("Продолжение следует...", 4);

        (await Hear("Конница, атакуйте врага.", 6.1)).Should().BeNull();
    }

    [Fact]
    public async Task Invention_glued_to_the_keyword_is_not_an_order()
    {
        (await Hear("Приказ. Продолжение следует...", 0))!.Problem.Should().Be("say the order");

        (await Hear("Конница, атакуйте врага.", 3))!.Meaning.Should().NotBeNull();
        _models.QwenRequests.Should().Be(1);
    }

    [Fact]
    public async Task Phrases_are_examined_in_the_order_they_were_said()
    {
        var keyword = new TaskCompletionSource<string>();
        _models.Hears(() => keyword.Task);
        var first = _orders.HearAsync(Phrase(0), null, CancellationToken.None);
        var second = Hear("Конница, атакуйте врага.", 2);
        await Eventually.IsTrue(() => _models.UnusedTranscripts < 2);
        await Task.Delay(100);
        _models.UnusedTranscripts.Should().Be(1, "the second phrase waits for the first one");

        keyword.SetResult("Приказ.");

        (await first)!.Meaning.Should().BeNull();
        (await second)!.Meaning.Should().NotBeNull();
    }

    [Fact]
    public async Task Order_may_follow_the_troop_after_a_pause()
    {
        var troop = await Hear("Приказ, первые лучники…", 0);
        troop!.Problem.Should().Be("say the order");
        troop.IsUnfinished.Should().BeTrue();
        _models.QwenRequests.Should().Be(0);

        (await Hear("Огонь!", 3))!.Meaning!.Describe().Should().Be("Ranged1: FireAtWill");
        _models.QwenRequests.Should().Be(0, "the whole is a simple order");
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(5.1, false)]
    public async Task Both_halves_are_shown_to_the_model_as_one_phrase(double pause, bool isContinued)
    {
        await Hear("Приказ, первые лучники…", 0);

        var order = await Hear("Отойти за пехоту.", 1 + pause);

        (order is not null).Should().Be(isContinued);
        _models.QwenRequests.Should().Be(isContinued ? 1 : 0);
        if (isContinued)
        {
            _models.LastQuestion.Should().Be("Первые лучники, отойти за пехоту.");
        }
    }

    [Fact]
    public async Task Model_may_recognize_the_troop_without_an_order()
    {
        _models.QwenSays(TroopOnly);
        (await Hear("Приказ, те, кто у тарана.", 0))!.Problem.Should().Be("say the order");

        (await Hear("За пехоту.", 3))!.Meaning.Should().NotBeNull();

        _models.LastQuestion.Should().Be("Те, кто у тарана, за пехоту.");
    }

    [Fact]
    public async Task Talk_after_the_troop_is_forgotten_silently()
    {
        await Hear("Приказ, первые лучники.", 0);
        _models.QwenSays(NoOrder);

        (await Hear("Чайник вскипел.", 2)).Should().BeNull();
        (await Hear("Отойти за пехоту.", 4)).Should().BeNull("only one phrase is awaited");
        _models.QwenRequests.Should().Be(1);
    }

    [Fact]
    public async Task Talk_after_the_keyword_alone_is_answered()
    {
        await Hear("Приказ.", 0);
        _models.QwenSays(NoOrder);

        (await Hear("Чайник вскипел.", 2))!.Meaning!.Groups.Should().BeEmpty("the player is told that it was no order");
    }

    [Fact]
    public async Task Order_with_the_keyword_replaces_the_troop_that_waits()
    {
        await Hear("Приказ, первые лучники.", 0);

        (await Hear("Приказ, стоять.", 2))!.Meaning!.Describe().Should().Be("All: StandYourGround");
        (await Hear("Огонь.", 4)).Should().BeNull();
    }

    [Theory]
    [InlineData("Приказ, конница.", "Cavalry: Charge")]
    [InlineData("Конница.", "Cavalry: Charge")]
    [InlineData("И конница.", "Ranged, Cavalry: Charge")]
    public async Task Another_troop_waits_anew(string second, string order)
    {
        await Hear("Приказ, лучники.", 0);
        (await Hear(second, 4))!.Problem.Should().Be("say the order");

        (await Hear("В атаку!", 9))!.Meaning!.Describe().Should().Be(order);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Second_half_may_be_said_before_the_model_answers_about_the_first(bool isTroopOnly)
    {
        var answer = new TaskCompletionSource<string>();
        _models.QwenSays(answer.Task);
        var first = Hear("Приказ, те, кто у тарана.", 0);
        var second = Hear("Отойти за пехоту.", 5.5);
        await Eventually.IsTrue(() => _models.UnusedTranscripts == 0);
        await Task.Delay(100);
        second.IsCompleted.Should().BeFalse("it is not known yet whether it continues the first phrase");

        answer.SetResult(isTroopOnly ? TroopOnly : _models.QwenAnswer!);

        (await first)!.IsUnfinished.Should().Be(isTroopOnly);
        (await second is not null).Should().Be(isTroopOnly);
        _models.QwenRequests.Should().Be(isTroopOnly ? 2 : 1);
    }

    [Fact]
    public async Task Slow_model_does_not_hold_an_order_with_the_keyword()
    {
        var answer = new TaskCompletionSource<string>();
        _models.QwenSays(answer.Task);
        var first = Hear("Приказ, те, кто у тарана.", 0);
        var talk = Hear("Чайник вскипел.", 2);

        (await Hear("Приказ, стоять.", 4))!.Meaning!.Describe().Should().Be("All: StandYourGround");

        answer.SetResult(NoOrder);
        (await first)!.Meaning!.Groups.Should().BeEmpty();
        (await talk).Should().BeNull();
    }

    [Fact]
    public async Task Failure_of_the_model_ends_the_wait()
    {
        _models.QwenAnswer = null;
        (await Hear("Приказ, те, кто у тарана.", 0))!.Problem.Should().StartWith("Qwen failed");

        (await Hear("Огонь.", 2)).Should().BeNull();
    }

    [Fact]
    public async Task Speech_transcribed_at_the_pause_is_not_sent_to_whisper_again()
    {
        var phrase = Phrase(0);
        var transcript = new TaskCompletionSource<string>();
        _models.Hears(() => transcript.Task);
        _models.Interpreter.StartTranscribing(phrase.Speech);
        (await Eventually.IsTrue(() => _models.UnusedTranscripts == 0)).Should().BeTrue();

        var order = _orders.HearAsync(phrase, null, CancellationToken.None);
        order.IsCompleted.Should().BeFalse();
        transcript.SetResult("Приказ, стоять.");

        (await order)!.Meaning!.Describe().Should().Be("All: StandYourGround");
    }

    [Fact]
    public async Task Transcription_started_early_does_not_outlive_the_battle()
    {
        var phrase = Phrase(0);
        _models.Hears(() => new TaskCompletionSource<string>().Task);
        _models.Interpreter.StartTranscribing(phrase.Speech);
        using var battle = new CancellationTokenSource();
        var order = _orders.HearAsync(phrase, null, battle.Token);

        battle.Cancel();

        await FluentActions.Awaiting(() => order).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Unavailable_whisper_is_reported_once()
    {
        (await HearFailure(0))!.Problem.Should().Be("Whisper failed: connection refused");
        (await HearFailure(2)).Should().BeNull("the player may be just talking");
        (await Hear("Ну и ну.", 4)).Should().BeNull();

        (await HearFailure(6)).Should().NotBeNull("it worked in between");
    }

    private void KeepMicrophoneOn() => _orders = new CalledOrders(_models.Interpreter, new Keyword("Приказ"), MicrophoneMode.AlwaysOn);

    private Task<Interpretation<VoicePlan>?> Hear(string transcript, double startsAt, TimeSpan? voice = null)
    {
        _models.Hears(transcript);
        return _orders.HearAsync(Phrase(startsAt, voice), null, CancellationToken.None);
    }

    private Task<Interpretation<VoicePlan>?> HearFailure(double startsAt)
    {
        _models.WhisperFails();
        return _orders.HearAsync(Phrase(startsAt), null, CancellationToken.None);
    }

    private static SpokenPhrase Phrase(double startsAt, TimeSpan? voice = null) =>
        new(new Utterance(new byte[SpeechFormat.BytesPerSecond]), TimeSpan.FromSeconds(startsAt), TimeSpan.FromSeconds(startsAt + 1), voice ?? TimeSpan.FromSeconds(1));
}
