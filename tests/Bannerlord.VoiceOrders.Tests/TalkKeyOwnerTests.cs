using System;
using System.Net.Http;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class TalkKeyOwnerTests
{
    private readonly GameBattle _battle = new();
    private readonly FakeTalkKey _key = new();
    private readonly VoiceOrdersMissionBehavior _behavior;
    private int _startedMicrophones;

    public TalkKeyOwnerTests()
    {
        _battle.LetThePlayerCommand();
        var url = new Uri("http://models.test/");
        var http = new HttpClient(new StubServer());
        var interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(1));
        var talk = new PushToTalk(
            _key,
            recorder =>
            {
                _startedMicrophones++;
                return new FakeMicrophone(recorder);
            },
            _ => { });
        _behavior = new VoiceOrdersMissionBehavior(_battle.Mission, talk, interpreter, new OrderJournal(_ => { }, _ => { }, () => default)).With("Mission", _battle.Mission);
    }

    [Fact]
    public void Battle_listens_when_there_is_no_campaign()
    {
        _behavior.OnMissionTick(0);

        _startedMicrophones.Should().Be(1);
    }

    [Fact]
    public void Battle_does_not_listen_during_a_conversation()
    {
        using var conversation = new GameConversation();

        _key.Press();
        _behavior.OnMissionTick(0);
        _key.Release();
        _behavior.OnMissionTick(0);
        _startedMicrophones.Should().Be(0);

        conversation.End();
        _behavior.OnMissionTick(0);
        _startedMicrophones.Should().Be(1, "the battle gets the key back");
    }

    [Fact]
    public void Order_interrupted_by_a_conversation_is_dropped()
    {
        _behavior.OnMissionTick(0);
        _key.Press();
        _behavior.OnMissionTick(0);

        using var conversation = new GameConversation();
        _key.Release();

        _behavior.Invoking(behavior => behavior.OnMissionTick(0)).Should().NotThrow("an accepted order would look for the crosshair, which needs the engine");
    }
}
