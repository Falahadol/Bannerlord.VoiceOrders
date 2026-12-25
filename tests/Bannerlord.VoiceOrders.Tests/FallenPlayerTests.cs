using System;
using System.Linq;
using System.Runtime.InteropServices;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Plans;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class FallenPlayerTests : IDisposable
{
    private readonly GameBattle _battle = new();

    public void Dispose() => Internals.SetStatic(typeof(Mission), "_current", null);

    [Theory]
    [InlineData(OrderKind.TakeAim)]
    [InlineData(OrderKind.FireInVolleys)]
    public void Archers_shoot_freely_after_the_player_falls(OrderKind order)
    {
        _battle.LetThePlayerCommand();
        var behavior = new VoiceOrdersMissionBehavior(_battle.Mission, null, new FakeModels().Interpreter, new OrderJournal(_ => { }, _ => { }, () => DateTime.Now)).With("Mission", _battle.Mission);
        behavior.OnMissionTick(0);
        var field = (MissionBattlefield)typeof(VoiceOrdersMissionBehavior).GetField("_battlefield", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(behavior)!;
        var archers = field.Troops([_battle.Archers]);
        field.Issue(archers, order);
        var troop = (FormationTroop)archers.Single();
        troop.Fire.IsUnderCommand.Should().BeTrue();
        var state = Marshal.AllocHGlobal(sizeof(int));
        Marshal.WriteInt32(state, (int)AgentState.Killed);
        _battle.Player.With("_statePointer", new UIntPtr((ulong)state.ToInt64()));
        behavior.CanPlayerGiveOrders.Should().BeFalse();
        for (var second = 1; second < 60; second++)
        {
            _battle.SetTime(second);
            behavior.OnMissionTick(1);
        }

        troop.Fire.IsUnderCommand.Should().BeFalse("nobody is left to say \"shoot\"");
    }
}
