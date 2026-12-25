using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class HandsFreeVoiceTests : IDisposable
{
    private const string Charge = """{"groups":[{"formations":["Cavalry"],"steps":[{"order":"Charge"}]}]}""";
    private static readonly byte[] Speech = Sound.Join(Sound.Vowel(0.5), Sound.Silence(1));

    private readonly GameBattle _battle = new();
    private readonly FakeModels _models = new() { QwenAnswer = Charge };
    private readonly List<string> _messages = new();
    private readonly List<string> _journal = new();
    private readonly List<string> _log = new();
    private readonly VoiceOrdersMissionBehavior _behavior;
    private readonly FakeLord _lord = new();
    private readonly MicrophoneSwitch _switch;
    private HandsFreeVoice _voice;
    private volatile FakeMicrophone? _microphone;
    private bool _isCharacterSpeaking;

    public HandsFreeVoiceTests()
    {
        GameLog.Shown += OnMessage;
        _battle.LetThePlayerCommand();
        _behavior = CreateBehavior();
        _battle.Mission.With("MissionBehaviors", new List<MissionBehavior> { _behavior });
        var listening = new HandsFreeListening(sink => _microphone = new FakeMicrophone(sink), GameLog.Show, _models.Interpreter.StartTranscribing);
        _switch = new MicrophoneSwitch(listening);
        _voice = CreateVoice(MicrophoneMode.Keyword);
    }

    private HandsFreeVoice CreateVoice(MicrophoneMode mode)
    {
        var keyword = new Keyword("приказ");
        return new HandsFreeVoice(_switch, _models.Interpreter, keyword, mode, SpokenTalk.HandsFree(_lord, _models.Interpreter, keyword, mode, GameLog.Show, new TalkJournal(_log.Add, () => new DateTime(2026, 12, 24, 22, 5, 7))), new SpokenPages(_models.Interpreter, keyword, mode, new TalkJournal(_log.Add, () => default)), () => _isCharacterSpeaking);
    }

    public void Dispose()
    {
        _voice.Close();
        GameLog.Shown -= OnMessage;
        Internals.SetStatic(typeof(MBCommon), "IsPaused", false);
        Internals.SetStatic(typeof(Mission), "_current", null);
    }

    [Fact]
    public void Order_after_the_keyword_reaches_the_troops()
    {
        Say("Приказ, конница, в атаку.");

        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Type.Should().Be(OrderType.Charge);
        _messages.Should().Contain("heard \"Приказ, конница, в атаку.\"");
        Settle();
        _journal.Should().BeEmpty("the whole order was obeyed");
        _log.Should().ContainSingle().Which.Should().StartWith("2026-12-24 22:05:07\torder\theard: Приказ, конница, в атаку.\tunderstood by: dictionary\tplan: Cavalry: Charge\tgiven to: Cavalry -> 3\tnot done: -\tspeech 0.5");
    }

    [Theory]
    [InlineData("Приказ, спойте песню.", """{"groups":[]}""", "plan: none\tnot done: this is not an order")]
    [InlineData("Приказ, лекари, в бой.", """{"groups":[{"formations":["Group7"],"steps":[{"order":"Charge"}]}]}""", "plan: Group7: Charge\tnot done: Group7: no such troops under your command")]
    [InlineData("Приказ, копайте ров.", "oops", null)]
    public void Order_that_was_not_carried_out_is_written_down(string phrase, string answer, string? outcome)
    {
        _models.QwenAnswer = answer;
        Say(phrase);

        TickUntil(() => _journal.Count > 0);
        Settle();

        _journal.Should().ContainSingle().Which.Should().StartWith($"2026-12-24 22:05:07\theard: {phrase}\tQwen: {answer}\t{outcome ?? "plan: none\tnot done: Qwen gave an unreadable answer"}");
    }

    [Fact]
    public void Keyword_alone_is_not_written_down()
    {
        Say("Приказ.");

        TickUntil(() => _messages.Contains("say the order"));
        Settle();

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Order_already_given_is_obeyed_after_the_microphone_goes_off()
    {
        Say("Приказ, конница, в атаку.");
        _voice.Tick();

        _switch.Toggle();
        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Type.Should().Be(OrderType.Charge);
        _microphone!.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Troop_named_before_a_pause_gets_the_order_said_after_it()
    {
        Say("Приказ, конница…");
        TickUntil(() => _messages.Contains("say the order"));

        Say("Стоять!");
        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Formations.Should().Equal(_battle.Cavalry);
    }

    [Fact]
    public void Unavailable_whisper_is_reported_in_every_battle()
    {
        SayToNobody();
        TickUntil(() => CountFailures() == 1);
        SayToNobody();
        Settle();
        CountFailures().Should().Be(1, "the player may be just talking");

        var nextBattle = CreateBehavior();
        _battle.Mission.With("MissionBehaviors", new List<MissionBehavior> { nextBattle });
        SayToNobody();
        TickUntil(() => _models.UnusedTranscripts == 0);
        for (var i = 0; i < 20; i++)
        {
            nextBattle.OnMissionTick(0);
            Thread.Sleep(5);
        }

        CountFailures().Should().Be(2, "the player has to know why the troops do not obey");

        void SayToNobody()
        {
            _models.WhisperFails();
            Record();
        }

        int CountFailures() => _messages.Count(message => message == "Whisper failed: connection refused");
    }

    [Fact]
    public void Model_learns_where_the_troops_are()
    {
        Say("Приказ, кто слева, проскочите к ним за спину.");

        TickUntil(() => _battle.Orders.Received.Count > 0);

        _models.LastQuestion.Should().Contain("3 — конница, 10 чел., слева 60 м, стоит").And.EndWith("Приказ: Кто слева, проскочите к ним за спину.");
    }

    [Fact]
    public void Talk_in_a_battle_leaves_no_trace()
    {
        Say("Конница, в атаку.");

        TickUntil(() => _models.UnusedTranscripts == 0);
        Settle();

        _battle.Orders.Received.Should().BeEmpty();
        _models.QwenRequests.Should().Be(0);
        _messages.Should().Equal("listening to Headset");
        _journal.Should().BeEmpty("strangers talk near this microphone");
        _log.Should().BeEmpty("strangers talk near this microphone");
    }

    [Fact]
    public void Answer_is_clicked_without_the_keyword()
    {
        using var conversation = OfferAnswers();
        _models.QwenAnswer = """{"option":2}""";
        Say("Ладно, бывай.");

        TickUntil(() => conversation.Clicked.Count > 0);
        Settle();

        conversation.Clicked.Should().Equal("Прощай.");
        _battle.Orders.Received.Should().BeEmpty();
    }

    [Fact]
    public void Every_question_can_be_answered_in_turn()
    {
        using var conversation = OfferAnswers();
        _models.QwenAnswer = """{"option":1}""";
        Say("Что насчёт работы?");
        TickUntil(() => conversation.Clicked.Count == 1);

        conversation.Offer(conversation.Item("Берусь."), conversation.Item("Не возьмусь."));
        _voice.Tick();
        Say("Я согласен.");
        TickUntil(() => conversation.Clicked.Count == 2);

        conversation.Clicked.Should().Equal("Есть работа?", "Берусь.");
    }

    [Theory]
    [InlineData("Поставь чайник, пожалуйста.")]
    [InlineData("Приказ, конница, в атаку.")]
    public void Talk_that_matches_no_answer_clicks_nothing(string talk)
    {
        using var conversation = OfferAnswers();
        _models.QwenAnswer = """{"option":0}""";
        Say(talk);

        TickUntil(() => _messages.Contains("no answer matches"));
        Settle();

        conversation.Clicked.Should().BeEmpty();
        _battle.Orders.Received.Should().BeEmpty("a conversation is not a place for battle orders");
        _journal.Should().BeEmpty("talk near a lord is not an order");
    }

    [Fact]
    public void Lord_hears_nothing_while_the_key_keeps_the_microphone_off()
    {
        using var conversation = OfferAnswers();
        _lord.Partner = "лорд";
        _models.QwenAnswer = """{"toLord":true,"asks":"","action":0,"reply":"Терпимо.","mood":0}""";
        _models.Hears("Как дела?");
        var key = new FakeTalkKey();
        var control = new MicrophoneControl(_switch, key, () => false, (IMicrophoneIcon)Stub.Of(typeof(IMicrophoneIcon), new() { ["Show"] = _ => null }));
        var first = TurnOn();
        first.Record(Sound.Vowel(0.5));
        Tick();

        key.Press();
        control.Tick();
        first.Record(Sound.Silence(1));
        TickUntil(() => first.IsDisposed);
        first.Record(Speech);
        Settle();

        _microphone.Should().BeSameAs(first, "a switched off microphone stays closed");
        _models.UnusedTranscripts.Should().Be(1, "nothing said is even transcribed");
        _lord.Menu.LordLine.Should().Be("Что вам угодно?");

        control.Tick();
        TickUntil(() => _microphone != first && _microphone!.IsStarted);
        _microphone!.Record(Sound.Silence(0.02));
        _microphone.Record(Speech);

        TickUntil(() => _lord.Menu.LordLine == "Терпимо.");
    }

    [Theory]
    [InlineData("Мам, я потом поем.")]
    [InlineData("Приказ, конница, в атаку.")]
    public void Talk_that_is_not_for_the_lord_leaves_no_trace(string talk)
    {
        using var conversation = OfferAnswers();
        _lord.Partner = "лорд";
        _models.QwenAnswer = """{"toLord":false,"asks":"","action":0,"reply":"","mood":0}""";
        Say(talk);

        TickUntil(() => _models.QwenRequests == 1);
        Settle();

        _lord.Menu.LordLine.Should().Be("Что вам угодно?");
        _messages.Should().Equal("listening to Headset");
        _battle.Orders.Received.Should().BeEmpty();
        _journal.Should().BeEmpty("strangers talk near this microphone");
        _log.Should().BeEmpty("strangers talk near this microphone");
    }

    [Theory]
    [InlineData("Спасибо.", 1)]
    [InlineData("Вас понял, дальше.", 1)]
    [InlineData("Поставь чайник.", 0)]
    public void Short_word_turns_the_page_like_a_click(string phrase, int turns)
    {
        using var conversation = new GameConversation();
        Say(phrase);

        TickUntil(() => _models.UnusedTranscripts == 0);
        Settle();

        conversation.PagesTurned.Should().Be(turns);
        _models.QwenRequests.Should().Be(0);
    }

    [Theory]
    [InlineData("Я вас слушаю.")]
    [InlineData("Меня зовут Альдрик.")]
    [InlineData("Приветствую, милорд!")]
    public void Any_short_phrase_only_turns_the_page_when_everything_said_is_for_the_game(string phrase)
    {
        _voice = CreateVoice(MicrophoneMode.AlwaysOn);
        using var conversation = new GameConversation();
        Say(phrase);
        TickUntil(() => conversation.PagesTurned > 0);

        _lord.Partner = "лорд";
        conversation.Offer(conversation.Item("Есть работа?"));
        Settle();

        _models.QwenRequests.Should().Be(0, "there was nothing to answer");
        _log.Should().ContainSingle().Which.Should().Contain($"heard: {phrase}").And.Contain("outcome: goes on");
    }

    [Fact]
    public void Question_asked_while_the_lord_speaks_is_answered_when_he_has_finished()
    {
        _voice = CreateVoice(MicrophoneMode.AlwaysOn);
        using var conversation = new GameConversation();
        _models.Hears("А что насчёт войны?");
        Say("А что насчёт войны?");
        TickUntil(() => conversation.PagesTurned > 0);

        _models.QwenAnswer = """{"asks":"","action":0,"reply":"Идёт своим чередом.","mood":0}""";
        conversation.Offer(conversation.Item("Есть работа?"));
        _lord.Partner = "лорд";

        TickUntil(() => _lord.Menu.LordLine == "Идёт своим чередом.");
    }

    [Fact]
    public void Question_left_without_an_answer_is_forgotten_with_the_conversation()
    {
        _voice = CreateVoice(MicrophoneMode.AlwaysOn);
        using var conversation = new GameConversation();
        Say("А что насчёт войны?");
        TickUntil(() => conversation.PagesTurned > 0);

        conversation.End();
        Settle();
        _lord.Partner = "другой лорд";
        Settle();

        _models.QwenRequests.Should().Be(0);
    }

    [Fact]
    public void Farewell_page_on_the_map_is_closed_by_voice()
    {
        using var conversation = new GameConversation();
        conversation.ShowOnMap();
        conversation.ChooseWithoutMissionTick();
        Say("До свидания.");

        TickUntil(() => conversation.PagesTurned > 0);

        conversation.PagesTurned.Should().Be(1, "the map never clears the mark of a chosen option");
    }

    [Fact]
    public void Voice_of_the_lord_is_not_an_answer_to_him()
    {
        using var conversation = OfferAnswers();
        _lord.Partner = "лорд";
        _isCharacterSpeaking = true;
        Say("Это ещё одно.");

        TickUntil(() => _models.UnusedTranscripts == 0);
        Settle();

        _models.QwenRequests.Should().Be(0);
        _lord.Menu.LordLine.Should().Be("Что вам угодно?");
    }

    [Fact]
    public void Talk_with_the_lord_is_not_written_down()
    {
        using var conversation = OfferAnswers();
        _lord.Partner = "лорд";
        _models.QwenAnswer = """{"toLord":true,"asks":"","action":0,"reply":"Терпимо.","mood":0}""";
        Say("Как дела?");

        TickUntil(() => _lord.Menu.LordLine == "Терпимо.");
        Settle();

        _journal.Should().BeEmpty();
    }

    [Fact]
    public void Speech_begun_under_the_old_answers_does_not_choose_a_new_one()
    {
        using var conversation = OfferAnswers();
        TurnOn().Record(Sound.Vowel(0.5));
        _voice.Tick();
        conversation.Offer(conversation.Item("Да."), conversation.Item("Нет."));
        _voice.Tick();
        _microphone!.Record(Sound.Silence(1));

        Settle();

        conversation.Clicked.Should().BeEmpty();
        _models.QwenRequests.Should().Be(0);
    }

    [Fact]
    public void Microphone_is_off_while_the_game_is_paused()
    {
        var microphone = TurnOn();

        Internals.SetStatic(typeof(MBCommon), "IsPaused", true);

        TickUntil(() => microphone.IsDisposed);
    }

    private VoiceOrdersMissionBehavior CreateBehavior() =>
        new VoiceOrdersMissionBehavior(_battle.Mission, null, _models.Interpreter, new OrderJournal(_journal.Add, _log.Add, () => new DateTime(2026, 12, 24, 22, 5, 7))).With("Mission", _battle.Mission);

    private static GameConversation OfferAnswers()
    {
        var conversation = new GameConversation();
        conversation.Offer(conversation.Item("Есть работа?"), conversation.Item("Прощай."));
        return conversation;
    }

    private void Say(string transcript)
    {
        _models.Hears(transcript);
        Record();
    }

    private void Record()
    {
        var microphone = TurnOn();
        microphone.Record(Sound.Silence(0.02));
        microphone.Record(Speech);
    }

    private FakeMicrophone TurnOn()
    {
        TickUntil(() => _microphone is { IsStarted: true } && _messages.Count > 0);
        return _microphone!;
    }

    private void Settle()
    {
        for (var i = 0; i < 20; i++)
        {
            Tick();
            Thread.Sleep(5);
        }
    }

    private void Tick()
    {
        _voice.Tick();
        _behavior.OnMissionTick(0);
    }

    private void TickUntil(Func<bool> condition) =>
        SpinWait.SpinUntil(
            () =>
            {
                Tick();
                return condition();
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue(string.Join("; ", _messages));

    private void OnMessage(string message) => _messages.Add(message);
}
