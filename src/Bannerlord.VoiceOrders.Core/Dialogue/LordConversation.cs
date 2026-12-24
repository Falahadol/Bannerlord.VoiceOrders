using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordConversation
{
    private const string Thinking = "…обдумывает ваши слова";

    private readonly TalkInterpreter _interpret;
    private readonly Action<string> _report;
    private readonly LordTalk _talk;
    private readonly TalkHistory _history = new();
    private Request? _request;

    public LordConversation(TalkInterpreter interpret, Action<string> report)
    {
        _interpret = interpret;
        _report = report;
        _talk = new LordTalk(report);
    }

    public bool IsThinking => _request is not null;

    public void Say(string phrase, ITalkMenu menu, LordFacts facts)
    {
        StopThinking();
        if (_talk.TryAnswerQuestion(phrase) || !menu.IsOpen)
        {
            return;
        }

        if (FindNamed(menu.Visible, phrase) is { } named)
        {
            _talk.ChooseNamed(named, menu);
            return;
        }

        var lineBefore = menu.LordLine;
        _history.AddLord(lineBefore);
        var question = new TalkQuestion(LordBrief.Describe(facts), new TalkActions(menu.Options), _history.Describe(), phrase);
        _history.AddPlayer(phrase);

        var cancellation = new CancellationTokenSource();
        _request = new Request(menu, lineBefore, Task.Run(() => _interpret(question, cancellation.Token), cancellation.Token), cancellation);
        menu.LordLine = $"{lineBefore}\n{Thinking}";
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
            Finish(request.Menu, request.Decision);
        }
    }

    public void Forget()
    {
        StopThinking();
        _talk.Forget();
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
        return visible.FirstOrDefault(option => words.Length > 0 && SpokenText.Normalize(option.Answer.Text) == words);
    }

    private void Finish(ITalkMenu menu, Task<Interpretation<TalkDecision>> completed)
    {
        if (completed.Exception is { } failure)
        {
            _report($"unexpected failure: {failure.GetBaseException().Message}");
        }
        else if (completed.Result.Meaning is not { } decision)
        {
            _report(completed.Result.Problem!);
        }
        else
        {
            _history.AddLord(decision.Reply);
            _talk.Follow(decision, menu);
        }
    }

    private void StopThinking()
    {
        if (_request is not { } request)
        {
            return;
        }

        _request = null;
        request.Cancellation.Cancel();
        if (request.Menu.IsOpen)
        {
            request.Menu.LordLine = request.LineBefore;
        }
    }

    private sealed class Request
    {
        public Request(ITalkMenu menu, string lineBefore, Task<Interpretation<TalkDecision>> decision, CancellationTokenSource cancellation)
        {
            Menu = menu;
            LineBefore = lineBefore;
            Decision = decision;
            Cancellation = cancellation;
        }

        public ITalkMenu Menu { get; }

        public string LineBefore { get; }

        public Task<Interpretation<TalkDecision>> Decision { get; }

        public CancellationTokenSource Cancellation { get; }
    }
}
