using System;
using System.Collections.Generic;
using System.Threading;
using Bannerlord.VoiceOrders.Core.Audio;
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
    private readonly VoiceOrdersMissionBehavior _behavior;
    private readonly HandsFreeVoice _voice;
    private volatile FakeMicrophone? _microphone;

    public HandsFreeVoiceTests()
    {
        InformationManager.DisplayMessageInternal += OnMessage;
        _battle.LetThePlayerCommand();
        _behavior = new VoiceOrdersMissionBehavior(_battle.Mission, null, _models.Interpreter).With("Mission", _battle.Mission);
        _battle.Mission.With("MissionBehaviors", new List<MissionBehavior> { _behavior });
        var listening = new HandsFreeListening(sink => _microphone = new FakeMicrophone(sink), GameLog.Show);
        _voice = new HandsFreeVoice(listening, _models.Interpreter, new Keyword("приказ"));
    }

    public void Dispose()
    {
        _voice.Close();
        InformationManager.DisplayMessageInternal -= OnMessage;
        Internals.SetStatic(typeof(MBCommon), "IsPaused", false);
        Internals.SetStatic(typeof(Mission), "_current", null);
    }

    [Fact]
    public void Order_after_the_keyword_reaches_the_troops()
    {
        Say("Приказ, конница, в атаку.");

        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Type.Should().Be(OrderType.Charge);
        _messages.Should().Contain("Voice Orders: heard \"Приказ, конница, в атаку.\"");
    }

    [Fact]
    public void Troop_named_before_a_pause_gets_the_order_said_after_it()
    {
        Say("Приказ, конница…");
        TickUntil(() => _messages.Contains("Voice Orders: say the order"));

        Say("Стоять!");
        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Formations.Should().Equal(_battle.Cavalry);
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
        _messages.Should().Equal("Voice Orders: listening to Headset");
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

        TickUntil(() => _messages.Contains("Voice Orders: no answer matches"));
        Settle();

        conversation.Clicked.Should().BeEmpty();
        _battle.Orders.Received.Should().BeEmpty("a conversation is not a place for battle orders");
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

    private static GameConversation OfferAnswers()
    {
        var conversation = new GameConversation();
        conversation.Offer(conversation.Item("Есть работа?"), conversation.Item("Прощай."));
        return conversation;
    }

    private void Say(string transcript)
    {
        _models.Hears(transcript);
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

    private void OnMessage(InformationMessage message) => _messages.Add(message.Information);
}
