using System;
using System.Diagnostics;
using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders.Core.Journal;

public sealed class SpeechTiming
{
    private readonly TimeSpan _endedAt;
    private readonly Func<TimeSpan> _now;

    public SpeechTiming(TimeSpan startedAt, TimeSpan endedAt, Func<TimeSpan> now)
    {
        StartedAt = startedAt;
        _endedAt = endedAt;
        _now = now;
        WaitForEnd = SinceEnd;
    }

    public TimeSpan StartedAt { get; }

    public TimeSpan Duration => _endedAt - StartedAt;

    public TimeSpan WaitForEnd { get; }

    public TimeSpan SinceEnd => _now() - _endedAt;

    public static SpeechTiming Of(SpokenPhrase phrase, Func<TimeSpan> now) => new(phrase.StartedAt, phrase.EndedAt, now);

    public static SpeechTiming EndingNow(Utterance speech)
    {
        var clock = Stopwatch.StartNew();
        return new SpeechTiming(-speech.Duration, TimeSpan.Zero, () => clock.Elapsed);
    }
}
