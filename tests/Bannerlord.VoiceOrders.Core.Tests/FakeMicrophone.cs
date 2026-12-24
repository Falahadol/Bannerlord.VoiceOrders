using System;
using Bannerlord.VoiceOrders.Core.Audio;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeMicrophone : IMicrophone
{
    private readonly IAudioSink _sink;

    public FakeMicrophone(IAudioSink sink) => _sink = sink;

    public string Name => "Headset";

    public Exception? Failure { get; set; }

    public Exception? StartFailure { get; set; }

    public bool IsStarted { get; private set; }

    public bool IsDisposed { get; private set; }

    public void Start()
    {
        if (StartFailure is { } reason)
        {
            throw new MicrophoneUnavailableException(reason);
        }

        IsStarted = true;
    }

    public void Record(int byteCount) => Record(new byte[byteCount]);

    public void Record(byte[] pcm) => _sink.Append(pcm, pcm.Length);

    public void Dispose() => IsDisposed = true;
}
