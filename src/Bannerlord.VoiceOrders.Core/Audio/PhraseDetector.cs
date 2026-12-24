using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class PhraseDetector : IAudioSink
{
    public static readonly TimeSpan PauseThatEndsPhrase = TimeSpan.FromMilliseconds(800);
    public static readonly TimeSpan LongestPhrase = TimeSpan.FromSeconds(20);

    private const double QuietestSpeechDecibels = -50;
    private const double SpeechAboveNoiseDecibels = 9;

    private static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(20);
    private static readonly int FrameByteCount = SpeechFormat.ByteCount(FrameDuration);
    private static readonly int MarginByteCount = SpeechFormat.ByteCount(TimeSpan.FromMilliseconds(400));
    private static readonly int PauseByteCount = SpeechFormat.ByteCount(PauseThatEndsPhrase);
    private static readonly int LongestPhraseByteCount = SpeechFormat.ByteCount(LongestPhrase);
    private static readonly int FewestVoicedFrames = FrameCount(TimeSpan.FromMilliseconds(100));

    private readonly Func<TimeSpan> _clock;
    private readonly Action<SpokenPhrase> _onPhrase;
    private readonly NoiseFloor _noise = new(FrameCount(TimeSpan.FromSeconds(3)), FrameCount(TimeSpan.FromMilliseconds(100)));
    private readonly List<byte> _audio = new();
    private readonly byte[] _window = new byte[2 * FrameByteCount];
    private TimeSpan? _startsAt;
    private long _forgottenByteCount;
    private int _examinedByteCount;
    private int _voicedFrames;
    private int _speechStart;
    private int _speechEnd;

    public PhraseDetector(Func<TimeSpan> clock, Action<SpokenPhrase> onPhrase)
    {
        _clock = clock;
        _onPhrase = onPhrase;
    }

    public void Append(byte[] data, int count)
    {
        _startsAt ??= _clock() - SpeechFormat.Duration(count);
        _audio.AddRange(new ArraySegment<byte>(data, 0, count));
        while (_audio.Count - _examinedByteCount >= FrameByteCount)
        {
            ExamineFrame();
        }
    }

    private static int FrameCount(TimeSpan duration) => (int)(duration.Ticks / FrameDuration.Ticks);

    private void ExamineFrame()
    {
        Buffer.BlockCopy(_window, FrameByteCount, _window, 0, FrameByteCount);
        _audio.CopyTo(_examinedByteCount, _window, FrameByteCount, FrameByteCount);
        var frameStart = _examinedByteCount;
        _examinedByteCount += FrameByteCount;

        if (IsSpeech())
        {
            if (_voicedFrames++ == 0)
            {
                _speechStart = frameStart;
            }

            _speechEnd = _examinedByteCount;
        }

        if (_voicedFrames == 0)
        {
            Forget(_examinedByteCount - MarginByteCount);
        }
        else if (_examinedByteCount - _speechEnd >= PauseByteCount || _examinedByteCount - _speechStart >= LongestPhraseByteCount)
        {
            EndPhrase();
        }
    }

    private bool IsSpeech()
    {
        var level = Voice.Decibels(_window, FrameByteCount, FrameByteCount);
        _noise.Observe(level);
        return level >= Math.Max(QuietestSpeechDecibels, _noise.Decibels + SpeechAboveNoiseDecibels) && Voice.IsVoiced(_window);
    }

    private void EndPhrase()
    {
        var phraseStart = Math.Max(0, _speechStart - MarginByteCount);
        var phraseEnd = Math.Min(_examinedByteCount, _speechEnd + MarginByteCount);
        if (_voicedFrames >= FewestVoicedFrames)
        {
            var speech = new Utterance(_audio.GetRange(phraseStart, phraseEnd - phraseStart).ToArray());
            _onPhrase(new SpokenPhrase(speech, TimeAt(_speechStart), TimeAt(_speechEnd), TimeSpan.FromTicks(_voicedFrames * FrameDuration.Ticks)));
        }

        _voicedFrames = 0;
        Forget(phraseEnd);
    }

    private TimeSpan TimeAt(int position) =>
        _startsAt!.Value + TimeSpan.FromSeconds((double)(_forgottenByteCount + position) / SpeechFormat.BytesPerSecond);

    private void Forget(int byteCount)
    {
        if (byteCount > 0)
        {
            _audio.RemoveRange(0, byteCount);
            _examinedByteCount -= byteCount;
            _forgottenByteCount += byteCount;
        }
    }
}
