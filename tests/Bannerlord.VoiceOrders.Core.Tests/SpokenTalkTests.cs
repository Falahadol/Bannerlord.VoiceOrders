using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpokenTalkTests
{
    private static readonly TalkOption Work = Option("hero_give_issue", "Есть работа?");
    private static readonly TalkOption Surrender = Option("player_is_leaving_surrender", "Мы сдаёмся.");
    private static readonly Utterance Speech = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly FakeModels _models = new() { QwenAnswer = Reply("Терпимо.") };
    private readonly FakeLord _lord = new();
    private readonly List<string> _messages = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lord_answers_free_speech(bool isHandsFree)
    {
        var talk = Start(isHandsFree);

        Say(talk, "Как дела?", 1);

        (await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.")).Should().BeTrue();
        _messages.Should().Equal("heard \"Как дела?\"");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Named_answer_is_chosen_without_the_model(bool isHandsFree)
    {
        var talk = Start(isHandsFree);

        Say(talk, "Второе.", 1);

        (await Reach(talk, () => _lord.Menu.Chosen.Count > 0)).Should().BeTrue();
        _lord.Menu.Chosen.Should().Equal(Surrender);
        _models.QwenRequests.Should().Be(0);
    }

    [Fact]
    public async Task Facts_are_read_once_and_the_state_every_time()
    {
        var talk = Start(false);
        Say(talk, "Как дела?", 1);
        await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.");
        _models.QwenAnswer = Reply("Устал.");
        Say(talk, "А почему?", 2);
        await Reach(talk, () => _lord.Menu.LordLine == "Устал.");

        (_lord.FactsRead, _lord.StatesRead).Should().Be((1, 2));

        _lord.Partner = null;
        talk.Tick(Seconds(3));
        talk.CanTalk.Should().BeFalse();
        _lord.Partner = "другой лорд";
        talk.Tick(Seconds(4));
        Say(talk, "Привет.", 5);
        await Reach(talk, () => _lord.FactsRead == 2);

        _lord.FactsRead.Should().Be(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Yes_said_before_the_lord_asked_agrees_to_nothing(bool isHandsFree)
    {
        var talk = Start(isHandsFree);
        _models.QwenAnswer = """{"toLord":true,"asks":"сдаюсь","action":2,"reply":"","mood":0}""";
        Say(talk, "Твоя взяла.", 1);
        (await Reach(talk, () => _lord.Menu.LordLine.EndsWith("Решено?"), 5)).Should().BeTrue();

        talk.Hear(Speech, Seconds(4));

        _lord.Menu.Chosen.Should().BeEmpty();
        _models.Hears("Да.");
        talk.Hear(Speech, Seconds(6));
        (await Reach(talk, () => _lord.Menu.Chosen.Count > 0, 7)).Should().BeTrue();
    }

    [Fact]
    public async Task Broken_server_is_reported_once_when_the_microphone_is_always_on()
    {
        var talk = Start(true);
        for (var second = 1; second <= 3; second++)
        {
            _models.WhisperFails();
            talk.Hear(Speech, Seconds(second));
        }

        _models.Hears("Как дела?");
        talk.Hear(Speech, Seconds(4));

        (await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.")).Should().BeTrue();
        _messages.Should().HaveCount(2).And.Contain(message => message.StartsWith("Whisper failed"));
    }

    private static string Reply(string text) =>
        new JObject { ["toLord"] = true, ["asks"] = "", ["action"] = 0, ["reply"] = text, ["mood"] = 0 }.ToString();

    private static TalkOption Option(string id, string text) => new(id, new AnswerOption(text, true, ""));

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    private static Task<bool> Reach(SpokenTalk talk, Func<bool> condition, double now = 1) => Eventually.IsTrue(() =>
    {
        talk.Tick(Seconds(now));
        return condition();
    });

    private SpokenTalk Start(bool isHandsFree)
    {
        var talk = isHandsFree
            ? SpokenTalk.HandsFree(_lord, _models.Interpreter, new Keyword("приказ"), _messages.Add)
            : SpokenTalk.WithTalkKey(_lord, _models.Interpreter, _messages.Add);
        talk.Tick(TimeSpan.Zero);
        return talk;
    }

    private void Say(SpokenTalk talk, string phrase, double startedAt)
    {
        _models.Hears(phrase);
        talk.Hear(Speech, Seconds(startedAt));
    }

    private sealed class FakeLord : IConversationLord
    {
        public FakeTalkMenu Menu { get; } = new(Work, Surrender);

        public object? Partner { get; set; } = "лорд";

        public int FactsRead { get; private set; }

        public int StatesRead { get; private set; }

        public ITalkMenu? FindMenu() => Menu.IsOpen ? Menu : null;

        public LordFacts ReadFacts()
        {
            FactsRead++;
            return new LordFacts { Name = "Дертерт" };
        }

        public LordState ReadState()
        {
            StatesRead++;
            return new LordState();
        }
    }
}
