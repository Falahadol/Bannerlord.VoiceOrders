using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class PhraseDetector : IAudioSink
{
    public static readonly TimeSpan PauseThatEndsPhrase = TimeSpan.FromMilliseconds(800);
    public static readonly TimeSpan LongestPhrase = TimeSpan.FromSeconds(20);

    private const double QuietestSpeechDecibels = -50;
    private const double SpeechAboveNoiseDecibels = 9;
    private const double QuietestBelowLoudestDecibels = 20;
    private const int MostReportedPauses = 3;

    private static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(20);
    private static readonly int FrameByteCount = SpeechFormat.ByteCount(FrameDuration);
    private static readonly int MarginByteCount = SpeechFormat.ByteCount(TimeSpan.FromMilliseconds(400));
    private static readonly int PauseByteCount = SpeechFormat.ByteCount(PauseThatEndsPhrase);
    private static readonly int LongestPhraseByteCount = SpeechFormat.ByteCount(LongestPhrase);
    private static readonly int FewestVoicedFrames = FrameCount(TimeSpan.FromMilliseconds(100));

    private readonly Func<TimeSpan> _clock;
    private readonly Action<SpokenPhrase> _onPhrase;
    private readonly Action<Utterance>? _onPause;
    private readonly NoiseFloor _noise = new(FrameCount(TimeSpan.FromSeconds(3)), FrameCount(TimeSpan.FromMilliseconds(100)));
    private readonly List<byte> _audio = new();
    private readonly List<(int Start, double Level)> _speech = new();
    private readonly byte[] _window = new byte[2 * FrameByteCount];
    private TimeSpan? _startsAt;
    private Utterance? _saidBeforePause;
    private int _reportedPauses;
    private long _forgottenByteCount;
    private int _examinedByteCount;

    public PhraseDetector(Func<TimeSpan> clock, Action<SpokenPhrase> onPhrase, Action<Utterance>? onPause = null)
    {
        _clock = clock;
        _onPhrase = onPhrase;
        _onPause = onPause;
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

    private int SpeechStart => _speech[0].Start;

    private int SpeechEnd => _speech[_speech.Count - 1].Start + FrameByteCount;

    private int PhraseEnd => Math.Min(_examinedByteCount, SpeechEnd + MarginByteCount);

    private bool IsLongEnough => _speech.Count >= FewestVoicedFrames;

    private static int FrameCount(TimeSpan duration) => (int)(duration.Ticks / FrameDuration.Ticks);

    private void ExamineFrame()
    {
        Buffer.BlockCopy(_window, FrameByteCount, _window, 0, FrameByteCount);
        _audio.CopyTo(_examinedByteCount, _window, FrameByteCount, FrameByteCount);
        var frameStart = _examinedByteCount;
        _examinedByteCount += FrameByteCount;

        var level = Voice.Decibels(_window, FrameByteCount, FrameByteCount);
        _noise.Observe(level);
        if (IsSpeech(level))
        {
            _speech.Add((frameStart, level));
            KeepLoudest();
            if (SpeechEnd > frameStart)
            {
                _saidBeforePause = null;
            }
        }

        if (_speech.Count == 0)
        {
            Forget(_examinedByteCount - MarginByteCount);
        }
        else if (_examinedByteCount - SpeechEnd >= PauseByteCount || _examinedByteCount - SpeechStart >= LongestPhraseByteCount)
        {
            EndPhrase();
        }
        else if (_saidBeforePause is null && _reportedPauses < MostReportedPauses && IsLongEnough && _examinedByteCount - SpeechEnd >= MarginByteCount)
        {
            _saidBeforePause = CutSpeech();
            _reportedPauses++;
            _onPause?.Invoke(_saidBeforePause);
        }
    }

    private Utterance CutSpeech()
    {
        var start = Math.Max(0, SpeechStart - MarginByteCount);
        return new Utterance(_audio.GetRange(start, PhraseEnd - start).ToArray());
    }

    private void KeepLoudest()
    {
        var quietest = _speech.Max(frame => frame.Level) - QuietestBelowLoudestDecibels;
        _speech.RemoveAll(frame => frame.Level < quietest);
    }

    private bool IsSpeech(double level) =>
        level >= Math.Max(QuietestSpeechDecibels, _noise.Decibels + SpeechAboveNoiseDecibels) && Voice.IsVoiced(_window);

    private void EndPhrase()
    {
        var phraseEnd = PhraseEnd;
        if (IsLongEnough)
        {
            _onPhrase(new SpokenPhrase(_saidBeforePause ?? CutSpeech(), TimeAt(SpeechStart), TimeAt(SpeechEnd), TimeSpan.FromTicks(_speech.Count * FrameDuration.Ticks)));
        }

        _speech.Clear();
        _saidBeforePause = null;
        _reportedPauses = 0;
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
