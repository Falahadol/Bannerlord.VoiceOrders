using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Settings;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordConversation
{
    private const string Thinking = "Обдумывает ваши слова…";

    private readonly TalkInterpreter _interpret;
    private readonly Action<string> _report;
    private readonly MicrophoneMode _microphone;
    private readonly Action<string>? _onReplied;
    private readonly LordTalk _talk;
    private readonly ProblemReports _problems = new();
    private readonly TalkHistory _history = new();
    private LordMemory? _memory;
    private Request? _request;

    public LordConversation(TalkInterpreter interpret, Action<string> report, MicrophoneMode microphone, Action<string>? onReplied = null)
    {
        _interpret = interpret;
        _report = report;
        _microphone = microphone;
        _onReplied = onReplied;
        _talk = new LordTalk(report, _history.AddOutcome);
    }

    public bool IsThinking => _request is not null;

    public bool IsWaitingForAgreement => _talk.IsWaitingForAgreement;

    private bool HearsOthers => _microphone == MicrophoneMode.Keyword;

    public void Meet(LordMemory? memory) => _memory = memory;

    public string DescribeBeginning(LordFacts facts) => TalkQuestion.DescribeBeginning(LordBrief.Describe(facts), _memory?.Past.DescribeLast() ?? "");

    public void AddOutcome(string outcome) => _history.AddOutcome(outcome);

    public void Say(string phrase, ITalkMenu menu, LordFacts facts, LordState state, TalkRecord? record = null, bool mayBeEcho = false)
    {
        if (menu.IsOpen && !_talk.IsWaitingForAgreement && TalkWords.IsThanks(phrase) && TalkExits.FindWayBack(menu.Visible) is null)
        {
            record?.Invoke(phrase, "nothing to answer", null);
            return;
        }

        var named = FindNamed(menu.Visible, phrase);
        var isAgreement = _talk.IsWaitingForAgreement && (Confirmation.IsYes(phrase) || Confirmation.IsNo(phrase));
        if (mayBeEcho && named is null && !isAgreement)
        {
            record?.Invoke(HearsOthers ? "" : phrase, "ignored, the character was speaking", null);
            return;
        }

        var unanswered = StopThinking();
        if (!HearsOthers || named is not null || isAgreement)
        {
            ReportHeard(phrase);
            if (_talk.TryAnswerQuestion(phrase))
            {
                record?.Invoke(phrase, Confirmation.IsYes(phrase) ? "agreed" : "refused", null);
                return;
            }
        }

        if (!menu.IsOpen)
        {
            return;
        }

        if (named is not null)
        {
            record?.Invoke(phrase, Describe(named), null);
            _talk.ChooseNamed(named, menu);
            return;
        }

        Ask(phrase, unanswered, menu, facts, state, record);
    }

    public void Tick(ITalkMenu? current)
    {
        _talk.Tick(current);
        if (_request is not { } request)
        {
            return;
        }

        if (!request.Menu.IsOpen)
        {
            StopThinking();
        }
        else if (request.Decision.IsCompleted)
        {
            StopThinking();
            Finish(request);
        }
    }

    public void Forget()
    {
        StopThinking();
        _talk.Forget();
        if (_history.Lines.Any(line => line.Speaker != TalkSpeaker.Lord))
        {
            _memory?.Keep(_history.Lines.ToList());
        }

        _memory = null;
        _history.Clear();
    }

    private static TalkOption? FindNamed(IReadOnlyList<TalkOption> visible, string phrase)
    {
        var texts = visible.Select(option => option.Answer.Text).ToList();
        if (NumberedAnswers.Find(texts, phrase) is { Index: { } index })
        {
            return visible[index];
        }

        var words = SpokenText.Normalize(phrase);
        return visible.FirstOrDefault(option => words.Length > 0 && SpokenText.Normalize(option.Answer.Text) == words)
            ?? ReadAloud.Find(visible, phrase)
            ?? (TalkWords.AsksForDiscussion(phrase) ? visible.FirstOrDefault(option => option.Id == DiscussionDoor.PeacefulDoor && option.Answer.IsAvailable) : null)
            ?? (TalkWords.IsThanks(phrase) || TalkWords.IsReturn(phrase) ? TalkExits.FindWayBack(visible) : null);
    }

    private static string Describe(TalkOption option) => option.Answer.IsAvailable ? $"chose \"{option.Answer.Text}\"" : $"\"{option.Answer.Text}\" is unavailable";

    private static string Describe(TalkDecision decision) =>
        decision.Action switch
        {
            null => "the lord replies",
            { } option when Confirmation.QuestionFor(option) is not null => $"asks to confirm \"{option.Answer.Text}\"",
            { } option => Describe(option)
        };

    private void Ask(string phrase, Request? unanswered, ITalkMenu menu, LordFacts facts, LordState state, TalkRecord? record)
    {
        var lineBefore = menu.LordLine;
        _history.AddLord(lineBefore);
        var question = new TalkQuestion(
            LordBrief.Describe(facts),
            _memory?.Past.DescribeLast() ?? "",
            _history.Describe(),
            _memory?.Past.DescribeFound(phrase) ?? "",
            LordBrief.Describe(state),
            new TalkActions(menu.Options),
            phrase,
            _microphone,
            _history.LordLines);
        if (!HearsOthers)
        {
            _history.AddPlayer(phrase);
        }

        var cancellation = new CancellationTokenSource();
        var decision = Task.Run(() => _interpret(question, cancellation.Token), cancellation.Token);
        _request = new Request(menu, lineBefore, decision, cancellation, unanswered, () => Ask(phrase, unanswered, menu, facts, state, record), record);
        menu.LordLine = Thinking;
    }

    private void Finish(Request request)
    {
        if (request.Decision.Exception is { } failure)
        {
            _report($"unexpected failure: {failure.GetBaseException().Message}");
            return;
        }

        var interpretation = request.Decision.Result;
        var isRepeatedProblem = _problems.IsRepeated(interpretation.Problem);
        if (interpretation.Meaning is not { } decision)
        {
            request.Record?.Invoke(HearsOthers ? "" : interpretation.Phrase, interpretation.Problem!, interpretation.QwenTime);
            if (!HearsOthers || !isRepeatedProblem)
            {
                _report(interpretation.Problem!);
            }

            return;
        }

        if (!decision.IsToLord)
        {
            request.Unanswered?.AskAgain();
            return;
        }

        if (HearsOthers)
        {
            ReportHeard(interpretation.Phrase);
            _history.AddPlayer(interpretation.Phrase);
        }

        request.Record?.Invoke(interpretation.Phrase, Describe(decision), interpretation.QwenTime);
        _history.AddLord(decision.Reply);
        _talk.Follow(decision, request.Menu);
        if (decision.Reply.Length > 0)
        {
            _onReplied?.Invoke(decision.Reply);
        }
    }

    private Request? StopThinking()
    {
        var request = _request;
        _request = null;
        if (request is not null)
        {
            request.Cancellation.Cancel();
            if (request.Menu.LordLine == Thinking)
            {
                request.Menu.LordLine = request.LineBefore;
            }
        }

        return request;
    }

    private void ReportHeard(string phrase) => _report($"heard \"{phrase}\"");

    private sealed class Request
    {
        public Request(
            ITalkMenu menu,
            string lineBefore,
            Task<Interpretation<TalkDecision>> decision,
            CancellationTokenSource cancellation,
            Request? unanswered,
            Action askAgain,
            TalkRecord? record)
        {
            Menu = menu;
            LineBefore = lineBefore;
            Decision = decision;
            Cancellation = cancellation;
            Unanswered = unanswered;
            AskAgain = askAgain;
            Record = record;
        }

        public ITalkMenu Menu { get; }

        public string LineBefore { get; }

        public Task<Interpretation<TalkDecision>> Decision { get; }

        public CancellationTokenSource Cancellation { get; }

        public Request? Unanswered { get; }

        public Action AskAgain { get; }

        public TalkRecord? Record { get; }
    }
}
