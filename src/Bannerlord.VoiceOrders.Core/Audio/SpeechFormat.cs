using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public static class SpeechFormat
{
    public const int SampleRate = 16000;
    public const int BitsPerSample = 16;
    public const int Channels = 1;
    public const int BytesPerSample = BitsPerSample / 8 * Channels;
    public const int BytesPerSecond = SampleRate * BytesPerSample;

    public static int ByteCount(TimeSpan duration) =>
        (int)(duration.TotalSeconds * SampleRate) * BytesPerSample;

    public static TimeSpan Duration(int byteCount) =>
        TimeSpan.FromSeconds((double)byteCount / BytesPerSecond);
}
