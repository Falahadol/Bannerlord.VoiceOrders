using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class SpokenPhrase
{
    public SpokenPhrase(Utterance speech, TimeSpan startedAt, TimeSpan endedAt, TimeSpan voiceDuration, bool mayBeEcho = false)
    {
        Speech = speech;
        StartedAt = startedAt;
        EndedAt = endedAt;
        VoiceDuration = voiceDuration;
        MayBeEcho = mayBeEcho;
    }

    public Utterance Speech { get; }

    public TimeSpan StartedAt { get; }

    public TimeSpan EndedAt { get; }

    public TimeSpan VoiceDuration { get; }

    public bool MayBeEcho { get; }

    public SpokenPhrase AsPossibleEcho() => new(Speech, StartedAt, EndedAt, VoiceDuration, true);
}
