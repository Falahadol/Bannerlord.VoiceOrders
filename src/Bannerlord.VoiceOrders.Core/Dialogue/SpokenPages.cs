using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class SpokenPages
{
    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword? _keyword;
    private readonly TalkJournal _journal;
    private readonly Queue<Request> _requests = new();

    public SpokenPages(SpeechInterpreter interpreter, Keyword? keyword, TalkJournal journal)
    {
        _interpreter = interpreter;
        _keyword = keyword;
        _journal = journal;
    }

    public void Hear(Utterance speech, SpeechTiming timing, ITalkPage page, bool mayBeEcho = false)
    {
        var cancellation = new CancellationTokenSource();
        _requests.Enqueue(new Request(page, timing, mayBeEcho, Task.Run(() => _interpreter.TranscribeAsync(speech, cancellation.Token), cancellation.Token), cancellation));
    }

    public void Tick()
    {
        while (_requests.Count > 0 && (!_requests.Peek().Page.IsOpen || _requests.Peek().Transcript.IsCompleted))
        {
            var request = _requests.Dequeue();
            if (request.Page.IsOpen)
            {
                Follow(request);
            }
            else
            {
                request.Cancellation.Cancel();
            }
        }
    }

    public void Forget()
    {
        while (_requests.Count > 0)
        {
            _requests.Dequeue().Cancellation.Cancel();
        }
    }

    private void Follow(Request request)
    {
        if (request.Transcript.Status != TaskStatus.RanToCompletion || request.Transcript.Result.Meaning is not { } text)
        {
            return;
        }

        var phrase = _keyword?.FindOrder(text) ?? text;
        if (request.MayBeEcho ? TalkWords.OnlyTurnsThePage(phrase) : TalkWords.TurnsThePage(phrase))
        {
            _journal.Write(phrase, "goes on", request.Timing, request.Transcript.Result.WhisperTime, null);
            request.Page.Turn();
        }
        else if (phrase.Length > 0)
        {
            _journal.Write("", "does not turn the page", request.Timing, request.Transcript.Result.WhisperTime, null);
        }
    }

    private sealed class Request
    {
        public Request(ITalkPage page, SpeechTiming timing, bool mayBeEcho, Task<Interpretation<string>> transcript, CancellationTokenSource cancellation)
        {
            Page = page;
            Timing = timing;
            MayBeEcho = mayBeEcho;
            Transcript = transcript;
            Cancellation = cancellation;
        }

        public ITalkPage Page { get; }

        public SpeechTiming Timing { get; }

        public bool MayBeEcho { get; }

        public Task<Interpretation<string>> Transcript { get; }

        public CancellationTokenSource Cancellation { get; }
    }
}
