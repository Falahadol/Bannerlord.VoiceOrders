using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class PhraseDetectorTests
{
    private static readonly TimeSpan Precision = TimeSpan.FromMilliseconds(60);

    [Theory]
    [InlineData(7)]
    [InlineData(1600)]
    [InlineData(16000)]
    public void Cuts_speech_out_of_silence(int bufferSamples)
    {
        var phrase = Detect(Sound.Join(Sound.Silence(2), Sound.Vowel(1), Sound.Silence(2)), bufferSamples).Should().ContainSingle().Subject;

        phrase.StartedAt.Should().BeCloseTo(TimeSpan.FromSeconds(12), Precision, "the microphone was turned on at the tenth second");
        phrase.EndedAt.Should().BeCloseTo(TimeSpan.FromSeconds(13), Precision);
        phrase.Speech.Duration.Should().BeCloseTo(TimeSpan.FromSeconds(1.8), Precision, "quiet consonants around the vowels are kept");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.01)]
    [InlineData(0.1)]
    [InlineData(0.5)]
    public void Silence_and_steady_noise_are_not_speech(double loudness)
    {
        Detect(Sound.Noise(30, loudness)).Should().BeEmpty();
    }

    [Fact]
    public void Noise_that_starts_suddenly_is_not_speech()
    {
        Detect(Sound.Join(Sound.Silence(5), Sound.Noise(5, 0.3), Sound.Silence(5))).Should().BeEmpty();
    }

    [Fact]
    public void Short_beep_is_not_speech()
    {
        Detect(Sound.Join(Sound.Silence(2), Sound.Vowel(0.04), Sound.Silence(2))).Should().BeEmpty();
    }

    [Fact]
    public void Steady_hum_soon_becomes_background()
    {
        var phrase = Detect(Sound.Join(Sound.Silence(1), Sound.Vowel(30, 0.02))).Should().ContainSingle("a hum has a pitch like a voice").Subject;

        (phrase.EndedAt - phrase.StartedAt).Should().BeLessThan(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public void Hears_speech_in_steady_noise()
    {
        var speech = Sound.Join(Sound.Silence(5), Sound.Vowel(1), Sound.Silence(3));

        Detect(Sound.Mix(speech, Sound.Noise(9, 0.05))).Should().ContainSingle();
    }

    [Theory]
    [InlineData(0.5, 1)]
    [InlineData(1.0, 2)]
    public void Only_a_long_pause_ends_a_phrase(double pause, int expected)
    {
        Detect(Sound.Join(Sound.Silence(1), Sound.Vowel(0.5), Sound.Silence(pause), Sound.Vowel(0.5), Sound.Silence(1))).Should().HaveCount(expected);
    }

    [Fact]
    public void Pauses_between_words_are_not_counted_as_voice()
    {
        var phrase = Detect(Sound.Join(Sound.Silence(1), Sound.Vowel(0.3), Sound.Silence(0.5), Sound.Vowel(0.4), Sound.Silence(1))).Should().ContainSingle().Subject;

        phrase.VoiceDuration.Should().BeCloseTo(TimeSpan.FromSeconds(0.7), Precision);
    }

    [Fact]
    public void Phrase_is_not_given_before_the_pause_is_over()
    {
        Detect(Sound.Join(Sound.Silence(1), Sound.Vowel(1), Sound.Silence(0.7))).Should().BeEmpty();
    }

    [Fact]
    public void Endless_speech_is_cut()
    {
        var syllables = Enumerable.Repeat(Sound.Join(Sound.Vowel(0.3), Sound.Silence(0.2)), 100).ToArray();

        var phrases = Detect(Sound.Join(syllables));

        phrases.Should().HaveCount(2);
        phrases.Should().OnlyContain(phrase => phrase.EndedAt - phrase.StartedAt <= PhraseDetector.LongestPhrase);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(19.5)]
    public void Quiet_music_does_not_hold_an_order_back(double saidAt)
    {
        var speech = Sound.Join(Sound.Silence(saidAt), Sound.Vowel(1.5), Sound.Silence(1.5));

        var order = Detect(Sound.Mix(speech, Sound.Music(speech.Length / (double)SpeechFormat.BytesPerSecond, 0.01))).Should().ContainSingle("the order ends though the music goes on").Subject;

        order.StartedAt.Should().BeCloseTo(TimeSpan.FromSeconds(10 + saidAt), Precision, "the music before the order is not a part of it");
        order.EndedAt.Should().BeCloseTo(TimeSpan.FromSeconds(11.5 + saidAt), Precision);
        order.VoiceDuration.Should().BeCloseTo(TimeSpan.FromSeconds(1.5), Precision);
    }

    [Fact]
    public void Quieter_end_of_an_order_is_kept()
    {
        var phrase = Detect(Sound.Join(Sound.Silence(1), Sound.Vowel(1), Sound.Vowel(1, 0.02), Sound.Silence(1))).Should().ContainSingle().Subject;

        (phrase.EndedAt - phrase.StartedAt).Should().BeCloseTo(TimeSpan.FromSeconds(2), Precision);
    }

    [Fact]
    public void Speech_is_given_early_at_a_pause_and_does_not_change_when_the_phrase_ends()
    {
        var pauses = new List<Utterance>();
        var sound = Sound.Join(Sound.Silence(1), Sound.Vowel(0.5), Sound.Silence(0.3), Sound.Vowel(0.5), Sound.Silence(0.6), Sound.Vowel(0.5), Sound.Silence(0.5));

        Detect(sound, onPause: pauses.Add).Should().BeEmpty();
        pauses.Should().HaveCount(2, "the first pause is too short");

        pauses.Clear();
        var phrase = Detect(Sound.Join(sound, Sound.Silence(0.5)), onPause: pauses.Add).Should().ContainSingle().Subject;
        pauses.Should().HaveCount(2);
        phrase.Speech.Should().BeSameAs(pauses[1], "the transcription started early belongs to it");
        phrase.Speech.Duration.Should().BeCloseTo(TimeSpan.FromSeconds(3.2), Precision);
    }

    [Fact]
    public void Quiet_music_after_an_order_does_not_send_it_to_whisper_again()
    {
        var pauses = new List<Utterance>();
        var speech = Sound.Join(Sound.Silence(3), Sound.Vowel(1.5), Sound.Silence(1.5));
        var music = Sound.Music(speech.Length / (double)SpeechFormat.BytesPerSecond, 0.01);

        var order = Detect(Sound.Mix(speech, music), onPause: pauses.Add).Should().ContainSingle().Subject;

        pauses.Should().ContainSingle("nothing was said after the order").Which.Should().BeSameAs(order.Speech);
    }

    [Fact]
    public void Endless_talk_does_not_flood_whisper()
    {
        var pauses = new List<Utterance>();
        var talk = Sound.Join(Enumerable.Repeat(Sound.Join(Sound.Vowel(0.4), Sound.Silence(0.6)), 10).Append(Sound.Silence(1)).ToArray());

        Detect(Sound.Join(talk, talk), onPause: pauses.Add).Should().HaveCount(2);

        pauses.Should().HaveCount(6, "every phrase starts counting anew");
    }

    private static List<SpokenPhrase> Detect(byte[] pcm, int bufferSamples = 800, Action<Utterance>? onPause = null)
    {
        var phrases = new List<SpokenPhrase>();
        var size = bufferSamples * SpeechFormat.BytesPerSample;
        var detector = new PhraseDetector(() => TimeSpan.FromSeconds(10) + SpeechFormat.Duration(size), phrases.Add, onPause);
        for (var start = 0; start < pcm.Length; start += size)
        {
            var buffer = new byte[Math.Min(size, pcm.Length - start)];
            Buffer.BlockCopy(pcm, start, buffer, 0, buffer.Length);
            detector.Append(buffer, buffer.Length);
        }

        return phrases;
    }
}
