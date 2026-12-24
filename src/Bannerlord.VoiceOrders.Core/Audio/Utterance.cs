using System;
using System.IO;
using System.Text;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class Utterance
{
    private const int RiffHeaderSizeAfterLengthField = 36;
    private const int PcmFormatChunkSize = 16;
    private const short PcmFormatTag = 1;

    private readonly byte[] _pcm;

    public Utterance(byte[] pcm) => _pcm = pcm;

    public TimeSpan Duration => SpeechFormat.Duration(_pcm.Length);

    public byte[] ToWav()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);

        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(RiffHeaderSizeAfterLengthField + _pcm.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(PcmFormatChunkSize);
        writer.Write(PcmFormatTag);
        writer.Write((short)SpeechFormat.Channels);
        writer.Write(SpeechFormat.SampleRate);
        writer.Write(SpeechFormat.BytesPerSecond);
        writer.Write((short)SpeechFormat.BytesPerSample);
        writer.Write((short)SpeechFormat.BitsPerSample);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(_pcm.Length);
        writer.Write(_pcm);
        writer.Flush();

        return stream.ToArray();
    }
}
