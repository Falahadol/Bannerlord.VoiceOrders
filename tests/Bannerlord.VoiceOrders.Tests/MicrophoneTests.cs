using System;
using System.Reflection;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Xunit;

namespace Bannerlord.VoiceOrders.Tests;

public sealed class MicrophoneTests
{
    private readonly Microphone _microphone = new(new UtteranceRecorder(TimeSpan.Zero));
    private readonly WaveInEvent _device;

    public MicrophoneTests() =>
        _device = (WaveInEvent)typeof(Microphone).GetField("_device", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_microphone);

    [Fact]
    public void Microphone_lost_while_recording_does_not_break_the_game_when_it_is_closed()
    {
        _device.With("captureState", CaptureState.Capturing);

        FluentActions.Invoking(_microphone.Dispose).Should().NotThrow("the battle ends in the same tick");
    }

    [Fact]
    public void Microphone_lost_before_its_name_is_read_is_unavailable()
    {
        _device.DeviceNumber = int.MaxValue;

        _microphone.Invoking(microphone => microphone.Name).Should().Throw<MicrophoneUnavailableException>();
    }
}
