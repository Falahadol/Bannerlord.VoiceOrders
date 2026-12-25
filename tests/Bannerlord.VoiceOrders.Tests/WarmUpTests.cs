using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Speech;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class WarmUpTests
{
    [Theory]
    [InlineData(Mission.MissionTeamAITypeEnum.FieldBattle, true)]
    [InlineData(Mission.MissionTeamAITypeEnum.Siege, true)]
    [InlineData(Mission.MissionTeamAITypeEnum.NoTeamAI, false)]
    public async Task Models_are_warmed_up_when_a_battle_is_loaded(Mission.MissionTeamAITypeEnum kind, bool isBattle)
    {
        var messages = new List<string>();
        void OnMessage(string message) => messages.Add(message);
        GameLog.Shown += OnMessage;
        var isAsked = false;
        var server = new StubServer()
            .Answer("/inference", _ => throw new HttpRequestException("connection refused"))
            .Answer("/v1/chat/completions", _ =>
            {
                isAsked = true;
                throw new HttpRequestException("connection refused");
            });
        var (http, url) = (new HttpClient(server), new Uri("http://models.test/"));
        var interpreter = new SpeechInterpreter(new WhisperClient(http, url), new QwenClient(http, url), TimeSpan.FromSeconds(30));
        var battle = new GameBattle();
        battle.Mission.With("MissionTeamAIType", kind);

        new VoiceOrdersMissionBehavior(battle.Mission, null, interpreter, new OrderJournal(_ => { }, _ => { }, () => default)).With("Mission", battle.Mission).AfterStart();

        await (isBattle ? Eventually.IsTrue(() => isAsked) : Task.Delay(TimeSpan.FromMilliseconds(300)));
        GameLog.Shown -= OnMessage;
        isAsked.Should().Be(isBattle);
        messages.Should().BeEmpty();
    }
}
