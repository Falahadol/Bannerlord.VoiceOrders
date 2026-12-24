using System;
using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders;

internal sealed class MicrophoneControl
{
    private readonly MicrophoneSwitch _microphone;
    private readonly ITalkKey _key;
    private readonly Func<bool> _isTyping;
    private readonly IMicrophoneIcon _icon;

    public MicrophoneControl(MicrophoneSwitch microphone, ITalkKey key, Func<bool> isTyping, IMicrophoneIcon icon)
    {
        _microphone = microphone;
        _key = key;
        _isTyping = isTyping;
        _icon = icon;
    }

    public void Tick()
    {
        if (!SpeechExpectation.IsPlaceToSpeak)
        {
            _icon.Hide();
            return;
        }

        if (_key.IsPressed && !_isTyping())
        {
            _microphone.Toggle();
        }

        _icon.Show(_microphone.IsOn);
    }
}
