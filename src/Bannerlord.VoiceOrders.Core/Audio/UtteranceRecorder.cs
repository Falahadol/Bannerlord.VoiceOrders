using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class UtteranceRecorder : IAudioSink
{
    private readonly object _sync = new();
    private readonly List<byte> _buffer = new();
    private readonly int _preRollByteCount;
    private bool _isRecording;

    public UtteranceRecorder(TimeSpan preRoll) => _preRollByteCount = SpeechFormat.ByteCount(preRoll);

    public bool IsRecording
    {
        get
        {
            lock (_sync)
            {
                return _isRecording;
            }
        }
    }

    public void Begin()
    {
        lock (_sync)
        {
            _isRecording = true;
        }
    }

    public void Append(byte[] data, int count)
    {
        lock (_sync)
        {
            _buffer.AddRange(new ArraySegment<byte>(data, 0, count));
            if (!_isRecording && _buffer.Count > _preRollByteCount)
            {
                _buffer.RemoveRange(0, _buffer.Count - _preRollByteCount);
            }
        }
    }

    public Utterance End()
    {
        lock (_sync)
        {
            if (!_isRecording)
            {
                throw new InvalidOperationException("Recording has not been started.");
            }

            var utterance = new Utterance(_buffer.ToArray());
            _buffer.Clear();
            _isRecording = false;
            return utterance;
        }
    }
}
