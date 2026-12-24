using System;
using System.Threading;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class LordByTalkKeyTests
{
    [Fact]
    public void Free_speech_goes_to_the_lord_and_not_to_the_answers()
    {
        using var conversation = new GameConversation();
        conversation.Offer(conversation.Item("Прощай."));
        var key = new FakeTalkKey();
        var models = new FakeModels { QwenAnswer = """{"asks":"","action":0,"reply":"Терпимо.","mood":0}""" };
        models.Hears("Как дела?");
        var lord = new Lord();
        var isAnswerAsked = false;
        var voice = new ConversationVoice(
            new PushToTalk(key, recorder => new FakeMicrophone(recorder), _ => { }),
            (_, _, _) =>
            {
                isAnswerAsked = true;
                throw new InvalidOperationException("The lord should hear this.");
            },
            SpokenTalk.WithTalkKey(lord, models.Interpreter, _ => { }));

        voice.Tick();
        key.Press();
        voice.Tick();
        key.Release();
        voice.Tick();

        SpinWait.SpinUntil(
            () =>
            {
                voice.Tick();
                return lord.Menu.LordLine == "Терпимо.";
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue();
        isAnswerAsked.Should().BeFalse();
        conversation.Clicked.Should().BeEmpty();
    }

    private sealed class Lord : IConversationLord
    {
        public FakeTalkMenu Menu { get; } = new(new TalkOption("bye", new AnswerOption("Прощай.", true, "")));

        public object Partner => this;

        public ITalkMenu FindMenu() => Menu;

        public LordFacts ReadFacts() => new() { Name = "Дертерт" };

        public LordState ReadState() => new();

        public LordMemory? OpenMemory() => null;

        public string? TakeOutcome() => null;
    }
}
