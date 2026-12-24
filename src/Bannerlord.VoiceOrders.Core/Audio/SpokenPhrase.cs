using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class SpokenPhrase
{
    public SpokenPhrase(Utterance speech, TimeSpan startedAt, TimeSpan endedAt, TimeSpan voiceDuration)
    {
        Speech = speech;
        StartedAt = startedAt;
        EndedAt = endedAt;
        VoiceDuration = voiceDuration;
    }

    public Utterance Speech { get; }

    public TimeSpan StartedAt { get; }

    public TimeSpan EndedAt { get; }

    public TimeSpan VoiceDuration { get; }
}
