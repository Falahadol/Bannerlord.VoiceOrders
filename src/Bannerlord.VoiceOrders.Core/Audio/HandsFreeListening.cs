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
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Task _switching = Task.CompletedTask;
    private Session? _session;
    private string? _lastReport;

    public HandsFreeListening(Func<IAudioSink, IMicrophone> createMicrophone, Action<string> report)
    {
        _createMicrophone = createMicrophone;
        _report = report;
    }

    public TimeSpan Now => _clock.Elapsed;

    public IReadOnlyList<SpokenPhrase> Listen(bool isSpeechExpected)
    {
        if (!isSpeechExpected)
        {
            Close();
            return Array.Empty<SpokenPhrase>();
        }

        var session = _session ??= Open();
        if (session.Status is { } status && status != _lastReport)
        {
            _lastReport = status;
            _report(status);
        }

        return session.TakePhrases();
    }

    public void Close()
    {
        if (_session is { } session)
        {
            _session = null;
            SwitchInBackground(session.Stop);
        }
    }

    private Session Open()
    {
        var session = new Session();
        SwitchInBackground(() => session.Start(_createMicrophone, () => Now));
        return session;
    }

    private void SwitchInBackground(Action change) =>
        _switching = _switching.ContinueWith(_ => change(), TaskScheduler.Default);

    private sealed class Session
    {
        private readonly ConcurrentQueue<SpokenPhrase> _phrases = new();
        private volatile IMicrophone? _microphone;
        private volatile string? _status;

        public string? Status => _microphone?.Failure is { } failure ? Unavailable(failure) : _status;

        public void Start(Func<IAudioSink, IMicrophone> createMicrophone, Func<TimeSpan> clock)
        {
            try
            {
                var microphone = createMicrophone(new PhraseDetector(clock, _phrases.Enqueue));
                _microphone = microphone;
                microphone.Start();
                _status = $"listening to {microphone.Name}";
            }
            catch (Exception exception)
            {
                _status = Unavailable(exception);
            }
        }

        public void Stop() => _microphone?.Dispose();

        public IReadOnlyList<SpokenPhrase> TakePhrases()
        {
            var phrases = new List<SpokenPhrase>();
            while (_phrases.TryDequeue(out var phrase))
            {
                phrases.Add(phrase);
            }

            return phrases;
        }

        private static string Unavailable(Exception reason) => $"microphone is unavailable: {reason.Message}";
    }
}
