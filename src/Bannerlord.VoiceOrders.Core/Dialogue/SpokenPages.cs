using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class SpokenPages
{
    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword? _keyword;
    private readonly TalkJournal _journal;
    private readonly bool _hearsOthers;
    private readonly Queue<Request> _requests = new();
    private readonly Queue<Utterance> _unanswered = new();

    public SpokenPages(SpeechInterpreter interpreter, Keyword? keyword, MicrophoneMode mode, TalkJournal journal)
    {
        _hearsOthers = mode == MicrophoneMode.Keyword;
        _interpreter = interpreter;
        _keyword = keyword;
        _journal = journal;
    }

    public void Hear(Utterance speech, SpeechTiming timing, ITalkPage? page, bool mayBeEcho = false)
    {
        var cancellation = new CancellationTokenSource();
        _requests.Enqueue(new Request(speech, page, timing, mayBeEcho, Task.Run(() => _interpreter.TranscribeAsync(speech, cancellation.Token), cancellation.Token), cancellation));
    }

    public void Tick()
    {
        while (_requests.Count > 0 && _requests.Peek().Transcript.IsCompleted)
        {
            Follow(_requests.Dequeue());
        }
    }

    public Utterance? TakeUnanswered() => _unanswered.Count > 0 ? _unanswered.Dequeue() : null;

    public void Forget()
    {
        while (_requests.Count > 0)
        {
            _requests.Dequeue().Cancellation.Cancel();
        }

        _unanswered.Clear();
    }

    private void Follow(Request request)
    {
        if (request.Transcript.Status != TaskStatus.RanToCompletion || request.Transcript.Result.Meaning is not { } text)
        {
            return;
        }

        var phrase = _keyword?.FindOrder(text) ?? text;
        if (phrase.Length == 0)
        {
            return;
        }

        if (TalkWords.OnlyTurnsThePage(phrase) || (!request.MayBeEcho && (!_hearsOthers || TalkWords.TurnsThePage(phrase))))
        {
            var needsAnswer = !_hearsOthers && TalkWords.NeedsAnswer(phrase);
            if (needsAnswer)
            {
                _unanswered.Enqueue(request.Speech);
            }

            var page = request.Page is { IsOpen: true } open ? open : null;
            Write(phrase, Describe(page is not null, needsAnswer), request);
            page?.Turn();
        }
        else if (_hearsOthers)
        {
            Write("", "does not turn the page", request);
        }
        else
        {
            Write(phrase, "ignored, the character was speaking", request);
        }
    }

    private static string Describe(bool isTurned, bool needsAnswer) =>
        (isTurned, needsAnswer) switch
        {
            (true, true) => "goes on and waits for the answer",
            (true, false) => "goes on",
            (false, true) => "waits for the answer",
            _ => "the page is already turned"
        };

    private void Write(string phrase, string outcome, Request request) =>
        _journal.Write(phrase, outcome, request.Timing, request.Transcript.Result.WhisperTime, null);

    private sealed class Request
    {
        public Request(Utterance speech, ITalkPage? page, SpeechTiming timing, bool mayBeEcho, Task<Interpretation<string>> transcript, CancellationTokenSource cancellation)
        {
            Speech = speech;
            Page = page;
            Timing = timing;
            MayBeEcho = mayBeEcho;
            Transcript = transcript;
            Cancellation = cancellation;
        }

        public Utterance Speech { get; }

        public ITalkPage? Page { get; }

        public SpeechTiming Timing { get; }

        public bool MayBeEcho { get; }

        public Task<Interpretation<string>> Transcript { get; }

        public CancellationTokenSource Cancellation { get; }
    }
}
