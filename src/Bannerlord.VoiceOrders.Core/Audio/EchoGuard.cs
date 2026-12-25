using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class EchoGuard
{
    private static readonly TimeSpan Reverberation = TimeSpan.FromSeconds(0.3);

    private TimeSpan? _startedAt;
    private TimeSpan _heardUntil;

    public IReadOnlyList<SpokenPhrase> Mark(IReadOnlyList<SpokenPhrase> phrases, bool isCharacterSpeaking, TimeSpan now)
    {
        if (isCharacterSpeaking)
        {
            _startedAt = _startedAt is { } startedAt && now <= _heardUntil + Reverberation ? startedAt : now;
            _heardUntil = now;
        }

        return phrases.Select(phrase => MayBeEcho(phrase) ? phrase.AsPossibleEcho() : phrase).ToList();
    }

    private bool MayBeEcho(SpokenPhrase phrase) =>
        _startedAt is { } startedAt && phrase.EndedAt >= startedAt && phrase.StartedAt <= _heardUntil + Reverberation;
}
