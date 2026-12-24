using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpokenAnswerTests
{
    private const string Changed = "the answers have changed, nothing was chosen";
    private static readonly Utterance Speech = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly FakeMenu _menu = new(
        new AnswerOption("Есть ли у вас <a style=\"Link\"><b>работа</b></a>?", true, ""),
        new AnswerOption("Я хочу присягнуть.", false, "Нужен <b>второй</b>\nуровень клана."),
        new AnswerOption("Отдай замок.", false, ""),
        new AnswerOption("Мне пора идти.", true, ""));

    private readonly List<Question> _questions = new();
    private readonly List<string> _messages = new();
    private readonly SpokenAnswer _answer;
    private int _questionCount;

    public SpokenAnswerTests() => _answer = new SpokenAnswer(Interpret, _messages.Add);

    [Fact]
    public async Task Chooses_the_matching_answer_once()
    {
        (await Hear()).Understand("бывай", AnswerChoice.Of(3));

        await TickUntilReported();
        _answer.Tick();

        _menu.Chosen.Should().Equal(3);
        _messages.Should().Equal("heard \"бывай\"", "answering \"Мне пора идти.\"");
    }

    [Fact]
    public async Task Asks_about_the_answers_without_markup()
    {
        (await Hear()).Answers.Should().Equal("Есть ли у вас работа?", "Я хочу присягнуть.", "Отдай замок.", "Мне пора идти.");
    }

    [Fact]
    public async Task Waits_for_the_model()
    {
        await Hear();

        _answer.Tick();

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Chooses_nothing_when_nothing_matches()
    {
        (await Hear()).Understand("какая сегодня погода", AnswerChoice.None);

        await TickUntilReported();

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().Equal("heard \"какая сегодня погода\"", "no answer matches");
    }

    [Theory]
    [InlineData(1, "\"Я хочу присягнуть.\" is unavailable: Нужен второй уровень клана.")]
    [InlineData(2, "\"Отдай замок.\" is unavailable")]
    public async Task Explains_why_a_greyed_out_answer_is_not_chosen(int index, string explanation)
    {
        (await Hear()).Understand("фраза", AnswerChoice.Of(index));

        await TickUntilReported();

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().Equal("heard \"фраза\"", explanation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Drops_the_choice_when_the_answers_change_meanwhile(bool isModelReady)
    {
        var question = await Hear();
        if (isModelReady)
        {
            question.Understand("бывай", AnswerChoice.Of(3));
        }

        _menu.IsOpen = false;
        _answer.Tick();
        question.Understand("бывай", AnswerChoice.Of(3));
        _menu.IsOpen = true;
        _answer.Tick();

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().Equal(Changed);
        question.Cancellation.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void Does_not_ask_when_the_answers_changed_during_the_speech()
    {
        _menu.IsOpen = false;

        _answer.Hear(Speech, _menu);
        _answer.Tick();

        _questions.Should().BeEmpty();
        _messages.Should().Equal(Changed);
    }

    [Fact]
    public async Task Newer_speech_replaces_the_older_one()
    {
        var older = await Hear();
        var newer = await Hear();
        older.Understand("есть работа?", AnswerChoice.Of(0));
        _answer.Tick();
        newer.Understand("бывай", AnswerChoice.Of(3));

        await TickUntilReported();

        _menu.Chosen.Should().Equal(3);
        older.Cancellation.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public async Task Reports_a_problem_of_the_model()
    {
        (await Hear()).Result.SetResult(Interpretation<AnswerChoice>.Failed("бывай", "Qwen failed: connection refused"));

        await TickUntilReported();

        _menu.Chosen.Should().BeEmpty();
        _messages.Should().Equal("heard \"бывай\"", "Qwen failed: connection refused");
    }

    [Fact]
    public async Task Reports_an_unexpected_failure()
    {
        (await Hear()).Result.SetException(new InvalidOperationException("broken"));

        await TickUntilReported();

        _messages.Should().Equal("unexpected failure: broken");
    }

    private async Task<Question> Hear()
    {
        var count = _questions.Count;
        _answer.Hear(Speech, _menu);
        (await Eventually.IsTrue(() => Volatile.Read(ref _questionCount) > count)).Should().BeTrue();
        return _questions[count];
    }

    private async Task TickUntilReported() =>
        (await Eventually.IsTrue(() =>
        {
            _answer.Tick();
            return _messages.Count > 0;
        })).Should().BeTrue();

    private Task<Interpretation<AnswerChoice>?> Interpret(Utterance utterance, IReadOnlyList<string> answers, CancellationToken cancellation)
    {
        var question = new Question(answers, cancellation);
        _questions.Add(question);
        Interlocked.Increment(ref _questionCount);
        return question.Result.Task;
    }

    private sealed class Question
    {
        public Question(IReadOnlyList<string> answers, CancellationToken cancellation)
        {
            Answers = answers;
            Cancellation = cancellation;
        }

        public IReadOnlyList<string> Answers { get; }

        public CancellationToken Cancellation { get; }

        public TaskCompletionSource<Interpretation<AnswerChoice>?> Result { get; } = new();

        public void Understand(string phrase, AnswerChoice choice) => Result.TrySetResult(Interpretation<AnswerChoice>.Understood(phrase, choice));
    }
}
