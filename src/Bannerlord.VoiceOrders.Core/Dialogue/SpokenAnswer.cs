using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class SpokenAnswer
{
    private readonly AnswerInterpreter _interpret;
    private readonly Action<string> _report;
    private Request? _request;

    public SpokenAnswer(AnswerInterpreter interpret, Action<string> report)
    {
        _interpret = interpret;
        _report = report;
    }

    public bool IsWaiting => _request is not null;

    public void Hear(Utterance utterance, IAnswerMenu menu)
    {
        Forget();
        if (!menu.IsOpen)
        {
            ReportChangedAnswers();
            return;
        }

        var answers = menu.Answers.Select(answer => answer.Text).ToList();
        var cancellation = new CancellationTokenSource();
        _request = new Request(menu, Task.Run(() => _interpret(utterance, answers, cancellation.Token), cancellation.Token), cancellation);
    }

    public void Tick()
    {
        if (_request is not { } request)
        {
            return;
        }

        if (!request.Menu.IsOpen)
        {
            Forget();
            ReportChangedAnswers();
            return;
        }

        if (request.Interpretation.IsCompleted)
        {
            _request = null;
            Answer(request.Menu, request.Interpretation);
        }
    }

    public void Forget()
    {
        _request?.Cancellation.Cancel();
        _request = null;
    }

    private void Answer(IAnswerMenu menu, Task<Interpretation<AnswerChoice>?> completed)
    {
        if (completed.Exception is { } failure)
        {
            _report($"unexpected failure: {failure.GetBaseException().Message}");
            return;
        }

        if (completed.Result is not { } interpretation)
        {
            return;
        }

        if (interpretation.Phrase.Length > 0)
        {
            _report($"heard \"{interpretation.Phrase}\"");
        }

        if (interpretation.Meaning is not { } choice)
        {
            _report(interpretation.Problem!);
            return;
        }

        if (choice.Index is not { } index)
        {
            _report("no answer matches");
            return;
        }

        var answer = menu.Answers[index];
        if (!answer.IsAvailable)
        {
            _report(answer.Hint.Length > 0 ? $"\"{answer.Text}\" is unavailable: {answer.Hint}" : $"\"{answer.Text}\" is unavailable");
            return;
        }

        _report($"answering \"{answer.Text}\"");
        menu.Choose(index);
    }

    private void ReportChangedAnswers() => _report("the answers have changed, nothing was chosen");

    private sealed class Request
    {
        public Request(IAnswerMenu menu, Task<Interpretation<AnswerChoice>?> interpretation, CancellationTokenSource cancellation)
        {
            Menu = menu;
            Interpretation = interpretation;
            Cancellation = cancellation;
        }

        public IAnswerMenu Menu { get; }

        public Task<Interpretation<AnswerChoice>?> Interpretation { get; }

        public CancellationTokenSource Cancellation { get; }
    }
}
