using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Journal;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class SpokenTalk
{
    private readonly IConversationLord _lord;
    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword? _keyword;
    private readonly MicrophoneMode _microphone;
    private readonly Action<string> _report;
    private readonly TalkJournal _journal;
    private readonly LordConversation _conversation;
    private readonly ProblemReports _problems = new();
    private readonly Queue<Transcription> _transcriptions = new();
    private object? _partner;
    private LordFacts? _facts;
    private ITalkMenu? _menu;
    private bool _isLordAsking;
    private TimeSpan _turnStartedAt;

    private SpokenTalk(IConversationLord lord, SpeechInterpreter interpreter, Keyword? keyword, MicrophoneMode mode, Action<string> report, TalkJournal journal)
    {
        _lord = lord;
        _interpreter = interpreter;
        _keyword = keyword;
        _microphone = mode == MicrophoneMode.Keyword ? mode : MicrophoneMode.PushToTalk;
        _report = report;
        _journal = journal;
        _conversation = new LordConversation(interpreter.InterpretTalkAsync, report, _microphone, lord.OnReplied);
    }

    public bool CanTalk => _menu is { IsOpen: true };

    private bool IsHandsFree => _keyword is not null;

    public static SpokenTalk WithTalkKey(IConversationLord lord, SpeechInterpreter interpreter, Action<string> report, TalkJournal journal) =>
        new(lord, interpreter, null, MicrophoneMode.PushToTalk, report, journal);

    public static SpokenTalk HandsFree(IConversationLord lord, SpeechInterpreter interpreter, Keyword keyword, MicrophoneMode mode, Action<string> report, TalkJournal journal) =>
        new(lord, interpreter, keyword, mode, report, journal);

    public void Tick(TimeSpan now)
    {
        var partner = _lord.Partner;
        if (partner != _partner)
        {
            Forget();
            _partner = partner;
            if (partner is not null)
            {
                _conversation.Meet(_lord.OpenMemory());
                _interpreter.Names = new KnownNames(_lord.ReadNames());
                _facts = _lord.ReadFacts();
                _ = _interpreter.WarmUpForTalkAsync(_conversation.DescribeBeginning(_facts), _microphone);
            }
        }

        if (partner is null)
        {
            return;
        }

        while (_lord.TakeOutcome() is { } outcome)
        {
            _conversation.AddOutcome(outcome);
        }

        if (!CanTalk)
        {
            var menu = _lord.FindMenu();
            if (menu != _menu)
            {
                _menu = menu;
                StartTurn(now);
            }
        }

        _conversation.Tick(_menu);
        if (_conversation.IsWaitingForAgreement && !_isLordAsking)
        {
            StartTurn(now);
        }

        _isLordAsking = _conversation.IsWaitingForAgreement;
        TellTheLord();
    }

    public void Hear(Utterance speech, SpeechTiming timing, bool mayBeEcho = false)
    {
        if (!CanTalk || timing.StartedAt < _turnStartedAt)
        {
            ReportMissedTurn();
            _journal.Write("", "ignored, the answers have changed", timing, null, null);
            return;
        }

        var cancellation = new CancellationTokenSource();
        _transcriptions.Enqueue(new Transcription(Task.Run(() => _interpreter.TranscribeAsync(speech, cancellation.Token), cancellation.Token), cancellation, timing, mayBeEcho));
    }

    public void Forget()
    {
        DropTranscriptions();
        _conversation.Forget();
        _interpreter.Names = KnownNames.None;
        _partner = null;
        _facts = null;
        _menu = null;
        _isLordAsking = false;
    }

    private void StartTurn(TimeSpan now)
    {
        _turnStartedAt = now;
        if (_transcriptions.Count > 0)
        {
            DropTranscriptions();
            ReportMissedTurn();
        }
    }

    private void DropTranscriptions()
    {
        while (_transcriptions.Count > 0)
        {
            _transcriptions.Dequeue().Cancellation.Cancel();
        }
    }

    private void TellTheLord()
    {
        while (_menu is { IsOpen: true } menu && _transcriptions.Count > 0 && _transcriptions.Peek().Result.IsCompleted)
        {
            var transcription = _transcriptions.Dequeue();
            if (ReadPhrase(transcription.Result) is { Length: > 0 } phrase)
            {
                var whisperTime = transcription.Result.Result.WhisperTime;
                _conversation.Say(
                    phrase,
                    menu,
                    _facts ??= _lord.ReadFacts(),
                    _lord.ReadState(),
                    (heard, outcome, qwenTime) => _journal.Write(heard, outcome, transcription.Timing, whisperTime, qwenTime),
                    transcription.MayBeEcho);
            }
        }
    }

    private string? ReadPhrase(Task<Interpretation<string>> completed)
    {
        if (completed.Exception is { } failure)
        {
            _report($"unexpected failure: {failure.GetBaseException().Message}");
            return null;
        }

        var transcript = completed.Result;
        var isRepeatedProblem = _problems.IsRepeated(transcript.Problem);
        if (transcript.Meaning is not { } text)
        {
            if (!IsHandsFree || !isRepeatedProblem)
            {
                _report(transcript.Problem!);
            }

            return null;
        }

        if (text.Length == 0 && !IsHandsFree)
        {
            _report("no speech was heard");
        }

        return _keyword?.FindOrder(text) ?? text;
    }

    private void ReportMissedTurn()
    {
        if (!IsHandsFree)
        {
            _report("the answers have changed, nothing was chosen");
        }
    }

    private sealed class Transcription
    {
        public Transcription(Task<Interpretation<string>> result, CancellationTokenSource cancellation, SpeechTiming timing, bool mayBeEcho)
        {
            Result = result;
            Cancellation = cancellation;
            Timing = timing;
            MayBeEcho = mayBeEcho;
        }

        public Task<Interpretation<string>> Result { get; }

        public CancellationTokenSource Cancellation { get; }

        public SpeechTiming Timing { get; }

        public bool MayBeEcho { get; }
    }
}
