using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PushToTalkTests
{
    private readonly FakeTalkKey _key = new();
    private readonly List<FakeMicrophone> _microphones = new();
    private readonly List<string> _messages = new();
    private readonly PushToTalk _talk;
    private Exception? _startFailure;

    public PushToTalkTests() =>
        _talk = new PushToTalk(
            _key,
            recorder =>
            {
                _microphones.Add(new FakeMicrophone(recorder) { StartFailure = _startFailure });
                return _microphones[_microphones.Count - 1];
            },
            _messages.Add);

    [Fact]
    public void Returns_the_speech_when_the_key_is_released()
    {
        Press().Should().BeNull();
        _microphones[0].Record(SpeechFormat.BytesPerSecond);
        _key.Hold();
        _talk.Listen(true).Should().BeNull();

        Release().Should().NotBeNull();

        _talk.Listen(true).Should().BeNull();
        _messages.Should().Equal("listening to Headset");
    }

    [Fact]
    public void Keeps_the_microphone_off_until_speech_is_expected()
    {
        _key.Press();

        _talk.Listen(false).Should().BeNull();

        _microphones.Should().BeEmpty();
    }

    [Fact]
    public void Speech_is_lost_when_it_is_no_longer_expected()
    {
        Press();
        _key.Release();

        _talk.Listen(false).Should().BeNull();
        _talk.Listen(true).Should().BeNull();
    }

    [Fact]
    public void Key_held_since_before_does_not_start_a_recording()
    {
        _key.Press();
        _talk.Listen(false);
        _key.Hold();
        _talk.Listen(true);

        Release().Should().BeNull();
    }

    [Fact]
    public void Closing_turns_the_microphone_off_and_forgets_the_speech()
    {
        Press();
        _talk.Close();

        Release().Should().BeNull();

        _microphones[0].IsDisposed.Should().BeTrue();
        _microphones.Should().HaveCount(2);
        _messages.Should().ContainSingle("the same microphone is announced once");
    }

    [Fact]
    public void Microphone_that_does_not_start_is_reported_once_and_tried_again_after_closing()
    {
        _startFailure = new InvalidOperationException("no device");
        _talk.Listen(true);
        _talk.Listen(true);
        _messages.Should().Equal("microphone is unavailable: no device");

        _startFailure = null;
        _talk.Close();
        Press();

        Release().Should().NotBeNull();
    }

    [Fact]
    public void Microphone_that_breaks_is_reported_once()
    {
        Press();
        _microphones[0].Failure = new InvalidOperationException("unplugged");

        Release().Should().BeNull();
        _talk.Listen(true);

        _messages.Should().Equal("listening to Headset", "microphone is unavailable: unplugged");
        _microphones[0].IsDisposed.Should().BeTrue();
    }

    private Utterance? Press()
    {
        _key.Press();
        return _talk.Listen(true);
    }

    private Utterance? Release()
    {
        _key.Release();
        return _talk.Listen(true);
    }
}
