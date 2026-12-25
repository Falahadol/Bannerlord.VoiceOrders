using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Tests;
using FluentAssertions;
using TaleWorlds.MountAndBlade;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MicrophoneControlTests : IDisposable
{
    private readonly GameBattle _battle = new();
    private readonly FakeTalkKey _key = new();
    private readonly FakeIcon _icon = new();
    private readonly MicrophoneSwitch _microphone = new(new HandsFreeListening(sink => new FakeMicrophone(sink), _ => { }));
    private readonly MicrophoneControl _control;
    private bool _isTyping;

    public MicrophoneControlTests()
    {
        _battle.LetThePlayerCommand();
        var behavior = new VoiceOrdersMissionBehavior(_battle.Mission, null, new FakeModels().Interpreter, new OrderJournal(_ => { }, _ => { }, () => default)).With("Mission", _battle.Mission);
        _battle.Mission.With("MissionBehaviors", new List<MissionBehavior> { behavior });
        _control = new MicrophoneControl(_microphone, _key, () => _isTyping, _icon);
    }

    public void Dispose()
    {
        Internals.SetStatic(typeof(MBCommon), "IsPaused", false);
        Internals.SetStatic(typeof(Mission), "_current", null);
    }

    [Fact]
    public void Key_switches_the_microphone_in_a_battle()
    {
        _control.Tick();
        _icon.IsOn.Should().BeTrue();

        PressKey();
        _icon.IsOn.Should().BeFalse();

        PressKey();
        _icon.IsOn.Should().BeTrue();
    }

    [Fact]
    public void Held_key_switches_once()
    {
        _key.Press();
        _control.Tick();
        _key.Hold();
        _control.Tick();
        _control.Tick();

        _icon.IsOn.Should().BeFalse();
    }

    [Fact]
    public void Choice_made_in_a_battle_holds_in_a_conversation()
    {
        PressKey();

        using var conversation = new GameConversation();
        _control.Tick();
        _icon.IsOn.Should().BeFalse();

        PressKey();
        conversation.End();
        _control.Tick();
        _icon.IsOn.Should().BeTrue();
    }

    [Fact]
    public void Icon_does_not_blink_while_the_lord_speaks()
    {
        using var conversation = new GameConversation();
        conversation.Offer();

        _control.Tick();

        _icon.IsOn.Should().BeTrue();
    }

    [Fact]
    public void Typed_letter_does_not_switch_the_microphone()
    {
        _isTyping = true;

        PressKey();

        _icon.IsOn.Should().BeTrue();
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("covered conversation")]
    [InlineData("no battle")]
    public void Key_and_icon_are_absent_where_nobody_listens(string place)
    {
        using var conversation = place == "covered conversation" ? new GameConversation() : null;
        conversation?.CoverWithAnotherLayer();
        Internals.SetStatic(typeof(MBCommon), "IsPaused", place == "pause");
        if (place == "no battle")
        {
            Internals.SetStatic(typeof(Mission), "_current", null);
        }

        PressKey();

        _icon.IsOn.Should().BeNull();
        _microphone.IsOn.Should().BeTrue();
    }

    private void PressKey()
    {
        _key.Press();
        _control.Tick();
        _key.Release();
        _control.Tick();
    }

    private sealed class FakeIcon : IMicrophoneIcon
    {
        public bool? IsOn { get; private set; }

        public void Show(bool isOn) => IsOn = isOn;

        public void Hide() => IsOn = null;
    }
}
