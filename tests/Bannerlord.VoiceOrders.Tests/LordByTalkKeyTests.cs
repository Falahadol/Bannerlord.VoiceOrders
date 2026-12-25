using System;
using System.Threading.Tasks;
using System.Threading;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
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
        var lord = new FakeLord { Partner = "лорд" };
        var isAnswerAsked = false;
        var voice = new ConversationVoice(
            new PushToTalk(key, recorder => new FakeMicrophone(recorder), _ => { }),
            (_, _, _) =>
            {
                isAnswerAsked = true;
                throw new InvalidOperationException("The lord should hear this.");
            },
            () => Task.CompletedTask,
            SpokenTalk.WithTalkKey(lord, models.Interpreter, _ => { }, new TalkJournal(_ => { }, () => default)),
            new SpokenPages(models.Interpreter, null, MicrophoneMode.PushToTalk, new TalkJournal(_ => { }, () => default)));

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
}
