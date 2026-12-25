using System;
using System.Threading;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class PressedOrderInBattleTests : IDisposable
{
    private readonly GameBattle _battle = new();
    private readonly FakeModels _models = new();
    private readonly FakeTalkKey _key = new();
    private readonly VoiceOrdersMissionBehavior _behavior;
    private FakeMicrophone? _microphone;

    public PressedOrderInBattleTests()
    {
        _battle.LetThePlayerCommand();
        var talk = new PushToTalk(_key, recorder => _microphone = new FakeMicrophone(recorder), _ => { });
        _behavior = new VoiceOrdersMissionBehavior(_battle.Mission, talk, _models.Interpreter, new OrderJournal(_ => { }, _ => { }, () => DateTime.Now)).With("Mission", _battle.Mission);
        _behavior.OnMissionTick(0);
    }

    public void Dispose() => Internals.SetStatic(typeof(Mission), "_current", null);

    [Fact]
    public void Troop_named_with_one_press_gets_the_order_of_the_next()
    {
        Say("Конница…");
        TickUntil(() => _models.UnusedTranscripts == 0);
        Say("Стоять!");
        TickUntil(() => _battle.Orders.Received.Count > 0);

        _battle.Orders.Received.Should().ContainSingle().Which.Formations.Should().Equal(_battle.Cavalry);
    }

    private void Say(string transcript)
    {
        _models.Hears(transcript);
        _key.Press();
        _behavior.OnMissionTick(0);
        _microphone!.Record(SpeechFormat.BytesPerSecond);
        _key.Release();
        _behavior.OnMissionTick(0);
    }

    private void TickUntil(Func<bool> condition) =>
        SpinWait.SpinUntil(
            () =>
            {
                _behavior.OnMissionTick(0);
                return condition();
            },
            TimeSpan.FromSeconds(10)).Should().BeTrue();
}
