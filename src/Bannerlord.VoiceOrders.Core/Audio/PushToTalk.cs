using System;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class PushToTalk
{
    private static readonly TimeSpan PreRoll = TimeSpan.FromMilliseconds(300);

    private readonly ITalkKey _key;
    private readonly Func<IAudioSink, IMicrophone> _createMicrophone;
    private readonly Action<string> _report;
    private UtteranceRecorder _recorder = new(PreRoll);
    private IMicrophone? _microphone;
    private bool _isMicrophoneBroken;
    private string? _announcedMicrophone;

    public PushToTalk(ITalkKey key, Func<IAudioSink, IMicrophone> createMicrophone, Action<string> report)
    {
        _key = key;
        _createMicrophone = createMicrophone;
        _report = report;
    }

    public bool IsKeyPressed => _key.IsPressed;

    public Utterance? Listen(bool isSpeechExpected)
    {
        if (_isMicrophoneBroken)
        {
            return null;
        }

        if (_microphone?.Failure is { } failure)
        {
            DisableMicrophone(failure);
            return null;
        }

        var utterance = _recorder.IsRecording && !_key.IsDown ? _recorder.End() : null;
        if (!isSpeechExpected)
        {
            return null;
        }

        if (EnsureMicrophoneStarted() && _key.IsPressed)
        {
            _recorder.Begin();
        }

        return utterance;
    }

    public void Close()
    {
        if (_microphone is null && !_isMicrophoneBroken)
        {
            return;
        }

        _microphone?.Dispose();
        _microphone = null;
        _isMicrophoneBroken = false;
        _recorder = new UtteranceRecorder(PreRoll);
    }

    private bool EnsureMicrophoneStarted()
    {
        if (_microphone is not null)
        {
            return true;
        }

        _microphone = _createMicrophone(_recorder);
        try
        {
            _microphone.Start();
            Announce(_microphone.Name);
            return true;
        }
        catch (MicrophoneUnavailableException exception)
        {
            DisableMicrophone(exception);
            return false;
        }
    }

    private void Announce(string microphone)
    {
        if (microphone != _announcedMicrophone)
        {
            _announcedMicrophone = microphone;
            _report($"listening to {microphone}");
        }
    }

    private void DisableMicrophone(Exception reason)
    {
        _isMicrophoneBroken = true;
        _microphone?.Dispose();
        _microphone = null;
        _report($"microphone is unavailable: {reason.Message}");
    }
}
