using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class HandsFreeListeningTests
{
    private static readonly byte[] Speech = Sound.Join(Sound.Silence(1), Sound.Vowel(1), Sound.Silence(1));

    private readonly ConcurrentQueue<FakeMicrophone> _microphones = new();
    private readonly List<string> _messages = new();
    private readonly ManualResetEventSlim _canOpen = new(true);
    private readonly HandsFreeListening _listening;
    private Exception? _startFailure;

    public HandsFreeListeningTests() =>
        _listening = new HandsFreeListening(
            sink =>
            {
                _canOpen.Wait();
                var microphone = new FakeMicrophone(sink) { StartFailure = _startFailure };
                _microphones.Enqueue(microphone);
                return microphone;
            },
            _messages.Add);

    [Fact]
    public async Task Microphone_stays_off_until_speech_is_expected()
    {
        _listening.Listen(false).Should().BeEmpty();
        await Task.Delay(50);

        _microphones.Should().BeEmpty();
    }

    [Fact]
    public async Task Gives_every_phrase_once()
    {
        var microphone = await TurnOn();
        microphone.Record(Speech);
        microphone.Record(Speech);

        _listening.Listen(true).Should().HaveCount(2);
        _listening.Listen(true).Should().BeEmpty();
        _messages.Should().Equal("listening to Headset");
    }

    [Fact]
    public async Task Slow_microphone_does_not_hold_the_game()
    {
        _canOpen.Reset();

        _listening.Listen(true).Should().BeEmpty();
        _listening.Listen(false).Should().BeEmpty();
        _canOpen.Set();

        await Expect(() => _microphones.Count == 1 && _microphones.Single().IsDisposed, "it is turned off as soon as it opens");
    }

    [Fact]
    public async Task Microphone_goes_off_and_its_speech_is_forgotten_when_speech_is_no_longer_expected()
    {
        var first = await TurnOn();
        first.Record(Speech);

        _listening.Listen(false).Should().BeEmpty();
        await Expect(() => first.IsDisposed, "the microphone is not needed");
        var second = await TurnOn();

        second.Should().NotBeSameAs(first);
        _listening.Listen(true).Should().BeEmpty();
        _messages.Should().ContainSingle("the same microphone is announced once");
    }

    [Fact]
    public async Task Time_goes_on_while_the_microphone_is_off()
    {
        (await TurnOn()).Record(Speech);
        var earlier = _listening.Listen(true).Single();
        _listening.Listen(false);
        await Task.Delay(100);
        (await TurnOn()).Record(Speech);

        (_listening.Listen(true).Single().StartedAt - earlier.StartedAt).Should().BeGreaterThan(TimeSpan.FromMilliseconds(90));
    }

    [Fact]
    public async Task Broken_microphone_is_reported_once_and_tried_again_later()
    {
        _startFailure = new InvalidOperationException("no device");
        await TurnOn();
        await Expect(() => ListenAndCountMessages() == 1, "the player has to know");
        _listening.Listen(false);
        await TurnOn();
        await Task.Delay(50);
        ListenAndCountMessages().Should().Be(1);
        _listening.Listen(false);

        _startFailure = null;
        await TurnOn();

        await Expect(() => ListenAndCountMessages() == 2, "it works again");
        _messages.Should().Equal("microphone is unavailable: no device", "listening to Headset");
    }

    [Fact]
    public async Task Unplugged_microphone_is_reported()
    {
        (await TurnOn()).Failure = new InvalidOperationException("unplugged");

        _listening.Listen(true);
        _listening.Listen(true);

        _messages.Should().Equal("listening to Headset", "microphone is unavailable: unplugged");
    }

    private async Task<FakeMicrophone> TurnOn()
    {
        var count = _microphones.Count;
        _listening.Listen(true);
        await Expect(() => _microphones.Count > count && (_microphones.Last().IsStarted || _startFailure is not null), "the microphone is needed");
        await Expect(() => ListenAndCountMessages() > 0, "the player has to know");
        return _microphones.Last();
    }

    private int ListenAndCountMessages()
    {
        _listening.Listen(true);
        return _messages.Count;
    }

    private static async Task Expect(Func<bool> condition, string because) =>
        (await Eventually.IsTrue(condition)).Should().BeTrue(because);
}
