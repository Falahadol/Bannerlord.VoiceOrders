using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class MicrophoneUnavailableException : Exception
{
    public MicrophoneUnavailableException(Exception reason)
        : base(reason.Message, reason)
    {
    }
}
