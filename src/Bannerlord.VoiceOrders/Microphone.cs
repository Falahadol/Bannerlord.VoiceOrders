using System;
using Bannerlord.VoiceOrders.Core.Audio;
using NAudio;
using NAudio.Wave;

namespace Bannerlord.VoiceOrders;

internal sealed class Microphone : IMicrophone
{
    private const int BufferMilliseconds = 50;

    private readonly WaveInEvent _device = new()
    {
        WaveFormat = new WaveFormat(SpeechFormat.SampleRate, SpeechFormat.BitsPerSample, SpeechFormat.Channels),
        BufferMilliseconds = BufferMilliseconds
    };

    private volatile Exception? _failure;

    public Microphone(IAudioSink sink)
    {
        _device.DataAvailable += (_, audio) => sink.Append(audio.Buffer, audio.BytesRecorded);
        _device.RecordingStopped += (_, stopped) => _failure = stopped.Exception;
    }

    public Exception? Failure => _failure;

    public string Name
    {
        get
        {
            try
            {
                return WaveInEvent.GetCapabilities(_device.DeviceNumber).ProductName;
            }
            catch (MmException exception)
            {
                throw new MicrophoneUnavailableException(exception);
            }
        }
    }

    public void Start()
    {
        try
        {
            _device.StartRecording();
        }
        catch (MmException exception)
        {
            throw new MicrophoneUnavailableException(exception);
        }
    }

    public void Dispose()
    {
        try
        {
            _device.Dispose();
        }
        catch (MmException exception)
        {
            _failure = exception;
        }
    }
}
