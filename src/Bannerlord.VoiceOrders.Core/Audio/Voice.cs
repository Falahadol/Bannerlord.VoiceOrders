using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

internal static class Voice
{
    private const int Decimation = 2;
    private const int Rate = SpeechFormat.SampleRate / Decimation;
    private const int LowestPitch = 70;
    private const int LongestPeriod = Rate / LowestPitch;
    private const double PeriodicityOfVoice = 0.5;

    public static double Decibels(byte[] pcm, int start, int count)
    {
        var samples = Samples(pcm, start, count, 1);
        var energy = 0.0;
        foreach (var sample in samples)
        {
            energy += sample * sample;
        }

        return 10 * Math.Log10(energy / samples.Length + 1e-10);
    }

    public static bool IsVoiced(byte[] pcm) => Periodicity(Samples(pcm, 0, pcm.Length, Decimation)) >= PeriodicityOfVoice;

    private static double Periodicity(double[] samples)
    {
        var length = samples.Length - LongestPeriod;
        var hasLeftFirstPeak = false;
        var best = 0.0;
        for (var period = 1; period <= LongestPeriod; period++)
        {
            var similarity = Similarity(samples, period, length);
            hasLeftFirstPeak |= similarity < 0;
            if (hasLeftFirstPeak)
            {
                best = Math.Max(best, similarity);
            }
        }

        return best;
    }

    private static double Similarity(double[] samples, int shift, int length)
    {
        double product = 0, energy = 0, shiftedEnergy = 0;
        for (var i = 0; i < length; i++)
        {
            product += samples[i] * samples[i + shift];
            energy += samples[i] * samples[i];
            shiftedEnergy += samples[i + shift] * samples[i + shift];
        }

        return product / Math.Sqrt(energy * shiftedEnergy + 1e-20);
    }

    private static double[] Samples(byte[] pcm, int start, int count, int decimation)
    {
        var samples = new double[count / SpeechFormat.BytesPerSample / decimation];
        var mean = 0.0;
        for (var i = 0; i < samples.Length; i++)
        {
            for (var j = 0; j < decimation; j++)
            {
                samples[i] += BitConverter.ToInt16(pcm, start + (i * decimation + j) * SpeechFormat.BytesPerSample);
            }

            samples[i] /= (short.MaxValue + 1.0) * decimation;
            mean += samples[i] / samples.Length;
        }

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] -= mean;
        }

        return samples;
    }
}
