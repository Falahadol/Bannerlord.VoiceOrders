using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class HandsFreeAnswersTests
{
    private const string NoAnswer = """{"option":0}""";
    private const string Farewell = """{"option":2}""";

    private readonly FakeModels _models = new() { QwenAnswer = Farewell };
    private readonly FakeMenu _menu = Menu();
    private readonly List<string> _messages = new();
    private readonly HandsFreeAnswers _answers;

    public HandsFreeAnswersTests()
    {
        _answers = new HandsFreeAnswers(_models.Interpreter, new Keyword("приказ"), _messages.Add);
        Tick(_menu, 10);
    }

    [Fact]
    public async Task Answer_needs_no_keyword()
    {
        Say("Ладно, бывай.", 11);

        await TickUntilReported(2);

        _menu.Chosen.Should().Equal(1);
        _models.LastQuestion.Should().EndWith("Фраза игрока: «Ладно, бывай.»");
        _messages.Should().Equal("heard \"Ладно, бывай.\"", "answering \"Прощай.\"");
    }

    [Fact]
    public async Task Keyword_said_by_habit_is_dropped()
    {
        Say("Приказ, ладно, бывай.", 11);

        await TickUntilReported(2);

        _menu.Chosen.Should().Equal(1);
        _models.LastQuestion.Should().EndWith("Фраза игрока: «Ладно, бывай.»");
    }

    [Theory]
    [InlineData("Второй.")]
    [InlineData("Приказ, вариант два.")]
    public async Task Answer_can_be_called_by_its_number_without_the_model(string phrase)
    {
        Say(phrase, 11);

        await TickUntilReported(2);

        _menu.Chosen.Should().Equal(1);
        _models.QwenRequests.Should().Be(0);
    }

    [Theory]
    [InlineData("Поставь чайник, пожалуйста.")]
    [InlineData("Мам, я играю, потом поем.")]
    [InlineData("Приказ, пехота, стена щитов.")]
    public async Task Talk_that_matches_no_answer_chooses_nothing(string talk)
    {
        _models.QwenAnswer = NoAnswer;
        Say(talk, 11);

        await TickUntilReported(2);

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().Equal($"heard \"{talk}\"", "no answer matches");
    }

    [Fact]
    public async Task Answer_is_chosen_after_any_amount_of_talk()
    {
        _models.QwenAnswer = NoAnswer;
        for (var i = 0; i < 5; i++)
        {
            Say("Поставь чайник, пожалуйста.", 11 + i);
        }

        await TickUntilReported(10);
        _menu.Chosen.Should().BeEmpty();

        _models.QwenAnswer = Farewell;
        Say("Прощай.", 20);
        await TickUntilReported(12);

        _menu.Chosen.Should().Equal(1);
    }

    [Fact]
    public async Task Bare_keyword_chooses_nothing_and_does_not_ask_the_model()
    {
        Say("Приказ.", 11);

        await TickUntilReported(2);

        _menu.Chosen.Should().BeEmpty();
        _models.QwenRequests.Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Продолжение следует...")]
    [InlineData("Приказ. Продолжение следует...", 2)]
    public async Task Noise_never_reaches_the_model(string transcript, int messages = 0)
    {
        Say(transcript, 11);
        await Settle(_menu, 12);

        _menu.Chosen.Should().BeEmpty();
        _models.QwenRequests.Should().Be(0);
        _messages.Should().HaveCount(messages);
    }

    [Fact]
    public async Task Noise_is_ignored_silently()
    {
        Say("Субтитры создавал DimaTorzok", 11);
        Say("Прощай.", 12);

        await TickUntilReported(2);

        _messages.Should().Equal("heard \"Прощай.\"", "answering \"Прощай.\"");
    }

    [Fact]
    public async Task Later_talk_does_not_cancel_the_answer()
    {
        var transcript = new TaskCompletionSource<string>();
        _models.Hears(() => transcript.Task);
        Tick(_menu, 13, Phrase(11), Phrase(12));
        Tick(_menu, 14);
        transcript.SetResult("Прощай.");

        await TickUntilReported(2);

        _menu.Chosen.Should().Equal(1);
    }

    [Fact]
    public async Task Talk_after_the_chosen_answer_does_not_answer_the_next_question()
    {
        Say("Прощай.", 11);
        Tick(_menu, 13, Phrase(12));
        await TickUntilReported(2);

        var next = Menu();
        Tick(next, 14);
        await Settle(next, 15);

        next.Chosen.Should().BeEmpty();
        _messages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Speech_started_before_the_answers_appeared_is_not_an_answer()
    {
        var next = Menu();

        Tick(next, 20, Phrase(19.5));
        await Settle(next, 21);

        next.Chosen.Should().BeEmpty();
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Speech_is_ignored_when_there_are_no_answers()
    {
        Tick(null, 20, Phrase(21));
        await Settle(null, 22);

        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Same_problem_is_reported_once_in_a_row()
    {
        _models.QwenAnswer = null;
        Say("Прощай.", 11);
        await TickUntilReported(2);
        Say("Прощай.", 12);
        await Settle(_menu, 13);
        _messages.Should().Equal("heard \"Прощай.\"", "Qwen failed: out of memory");

        _models.QwenAnswer = Farewell;
        Say("Прощай.", 14);
        await TickUntilReported(4);

        _menu.Chosen.Should().Equal(1);
    }

    private static FakeMenu Menu() => new(new AnswerOption("Есть работа?", true, ""), new AnswerOption("Прощай.", true, ""));

    private static SpokenPhrase Phrase(double startsAt) =>
        new(new Utterance(new byte[SpeechFormat.BytesPerSecond]), TimeSpan.FromSeconds(startsAt), TimeSpan.FromSeconds(startsAt + 0.5), TimeSpan.FromSeconds(0.5));

    private void Say(string transcript, double startsAt)
    {
        _models.Hears(transcript);
        Tick(_menu, startsAt + 1, Phrase(startsAt));
    }

    private void Tick(IAnswerMenu? menu, double now, params SpokenPhrase[] heard) => _answers.Tick(menu, TimeSpan.FromSeconds(now), heard);

    private async Task Settle(IAnswerMenu? menu, double now)
    {
        for (var i = 0; i < 20; i++)
        {
            Tick(menu, now);
            await Task.Delay(5);
        }
    }

    private async Task TickUntilReported(int count) =>
        (await Eventually.IsTrue(() =>
        {
            Tick(_menu, 100);
            return _messages.Count >= count;
        })).Should().BeTrue(string.Join("; ", _messages.DefaultIfEmpty("nothing was reported")));
}
