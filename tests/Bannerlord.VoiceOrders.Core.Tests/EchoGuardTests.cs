using System;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class EchoGuardTests
{
    private readonly EchoGuard _guard = new();

    [Fact]
    public void Speech_heard_from_the_first_words_of_the_character_is_his_own_voice()
    {
        Speak(10, 18);

        IsEcho(10.2, 13).Should().BeTrue();
        IsEcho(14, 17).Should().BeTrue("the microphone has already heard this voice");
    }

    [Fact]
    public void Player_who_interrupts_a_character_not_heard_by_the_microphone_is_heard()
    {
        Speak(10, 18);

        IsEcho(13, 14).Should().BeFalse("headphones keep the voice away from the microphone");
    }

    [Fact]
    public void Every_line_of_the_character_is_judged_anew()
    {
        Speak(10, 12);
        IsEcho(10.2, 12).Should().BeTrue();

        Speak(20, 25);

        IsEcho(22, 23).Should().BeFalse();
    }

    [Fact]
    public void Speech_after_the_character_is_not_an_echo()
    {
        Speak(10, 12);

        IsEcho(12.5, 13).Should().BeFalse();
    }

    private void Speak(double from, double until)
    {
        for (var now = from; now <= until; now += 0.1)
        {
            _guard.Mark(Array.Empty<SpokenPhrase>(), true, TimeSpan.FromSeconds(now));
        }
    }

    private bool IsEcho(double from, double until)
    {
        var phrase = new SpokenPhrase(new Utterance(Array.Empty<byte>()), TimeSpan.FromSeconds(from), TimeSpan.FromSeconds(until), TimeSpan.FromSeconds(until - from));
        return _guard.Mark(new[] { phrase }, false, TimeSpan.FromSeconds(until))[0].MayBeEcho;
    }
}
