using System;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordTalk
{
    private readonly Action<string> _report;
    private Question? _question;
    private Passage? _passage;

    public LordTalk(Action<string> report) => _report = report;

    public bool IsWaitingForAgreement => _question is not null;

    public void Follow(TalkDecision decision, ITalkMenu menu)
    {
        Forget();
        if (!menu.IsOpen)
        {
            ReportChangedAnswers();
        }
        else if (decision.Action is not { } option)
        {
            menu.LordLine = decision.Reply;
        }
        else if (Confirmation.QuestionFor(option) is { } question)
        {
            _question = new Question(menu, option, menu.LordLine);
            menu.LordLine = question;
        }
        else
        {
            Choose(option, menu);
        }
    }

    public void ChooseNamed(TalkOption visibleOption, ITalkMenu menu)
    {
        Forget();
        ChooseVisible(visibleOption, menu);
    }

    public bool TryAnswerQuestion(string phrase)
    {
        if (_question is not { } question)
        {
            return false;
        }

        _question = null;
        if (!question.Menu.IsOpen)
        {
            ReportChangedAnswers();
            return true;
        }

        if (Confirmation.IsYes(phrase))
        {
            Choose(question.Option, question.Menu);
            return true;
        }

        question.Menu.LordLine = question.LineBefore;
        _report($"\"{question.Option.Answer.Text}\" is cancelled");
        return Confirmation.IsNo(phrase);
    }

    public void Tick(ITalkMenu? current)
    {
        if (_question is { Menu.IsOpen: false })
        {
            _question = null;
        }

        if (_passage is { } passage && current is { IsOpen: true } && current != passage.From)
        {
            _passage = null;
            ChooseBehindDoor(passage.Option, current);
        }
    }

    public void Forget()
    {
        _question = null;
        _passage = null;
    }

    private void Choose(TalkOption option, ITalkMenu menu)
    {
        if (option.Door is { } door)
        {
            _passage = new Passage(menu, option);
            menu.Choose(door);
        }
        else
        {
            ChooseVisible(option, menu);
        }
    }

    private void ChooseVisible(TalkOption option, ITalkMenu menu)
    {
        var answer = option.Answer;
        if (answer.IsAvailable)
        {
            _report($"answering \"{answer.Text}\"");
            menu.Choose(option);
        }
        else
        {
            _report(answer.Hint.Length > 0 ? $"\"{answer.Text}\" is unavailable: {answer.Hint}" : $"\"{answer.Text}\" is unavailable");
        }
    }

    private void ChooseBehindDoor(TalkOption wanted, ITalkMenu room)
    {
        var found = room.Options.FirstOrDefault(option => option.Door is null && option.Id == wanted.Id);
        if (found is null)
        {
            _report($"\"{wanted.Answer.Text}\" is not offered any more");
        }
        else
        {
            ChooseVisible(found, room);
        }
    }

    private void ReportChangedAnswers() => _report("the answers have changed, nothing was chosen");

    private sealed class Question
    {
        public Question(ITalkMenu menu, TalkOption option, string lineBefore)
        {
            Menu = menu;
            Option = option;
            LineBefore = lineBefore;
        }

        public ITalkMenu Menu { get; }

        public TalkOption Option { get; }

        public string LineBefore { get; }
    }

    private sealed class Passage
    {
        public Passage(ITalkMenu from, TalkOption option)
        {
            From = from;
            Option = option;
        }

        public ITalkMenu From { get; }

        public TalkOption Option { get; }
    }
}
