using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public interface IMicrophone : IDisposable
{
    string Name { get; }

    Exception? Failure { get; }

    void Start();
}
