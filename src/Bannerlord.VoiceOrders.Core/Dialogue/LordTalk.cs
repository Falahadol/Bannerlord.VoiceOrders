using System;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordTalk
{
    private readonly Action<string> _report;
    private readonly Action<string> _addOutcome;
    private Question? _question;
    private Passage? _passage;

    public LordTalk(Action<string> report, Action<string> addOutcome)
    {
        _report = report;
        _addOutcome = addOutcome;
    }

    public bool IsWaitingForAgreement => _question is not null;

    public void Follow(TalkDecision decision, ITalkMenu menu)
    {
        if (_question is { } asked && menu.IsOpen && decision.Action == asked.Option)
        {
            Forget();
            Choose(asked.Option, menu);
            return;
        }

        CancelQuestion();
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
            _question = new Question(menu, option, menu.LordLine, question);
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

        if (question.Menu.IsOpen && !Confirmation.IsYes(phrase))
        {
            CancelQuestion();
            return Confirmation.IsNo(phrase);
        }

        _question = null;
        if (question.Menu.IsOpen)
        {
            Choose(question.Option, question.Menu);
        }
        else
        {
            ReportChangedAnswers();
        }

        return true;
    }

    public void Tick(ITalkMenu? current)
    {
        if (_question is { Menu.IsOpen: false } unseen)
        {
            _question = null;
            unseen.TakeBack();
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

    private void CancelQuestion()
    {
        if (_question is { } question)
        {
            _question = null;
            question.TakeBack();
            _report($"\"{question.Option.Answer.Text}\" is cancelled");
            _addOutcome($"игрок не подтвердил: «{question.Option.Answer.Text}»");
        }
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
            if (Confirmation.QuestionFor(option) is not null)
            {
                _addOutcome($"решено: «{answer.Text}»");
            }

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
        private readonly string _lineBefore;
        private readonly string _line;

        public Question(ITalkMenu menu, TalkOption option, string lineBefore, string line)
        {
            Menu = menu;
            Option = option;
            _lineBefore = lineBefore;
            _line = line;
        }

        public ITalkMenu Menu { get; }

        public TalkOption Option { get; }

        public void TakeBack()
        {
            if (Menu.LordLine == _line)
            {
                Menu.LordLine = _lineBefore;
            }
        }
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
