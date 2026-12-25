using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.CampaignSystem.ViewModelCollection.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Library;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class ConversationVoiceTests : IDisposable
{
    private readonly GameConversation _conversation = new();
    private readonly FakeTalkKey _key = new();
    private readonly List<FakeMicrophone> _microphones = new();
    private readonly List<string> _messages = new();
    private readonly TaskCompletionSource<Interpretation<AnswerChoice>?> _choice = new();
    private readonly ConversationVoice _voice;
    private IReadOnlyList<string>? _askedAnswers;

    public ConversationVoiceTests()
    {
        GameLog.Shown += OnMessage;
        _conversation.Offer(_conversation.Item("Есть работа?"), _conversation.Item("Присягаю.", false, "Мал клан."), _conversation.Item("Прощай."));
        var talk = new PushToTalk(
            _key,
            recorder =>
            {
                _microphones.Add(new FakeMicrophone(recorder));
                return _microphones[_microphones.Count - 1];
            },
            GameLog.Show);
        _voice = new ConversationVoice(talk, Interpret, () => Task.CompletedTask, SpokenTalk.WithTalkKey(new ConversationLord(), new FakeModels().Interpreter, GameLog.Show, new TalkJournal(_ => { }, () => default)), new SpokenPages(new FakeModels().Interpreter, null, MicrophoneMode.PushToTalk, new TalkJournal(_ => { }, () => default)));
    }

    public void Dispose()
    {
        GameLog.Shown -= OnMessage;
        _conversation.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spoken_answer_is_clicked(bool isOnMap)
    {
        if (isOnMap)
        {
            _conversation.ShowOnMap();
        }

        Speak();
        Understand(2);

        _conversation.Clicked.Should().Equal("Прощай.");
        _askedAnswers.Should().Equal("Есть работа?", "Присягаю.", "Прощай.");
    }

    [Fact]
    public void Greyed_out_answer_is_not_clicked()
    {
        Speak();
        Understand(1);

        _conversation.Clicked.Should().BeEmpty();
        _messages.Should().Contain("\"Присягаю.\" is unavailable: Мал клан.");
    }

    [Fact]
    public void Same_words_offered_anew_are_different_answers()
    {
        Speak();
        _conversation.Offer(_conversation.Item("Есть работа?"), _conversation.Item("Присягаю."), _conversation.Item("Прощай."));
        Understand(2);

        _conversation.Clicked.Should().BeEmpty("the other side has said something else since");
    }

    [Fact]
    public void Nothing_is_clicked_after_the_conversation()
    {
        Speak();
        _conversation.End();
        Understand(2);

        _conversation.Clicked.Should().BeEmpty();
        _microphones.Should().ContainSingle().Which.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Nothing_is_clicked_while_another_layer_covers_the_answers()
    {
        Speak();
        _conversation.CoverWithAnotherLayer();
        Understand(2);

        _conversation.Clicked.Should().BeEmpty();
    }

    [Fact]
    public void Nothing_is_clicked_while_the_result_of_persuasion_is_shown()
    {
        var items = _conversation.Screen.AnswerList;
        Speak();
        items[0].With("_persuasionItem", Internals.CreateWithoutEngine<PersuasionOptionVM>().With("_isPersuasionResultReady", true));
        Understand(2);

        _conversation.Clicked.Should().BeEmpty("the game keeps the old answers on the screen until the animation ends");
    }

    [Theory]
    [InlineData("barter")]
    [InlineData("covered")]
    public void Speech_is_not_sent_when_there_is_nothing_to_answer(string reason)
    {
        switch (reason)
        {
            case "barter":
                _conversation.ShowOnMap(isBarterActive: true);
                break;
            default:
                _conversation.CoverWithAnotherLayer();
                break;
        }

        Speak();
        _voice.Tick();

        _askedAnswers.Should().BeNull();
        _messages.Should().Contain("there is nothing to answer now");
    }

    [Fact]
    public void Speech_goes_to_the_page_when_there_are_no_answers()
    {
        _conversation.Offer();

        Speak();
        _voice.Tick();

        _askedAnswers.Should().BeNull();
        _messages.Should().NotContain("there is nothing to answer now", "a word may turn the page");
    }

    [Fact]
    public void Key_does_nothing_outside_of_a_conversation()
    {
        _conversation.End();

        Speak();

        _microphones.Should().BeEmpty();
        _messages.Should().BeEmpty();
    }

    [Fact]
    public void Key_does_nothing_without_a_campaign()
    {
        _conversation.Dispose();

        Speak();

        _microphones.Should().BeEmpty("there is no campaign in a custom battle");
        _messages.Should().BeEmpty();
    }

    private void Speak()
    {
        _voice.Tick();
        _key.Press();
        _voice.Tick();
        _key.Release();
        _voice.Tick();
    }

    private void Understand(int index)
    {
        SpinWait.SpinUntil(() => Volatile.Read(ref _askedAnswers) is not null, TimeSpan.FromSeconds(10)).Should().BeTrue();
        _choice.SetResult(Interpretation<AnswerChoice>.Understood("фраза", AnswerChoice.Of(index)));
        var count = _messages.Count;
        SpinWait.SpinUntil(
            () =>
            {
                _voice.Tick();
                return _messages.Count > count;
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue();
    }

    private void OnMessage(string message) => _messages.Add(message);

    private Task<Interpretation<AnswerChoice>?> Interpret(Utterance utterance, AnswerQuestion question, CancellationToken cancellation)
    {
        Volatile.Write(ref _askedAnswers, question.Answers);
        return _choice.Task;
    }
}
