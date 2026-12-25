using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class HandsFreeAnswers
{
    private readonly SpeechInterpreter _interpreter;
    private readonly Keyword _keyword;
    private readonly SpokenAnswer _answer;
    private readonly Queue<SpokenPhrase> _phrases = new();
    private readonly ProblemReports _problems = new();
    private IAnswerMenu? _menu;
    private TimeSpan _shownAt;
    private volatile bool _mayBeEcho;

    public HandsFreeAnswers(SpeechInterpreter interpreter, Keyword keyword, Action<string> report)
    {
        _interpreter = interpreter;
        _keyword = keyword;
        _answer = new SpokenAnswer(InterpretAsync, report);
    }

    public void Tick(IAnswerMenu? menu, TimeSpan now, IReadOnlyList<SpokenPhrase> heard)
    {
        if (menu != _menu)
        {
            _menu = menu;
            _shownAt = now;
            _phrases.Clear();
            if (menu is not null)
            {
                _ = _interpreter.WarmUpForAnswersAsync();
            }
        }

        foreach (var phrase in heard)
        {
            if (phrase.StartedAt >= _shownAt)
            {
                _phrases.Enqueue(phrase);
            }
        }

        _answer.Tick();
        if (!_answer.IsWaiting && _phrases.Count > 0 && _menu is { IsOpen: true } open)
        {
            var phrase = _phrases.Dequeue();
            _mayBeEcho = phrase.MayBeEcho;
            _answer.Hear(phrase.Speech, open);
        }
    }

    public void Forget()
    {
        _phrases.Clear();
        _answer.Forget();
    }

    private async Task<Interpretation<AnswerChoice>?> InterpretAsync(Utterance utterance, AnswerQuestion question, CancellationToken cancellation)
    {
        var transcript = await _interpreter.TranscribeAsync(utterance, cancellation).ConfigureAwait(false);
        var interpretation = transcript.Meaning switch
        {
            null => Interpretation<AnswerChoice>.Failed(transcript.Phrase, transcript.Problem!),
            "" => null,
            var text when _mayBeEcho && NumberedAnswers.Find(question.Answers, _keyword.FindOrder(text) ?? text) is null => null,
            var text => await ChooseAsync(text, question, cancellation).ConfigureAwait(false)
        };
        return _problems.IsRepeated(interpretation?.Problem) ? null : interpretation;
    }

    private async Task<Interpretation<AnswerChoice>> ChooseAsync(string phrase, AnswerQuestion question, CancellationToken cancellation)
    {
        var answer = _keyword.FindOrder(phrase) ?? phrase;
        return answer.Length > 0
            ? await _interpreter.InterpretAnswerAsync(phrase, answer, question, cancellation).ConfigureAwait(false)
            : Interpretation<AnswerChoice>.Understood(phrase, AnswerChoice.None);
    }
}
