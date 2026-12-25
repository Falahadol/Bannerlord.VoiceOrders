using System;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal static class Sound
{
    private const double Pitch = 130;
    private const double NoteLength = 0.4;

    private static readonly double[] Tune = [220, 262, 330, 294, 196];

    public static byte[] Silence(double seconds) => Generate(seconds, _ => 0);

    public static byte[] Vowel(double seconds, double loudness = 0.1) =>
        Generate(seconds, time => loudness * Enumerable.Range(1, 8).Sum(harmonic => Math.Sin(2 * Math.PI * Pitch * harmonic * time) / harmonic));

    public static byte[] Music(double seconds, double loudness) =>
        Generate(seconds, time =>
        {
            var note = (int)(time / NoteLength);
            var sinceStruck = time - (note * NoteLength);
            return loudness * Math.Exp(-8 * sinceStruck) * Math.Sin(2 * Math.PI * Tune[note % Tune.Length] * sinceStruck);
        });

    public static byte[] Noise(double seconds, double loudness)
    {
        var random = new Random(1);
        return Generate(seconds, _ => loudness * (2 * random.NextDouble() - 1));
    }

    public static byte[] Join(params byte[][] sounds) => sounds.SelectMany(sound => sound).ToArray();

    public static byte[] Mix(byte[] first, byte[] second) =>
        Enumerable.Range(0, Math.Min(first.Length, second.Length) / SpeechFormat.BytesPerSample)
            .SelectMany(index => BitConverter.GetBytes((short)(Sample(first, index) + Sample(second, index))))
            .ToArray();

    private static short Sample(byte[] pcm, int index) => BitConverter.ToInt16(pcm, index * SpeechFormat.BytesPerSample);

    private static byte[] Generate(double seconds, Func<double, double> amplitude) =>
        Enumerable.Range(0, (int)Math.Round(seconds * SpeechFormat.SampleRate))
            .SelectMany(index => BitConverter.GetBytes((short)(amplitude((double)index / SpeechFormat.SampleRate) * short.MaxValue)))
            .ToArray();
}
