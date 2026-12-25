using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class EchoGuard
{
    private static readonly TimeSpan Reverberation = TimeSpan.FromSeconds(0.3);

    private static readonly TimeSpan LongestPauseBeforeEcho = TimeSpan.FromSeconds(1);

    private TimeSpan? _startedAt;
    private bool _isMicrophoneHearingIt;
    private TimeSpan _heardUntil;

    public IReadOnlyList<SpokenPhrase> Mark(IReadOnlyList<SpokenPhrase> phrases, bool isCharacterSpeaking, TimeSpan now)
    {
        if (isCharacterSpeaking)
        {
            if (_startedAt is null || now > _heardUntil + Reverberation)
            {
                _startedAt = now;
                _isMicrophoneHearingIt = false;
            }

            _heardUntil = now;
        }

        return phrases.Select(phrase => MayBeEcho(phrase) ? phrase.AsPossibleEcho() : phrase).ToList();
    }

    private bool MayBeEcho(SpokenPhrase phrase)
    {
        if (_startedAt is not { } startedAt || phrase.EndedAt < startedAt || phrase.StartedAt > _heardUntil + Reverberation)
        {
            return false;
        }

        _isMicrophoneHearingIt |= phrase.StartedAt <= startedAt + LongestPauseBeforeEcho;
        return _isMicrophoneHearingIt;
    }
}
