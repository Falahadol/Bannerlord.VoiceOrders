using System;
using System.IO;
using System.Linq;
using System.Text;
using Bannerlord.VoiceOrders.Core.Audio;
using FluentAssertions;
using Xunit;

namespace Bannerlord.VoiceOrders.Core.Tests;

public sealed class UtteranceRecorderTests
{
    private const int WavHeaderSize = 44;
    private static readonly TimeSpan PreRoll = TimeSpan.FromMilliseconds(300);

    private readonly UtteranceRecorder _recorder = new(PreRoll);

    [Fact]
    public void Keeps_only_the_pre_roll_captured_before_the_key_press()
    {
        Append(TimeSpan.FromSeconds(5), 1);

        _recorder.Begin();
        Append(TimeSpan.FromSeconds(1), 2);
        var utterance = _recorder.End();

        utterance.Duration.Should().Be(PreRoll + TimeSpan.FromSeconds(1), "speech often starts slightly before the key is down");
        Samples(utterance).Take(SpeechFormat.ByteCount(PreRoll)).Should().OnlyContain(sample => sample == 1);
        Samples(utterance).Skip(SpeechFormat.ByteCount(PreRoll)).Should().OnlyContain(sample => sample == 2);
    }

    [Fact]
    public void Does_not_leak_a_finished_utterance_into_the_next_one()
    {
        _recorder.Begin();
        Append(TimeSpan.FromSeconds(1), 1);
        _recorder.End();

        _recorder.Begin();
        Append(TimeSpan.FromSeconds(1), 2);

        Samples(_recorder.End()).Should().OnlyContain(sample => sample == 2);
    }

    [Fact]
    public void Ignores_the_unused_tail_of_the_device_buffer()
    {
        _recorder.Begin();
        _recorder.Append(new byte[] { 1, 1, 9, 9 }, 2);

        Samples(_recorder.End()).Should().Equal(1, 1);
    }

    [Fact]
    public void Refuses_to_end_a_recording_that_was_not_started()
    {
        _recorder.Invoking(recorder => recorder.End()).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Writes_a_mono_16_bit_16_khz_wav()
    {
        _recorder.Begin();
        Append(TimeSpan.FromSeconds(1), 7);
        using var reader = new BinaryReader(new MemoryStream(_recorder.End().ToWav()), Encoding.ASCII);

        new string(reader.ReadChars(4)).Should().Be("RIFF");
        reader.ReadInt32().Should().Be(WavHeaderSize - 8 + 32000);
        new string(reader.ReadChars(8)).Should().Be("WAVEfmt ");
        reader.ReadInt32().Should().Be(16);
        reader.ReadInt16().Should().Be(1, "the samples are uncompressed PCM");
        reader.ReadInt16().Should().Be(1);
        reader.ReadInt32().Should().Be(16000);
        reader.ReadInt32().Should().Be(32000);
        reader.ReadInt16().Should().Be(2);
        reader.ReadInt16().Should().Be(16);
        new string(reader.ReadChars(4)).Should().Be("data");
        reader.ReadInt32().Should().Be(32000);
    }

    private static byte[] Samples(Utterance utterance) => utterance.ToWav().Skip(WavHeaderSize).ToArray();

    private void Append(TimeSpan duration, byte value)
    {
        var data = Enumerable.Repeat(value, SpeechFormat.ByteCount(duration)).ToArray();
        _recorder.Append(data, data.Length);
    }
}
