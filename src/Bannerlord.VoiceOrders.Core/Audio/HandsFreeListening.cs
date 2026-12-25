using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Audio;

public sealed class HandsFreeListening
{
    private readonly Func<IAudioSink, IMicrophone> _createMicrophone;
    private readonly Action<string> _report;
    private readonly Action<Utterance>? _onPause;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Task _switching = Task.CompletedTask;
    private Session? _session;
    private string? _lastReport;

    public HandsFreeListening(Func<IAudioSink, IMicrophone> createMicrophone, Action<string> report, Action<Utterance>? onPause = null)
    {
        _createMicrophone = createMicrophone;
        _report = report;
        _onPause = onPause;
    }

    public TimeSpan Now => _clock.Elapsed;

    public bool IsBroken { get; private set; }

    public IReadOnlyList<SpokenPhrase> Listen(bool isSpeechExpected)
    {
        if (!isSpeechExpected)
        {
            Close();
            return Array.Empty<SpokenPhrase>();
        }

        var session = _session ??= Open();
        if (session.Status is { } status)
        {
            IsBroken = session.IsBroken;
            Report(status);
        }

        return session.TakePhrases();
    }

    public void Close()
    {
        if (_session is { } session)
        {
            _session = null;
            session.Close();
            SwitchInBackground(session.Stop);
        }
    }

    private void Report(string status)
    {
        if (status != _lastReport)
        {
            _lastReport = status;
            _report(status);
        }
    }

    private Session Open()
    {
        var session = new Session();
        SwitchInBackground(() => session.Start(_createMicrophone, () => Now, _onPause));
        return session;
    }

    private void SwitchInBackground(Action change) =>
        _switching = _switching.ContinueWith(_ => change(), TaskScheduler.Default);

    private sealed class Session
    {
        private readonly ConcurrentQueue<SpokenPhrase> _phrases = new();
        private volatile IMicrophone? _microphone;
        private volatile string? _status;
        private volatile Exception? _startFailure;
        private volatile bool _isClosed;

        public string? Status => Failure is { } failure ? $"microphone is unavailable: {failure.Message}" : _status;

        public bool IsBroken => Failure is not null;

        public void Close() => _isClosed = true;

        private Exception? Failure => _microphone?.Failure ?? _startFailure;

        public void Start(Func<IAudioSink, IMicrophone> createMicrophone, Func<TimeSpan> clock, Action<Utterance>? onPause)
        {
            try
            {
                var microphone = createMicrophone(new PhraseDetector(clock, _phrases.Enqueue, speech => ReportPause(speech, onPause)));
                _microphone = microphone;
                microphone.Start();
                _status = $"listening to {microphone.Name}";
            }
            catch (Exception exception)
            {
                _startFailure = exception;
            }
        }

        public void Stop() => _microphone?.Dispose();

        private void ReportPause(Utterance speech, Action<Utterance>? onPause)
        {
            if (!_isClosed)
            {
                onPause?.Invoke(speech);
            }
        }

        public IReadOnlyList<SpokenPhrase> TakePhrases()
        {
            var phrases = new List<SpokenPhrase>();
            while (_phrases.TryDequeue(out var phrase))
            {
                phrases.Add(phrase);
            }

            return phrases;
        }
    }
}
