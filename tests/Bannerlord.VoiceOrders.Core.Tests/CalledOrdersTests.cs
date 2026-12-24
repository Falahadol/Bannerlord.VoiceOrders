using System;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class CalledOrdersTests
{
    private readonly FakeModels _models = new() { QwenAnswer = """{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]}]}""" };
    private readonly CalledOrders _orders;

    public CalledOrdersTests() => _orders = new CalledOrders(_models.Interpreter, new Keyword("Приказ"));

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
        var first = _orders.HearAsync(Phrase(0), CancellationToken.None);
        var second = Hear("Конница, атакуйте врага.", 2);
        SpinWait.SpinUntil(() => _models.UnusedTranscripts < 2, TimeSpan.FromSeconds(10));
        await Task.Delay(100);
        _models.UnusedTranscripts.Should().Be(1, "the second phrase waits for the first one");

        keyword.SetResult("Приказ.");

        (await first)!.Meaning.Should().BeNull();
        (await second)!.Meaning.Should().NotBeNull();
    }

    [Fact]
    public async Task Unavailable_whisper_is_reported_once()
    {
        (await HearFailure(0))!.Problem.Should().Be("Whisper failed: connection refused");
        (await HearFailure(2)).Should().BeNull("the player may be just talking");
        (await Hear("Ну и ну.", 4)).Should().BeNull();

        (await HearFailure(6)).Should().NotBeNull("it worked in between");
    }

    private Task<Interpretation<VoicePlan>?> Hear(string transcript, double startsAt, TimeSpan? voice = null)
    {
        _models.Hears(transcript);
        return _orders.HearAsync(Phrase(startsAt, voice), CancellationToken.None);
    }

    private Task<Interpretation<VoicePlan>?> HearFailure(double startsAt)
    {
        _models.WhisperFails();
        return _orders.HearAsync(Phrase(startsAt), CancellationToken.None);
    }

    private static SpokenPhrase Phrase(double startsAt, TimeSpan? voice = null) =>
        new(new Utterance(new byte[SpeechFormat.BytesPerSecond]), TimeSpan.FromSeconds(startsAt), TimeSpan.FromSeconds(startsAt + 1), voice ?? TimeSpan.FromSeconds(1));
}
