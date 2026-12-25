using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class MicrophoneSwitch
{
    private readonly HandsFreeListening _listening;
    private bool _isAllowed = true;

    public MicrophoneSwitch(HandsFreeListening listening) => _listening = listening;

    public bool IsOn => _isAllowed && !_listening.IsBroken;

    public TimeSpan Now => _listening.Now;

    public void Toggle()
    {
        _isAllowed = !IsOn;
        Close();
    }

    public IReadOnlyList<SpokenPhrase> Listen(bool isSpeechExpected) => _listening.Listen(isSpeechExpected && _isAllowed);

    public void Close() => _listening.Close();
}
