using System;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PressedOrdersTests
{
    private const string TroopOnly = """{"isOrder":false,"awaitsOrder":true,"groups":[]}""";

    private readonly FakeModels _models = new() { QwenAnswer = """{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]}]}""" };
    private readonly PressedOrders _orders;
    private TimeSpan _now;

    public PressedOrdersTests() => _orders = new PressedOrders(_models.Interpreter, () => _now);

    [Theory]
    [InlineData(5, "Ranged1: FireAtWill")]
    [InlineData(5.1, "All: FireAtWill")]
    public async Task Order_may_be_said_with_the_next_press(double pause, string order)
    {
        (await Hear("Первые лучники…", 0))!.Problem.Should().Be("say the order");

        (await Hear("Огонь!", 1 + pause))!.Meaning!.Describe().Should().Be(order);
    }

    [Fact]
    public async Task Order_after_another_order_stands_alone()
    {
        await Hear("Лучники, огонь.", 0);

        (await Hear("Стоять.", 2))!.Meaning!.Describe().Should().Be("All: StandYourGround");
    }

    [Theory]
    [InlineData(true, "Те, кто у тарана, отойти за пехоту.")]
    [InlineData(false, "Отойти за пехоту.")]
    public async Task Second_press_waits_until_the_model_answers_about_the_first(bool isTroopOnly, string question)
    {
        var answer = new TaskCompletionSource<string>();
        _models.QwenSays(answer.Task);
        var first = Hear("Те, кто у тарана.", 0);
        await Eventually.IsTrue(() => _models.QwenRequests == 1);
        var second = Hear("Отойти за пехоту.", 2);
        await Eventually.IsTrue(() => _models.UnusedTranscripts == 0);

        answer.SetResult(isTroopOnly ? TroopOnly : _models.QwenAnswer!);

        (await first)!.IsUnfinished.Should().Be(isTroopOnly);
        (await second)!.Meaning.Should().NotBeNull();
        _models.LastQuestion.Should().Be(question);
    }

    [Fact]
    public async Task Player_who_pressed_the_key_is_told_that_it_was_no_order()
    {
        await Hear("Первые лучники.", 0);
        _models.QwenSays("""{"isOrder":false,"groups":[]}""");

        (await Hear("Чайник вскипел.", 2))!.Meaning!.Groups.Should().BeEmpty();
    }

    private Task<Interpretation<VoicePlan>?> Hear(string transcript, double startsAt)
    {
        _models.Hears(transcript);
        var speech = new Utterance(new byte[SpeechFormat.BytesPerSecond]);
        _now = TimeSpan.FromSeconds(startsAt) + speech.Duration;
        return _orders.HearAsync(speech, null, CancellationToken.None);
    }
}
