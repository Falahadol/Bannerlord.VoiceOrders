using System;
using System.Collections.Generic;
using System.Net.Http;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class SpeechExpectationTests : IDisposable
{
    private readonly GameBattle _battle = new();

    public SpeechExpectationTests()
    {
        _battle.LetThePlayerCommand();
        var url = new Uri("http://models.test/");
        var http = new HttpClient(new StubServer());
        var interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(1));
        var talk = new PushToTalk(new FakeTalkKey(), sink => new FakeMicrophone(sink), _ => { });
        var behavior = new VoiceOrdersMissionBehavior(_battle.Mission, talk, interpreter, new OrderJournal(_ => { }, _ => { }, () => default)).With("Mission", _battle.Mission);
        _battle.Mission.With("MissionBehaviors", new List<MissionBehavior> { behavior });
    }

    public void Dispose()
    {
        Internals.SetStatic(typeof(MBCommon), "IsPaused", false);
        Internals.SetStatic(typeof(Mission), "_current", null);
        Internals.SetStatic(typeof(GameStateManager), "_current", null);
    }

    [Fact]
    public void Orders_are_expected_in_a_battle()
    {
        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Order);
    }

    [Theory]
    [InlineData("deployment")]
    [InlineData("mission is over")]
    [InlineData("player is down")]
    [InlineData("player commands nobody")]
    [InlineData("game is paused")]
    [InlineData("menu stops the game")]
    [InlineData("not a battle")]
    [InlineData("scene without the mod")]
    [InlineData("no mission")]
    public void Nothing_is_expected_when_the_player_cannot_give_orders(string reason)
    {
        switch (reason)
        {
            case "deployment":
                _battle.Mission.With("_missionMode", MissionMode.Deployment);
                break;
            case "mission is over":
                _battle.Mission.With("_missionEnded", true);
                break;
            case "player is down":
                _battle.Mission.With("_mainAgent", null);
                break;
            case "player commands nobody":
                _battle.Mission.PlayerTeam.With("IsPlayerGeneral", false);
                break;
            case "game is paused":
                Internals.SetStatic(typeof(MBCommon), "IsPaused", true);
                break;
            case "menu stops the game":
                Internals.SetStatic(typeof(GameStateManager), "_current", StoppedGame());
                break;
            case "not a battle":
                _battle.Mission.With("MissionTeamAIType", Mission.MissionTeamAITypeEnum.NoTeamAI);
                break;
            case "scene without the mod":
                _battle.Mission.With("MissionBehaviors", new List<MissionBehavior>());
                break;
            default:
                Internals.SetStatic(typeof(Mission), "_current", null);
                break;
        }

        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Nothing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Answers_are_expected_while_they_are_on_the_screen(bool isOnMap)
    {
        using var conversation = new GameConversation();
        if (isOnMap)
        {
            conversation.ShowOnMap();
        }

        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Nothing, "the other side is still talking");

        conversation.Offer(conversation.Item("Прощай."));
        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Answer);

        conversation.CoverWithAnotherLayer();
        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Nothing);

        conversation.End();
        SpeechExpectation.Current.Should().Be(ExpectedSpeech.Order, "the battle goes on");
    }

    private static GameStateManager StoppedGame() =>
        Internals.CreateWithoutEngine<GameStateManager>()
            .With("_gameStates", new List<GameState> { Internals.CreateWithoutEngine<MissionState>() })
            .With("_activeStateDisableRequests", new List<WeakReference> { new(new object()) });
}
