using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class SpokenTalkTests : IDisposable
{
    private static readonly TalkOption Work = Option("hero_give_issue", "Есть работа?");
    private static readonly TalkOption Surrender = Option("player_is_leaving_surrender", "Мы сдаёмся.");
    private static readonly Utterance Speech = new(new byte[SpeechFormat.BytesPerSecond]);

    private readonly FakeModels _models = new() { QwenAnswer = Reply("Терпимо.") };
    private readonly List<string> _log = new();
    private readonly TalkJournal _journal;
    private readonly FakeLord _lord = new();
    private readonly List<string> _messages = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public SpokenTalkTests() => _journal = new TalkJournal(_log.Add, () => new DateTime(2026, 12, 25, 1, 2, 3));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task Next_meeting_starts_with_the_memory_of_the_last_one()
    {
        var known = new KnownMeetings();
        _lord.Memory = Open(known, 10);
        var talk = Start(false);
        Say(talk, "Дай мне коня.", 1);
        await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.");
        _lord.Outcomes.Enqueue("торг сорвался");
        Part(talk);

        _lord.Meet(Open(known, 13));
        talk.Tick(Seconds(2));
        _models.QwenAnswer = Reply("Опять ты.");
        Say(talk, "Это снова я.", 3);
        (await Reach(talk, () => _lord.Menu.LordLine == "Опять ты.", 3)).Should().BeTrue();

        _lord.Replies.Should().Equal("Терпимо.", "Опять ты.");
        _models.LastQuestion.Should().Contain("Прошлая встреча с игроком, 3 дн. назад:")
            .And.Contain("Игрок: Дай мне коня.").And.Contain("Ты: Терпимо.").And.Contain("Итог: торг сорвался");
    }

    [Fact]
    public async Task Named_answer_is_not_kept_in_memory()
    {
        var known = new KnownMeetings();
        _lord.Memory = Open(known, 10);
        var talk = Start(false);
        Say(talk, "Есть работа?", 1);
        (await Reach(talk, () => _lord.Menu.Chosen.Count > 0)).Should().BeTrue();
        Part(talk);

        known.Ids.Should().BeEmpty("a ready answer of the game is not a talk");
    }

    [Fact]
    public async Task Save_loaded_in_the_middle_of_an_answer_starts_from_a_clean_page()
    {
        var known = new KnownMeetings();
        var savedBefore = known.Ids;
        _lord.Memory = Open(known, 10);
        var talk = Start(false);
        Say(talk, "Дай мне коня.", 1);
        (await Reach(talk, () => _lord.Menu.LordLine == "Обдумывает ваши слова…")).Should().BeTrue();

        var loaded = new KnownMeetings(savedBefore);
        _lord.Meet(Open(loaded, 9));
        talk.Tick(Seconds(2));
        talk.Tick(Seconds(3));

        _lord.Menu.LordLine.Should().Be("Что вам угодно?", "the answer belongs to the abandoned campaign");
        loaded.Ids.Should().BeEmpty("the talk has not happened in the loaded save");
        Open(loaded, 9).Past.DescribeLast().Should().BeEmpty();

        _models.QwenAnswer = Reply("Кто ты?");
        Say(talk, "Здравствуй.", 4);
        (await Reach(talk, () => _lord.Menu.LordLine == "Кто ты?", 4)).Should().BeTrue();
        _models.LastQuestion.Should().NotContain("коня");
    }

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

        talk.Hear(Speech, Timing(Seconds(4)));

        _lord.Menu.Chosen.Should().BeEmpty();
        _models.Hears("Да.");
        talk.Hear(Speech, Timing(Seconds(6)));
        (await Reach(talk, () => _lord.Menu.Chosen.Count > 0, 7)).Should().BeTrue();
    }

    [Fact]
    public async Task Broken_server_is_reported_once_when_the_microphone_is_always_on()
    {
        var talk = Start(true);
        for (var second = 1; second <= 3; second++)
        {
            _models.WhisperFails();
            talk.Hear(Speech, Timing(Seconds(second)));
            (await Eventually.IsTrue(() => _models.UnusedTranscripts == 0)).Should().BeTrue("the next speech must not take this transcript");
        }

        _models.Hears("Как дела?");
        talk.Hear(Speech, Timing(Seconds(4)));

        (await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.")).Should().BeTrue();
        _messages.Should().HaveCount(2).And.Contain(message => message.StartsWith("Whisper failed"));
    }

    [Fact]
    public async Task Talk_is_written_down_with_the_choice_but_without_the_reply()
    {
        var talk = Start(true);
        Say(talk, "Как дела?", 1);
        await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.");
        _models.QwenAnswer = """{"toLord":true,"asks":"сдаюсь","action":2,"reply":"","mood":0}""";
        Say(talk, "Твоя взяла.", 2);
        await Reach(talk, () => _lord.Menu.LordLine.EndsWith("Решено?"), 2);
        Say(talk, "Да.", 3);
        await Reach(talk, () => _lord.Menu.Chosen.Count > 0, 3);

        _log.Should().Equal(
            "2026-12-25 01:02:03\tlord\theard: Как дела?\toutcome: the lord replies\tspeech 2.00 s, end of speech 1.00 s, Whisper 0.00 s, Qwen 0.00 s, total 1.00 s",
            "2026-12-25 01:02:03\tlord\theard: Твоя взяла.\toutcome: asks to confirm \"Мы сдаёмся.\"\tspeech 2.00 s, end of speech 1.00 s, Whisper 0.00 s, Qwen 0.00 s, total 1.00 s",
            "2026-12-25 01:02:03\tlord\theard: Да.\toutcome: agreed\tspeech 2.00 s, end of speech 1.00 s, Whisper 0.00 s, Qwen -, total 1.00 s");
    }

    [Theory]
    [InlineData(true, "-")]
    [InlineData(false, "Чайник вскипел.")]
    public async Task Failure_does_not_reveal_talk_that_may_be_about_something_else(bool isHandsFree, string heard)
    {
        _models.QwenAnswer = "oops";
        var talk = Start(isHandsFree);
        Say(talk, "Чайник вскипел.", 1);

        (await Reach(talk, () => _log.Count > 0)).Should().BeTrue();

        _log.Should().ContainSingle().Which.Should().StartWith($"2026-12-25 01:02:03\tlord\theard: {heard}\toutcome: Qwen gave an unreadable answer");
    }

    [Fact]
    public async Task Phrase_interrupted_by_the_next_one_is_still_known_to_the_lord()
    {
        var talk = SpokenTalk.HandsFree(_lord, _models.Interpreter, new Keyword("приказ"), MicrophoneMode.AlwaysOn, _messages.Add, _journal);
        talk.Tick(TimeSpan.Zero);
        _models.QwenHangs();
        Say(talk, "Я слышал про осаду.", 1);
        await Reach(talk, () => _models.QwenRequests == 1);

        Say(talk, "Кто победил?", 2);

        (await Reach(talk, () => _lord.Menu.LordLine == "Терпимо.", 2)).Should().BeTrue();
        _models.LastQuestion.Should().Contain("Игрок: Я слышал про осаду.");
    }

    private static string Reply(string text) =>
        new JObject { ["toLord"] = true, ["asks"] = "", ["action"] = 0, ["reply"] = text, ["mood"] = 0 }.ToString();

    private static TalkOption Option(string id, string text) => new(id, new AnswerOption(text, true, ""));

    private static SpeechTiming Timing(TimeSpan startedAt) => new(startedAt, startedAt + Seconds(2), () => startedAt + Seconds(3));

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    private static Task<bool> Reach(SpokenTalk talk, Func<bool> condition, double now = 1) => Eventually.IsTrue(() =>
    {
        talk.Tick(Seconds(now));
        return condition();
    });

    private SpokenTalk Start(bool isHandsFree)
    {
        var talk = isHandsFree
            ? SpokenTalk.HandsFree(_lord, _models.Interpreter, new Keyword("приказ"), MicrophoneMode.Keyword, _messages.Add, _journal)
            : SpokenTalk.WithTalkKey(_lord, _models.Interpreter, _messages.Add, _journal);
        talk.Tick(TimeSpan.Zero);
        return talk;
    }

    private LordMemory Open(KnownMeetings known, double today) => new(new MeetingArchive(_folder), known, "lord_1_1", today, _messages.Add);

    private void Part(SpokenTalk talk)
    {
        talk.Tick(Seconds(1));
        _lord.Partner = null;
        talk.Tick(Seconds(1));
    }

    private void Say(SpokenTalk talk, string phrase, double startedAt)
    {
        _models.Hears(phrase);
        talk.Hear(Speech, Timing(Seconds(startedAt)));
    }

    private sealed class FakeLord : IConversationLord
    {
        public FakeTalkMenu Menu { get; private set; } = new(Work, Surrender);

        public LordMemory? Memory { get; set; }

        public Queue<string> Outcomes { get; } = new();

        public object? Partner { get; set; } = "лорд";

        public int FactsRead { get; private set; }

        public int StatesRead { get; private set; }

        public void Meet(LordMemory memory)
        {
            Partner = new object();
            Memory = memory;
            Menu = new FakeTalkMenu(Work, Surrender);
        }

        public LordMemory? OpenMemory() => Memory;

        public string? TakeOutcome() => Outcomes.Count > 0 ? Outcomes.Dequeue() : null;

        public List<string> Replies { get; } = new();

        public void OnReplied(string reply) => Replies.Add(reply);

        public ITalkMenu? FindMenu() => Menu.IsOpen ? Menu : null;

        public IReadOnlyList<string> ReadNames() => new[] { "Дертерт", "Раганвад" };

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
