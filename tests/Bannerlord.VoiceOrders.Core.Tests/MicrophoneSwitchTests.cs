using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class MicrophoneSwitchTests
{
    private static readonly byte[] Speech = Sound.Join(Sound.Silence(1), Sound.Vowel(1));
    private static readonly byte[] Pause = Sound.Silence(1);

    private readonly ConcurrentQueue<FakeMicrophone> _microphones = new();
    private readonly List<string> _messages = new();
    private readonly MicrophoneSwitch _switch;
    private volatile Exception? _startFailure;

    public MicrophoneSwitchTests() =>
        _switch = new MicrophoneSwitch(new HandsFreeListening(
            sink =>
            {
                var microphone = new FakeMicrophone(sink) { StartFailure = _startFailure };
                _microphones.Enqueue(microphone);
                return microphone;
            },
            _messages.Add));

    [Fact]
    public async Task Microphone_is_on_from_the_start()
    {
        _switch.IsOn.Should().BeTrue();

        (await Opened(1)).Record(Sound.Join(Speech, Pause));

        _switch.Listen(true).Should().ContainSingle();
    }

    [Fact]
    public async Task Switching_off_closes_the_microphone()
    {
        var microphone = await Opened(1);

        _switch.Toggle();

        _switch.IsOn.Should().BeFalse();
        await Expect(() => microphone.IsDisposed, "the sound must not be recorded at all");
        _switch.Listen(true).Should().BeEmpty();
        await Task.Delay(50);
        _microphones.Should().ContainSingle("a switched off microphone is not opened even where speech is expected");
    }

    [Fact]
    public async Task Choice_outlives_battles_and_conversations()
    {
        await Opened(1);
        _switch.Toggle();

        _switch.Listen(false);
        _switch.Close();
        _switch.Listen(true);
        await Task.Delay(50);

        _switch.IsOn.Should().BeFalse();
        _microphones.Should().ContainSingle();
    }

    [Fact]
    public async Task Unfinished_phrase_is_forgotten()
    {
        (await Opened(1)).Record(Speech);
        _switch.Toggle();
        _switch.Toggle();

        var second = await Opened(2);
        second.Record(Pause);

        _switch.IsOn.Should().BeTrue();
        _switch.Listen(true).Should().BeEmpty();
        second.Record(Sound.Join(Speech, Pause));
        _switch.Listen(true).Should().ContainSingle("the microphone listens again");
    }

    [Fact]
    public async Task Broken_microphone_is_shown_as_off_until_it_works()
    {
        _startFailure = new InvalidOperationException("no device");
        await Expect(() => IsShown(false), "it did not open");
        _switch.Listen(false);
        _switch.IsOn.Should().BeFalse("nothing has changed since");

        _startFailure = null;

        await Expect(() => IsShown(true), "it is tried again where speech is expected");
        _messages.Should().Equal("microphone is unavailable: no device", "listening to Headset");
    }

    [Fact]
    public async Task Unplugged_microphone_is_shown_as_off()
    {
        (await Opened(1)).Failure = new InvalidOperationException("unplugged");

        _switch.Listen(true);

        _switch.IsOn.Should().BeFalse();
    }

    [Fact]
    public async Task Switching_a_broken_microphone_tries_it_again_at_once()
    {
        _startFailure = new InvalidOperationException("no device");
        await Expect(() => IsShown(false), "it did not open");
        _startFailure = null;

        _switch.Toggle();

        await Expect(() => IsShown(true), "the player saw it off and asked to turn it on");
    }

    private bool IsShown(bool isOn)
    {
        _switch.Listen(true);
        return _switch.IsOn == isOn && _messages.Count > 0;
    }

    private async Task<FakeMicrophone> Opened(int count)
    {
        await Expect(
            () =>
            {
                _switch.Listen(true);
                return _microphones.Count == count && _microphones.Last().IsStarted;
            },
            "speech is expected");
        return _microphones.Last();
    }

    private static async Task Expect(Func<bool> condition, string because) =>
        (await Eventually.IsTrue(condition)).Should().BeTrue(because);
}
