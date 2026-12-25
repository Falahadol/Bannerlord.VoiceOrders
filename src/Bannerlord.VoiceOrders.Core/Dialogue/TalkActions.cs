using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkActions
{
    private const string Farewell = "игрок прощается и уходит";

    private readonly IReadOnlyList<TalkOption> _unavailable;

    public TalkActions(IReadOnlyList<TalkOption> options)
    {
        Available = options.Where(option => option.Answer.IsAvailable).ToList();
        _unavailable = options.Where(option => !option.Answer.IsAvailable).ToList();
    }

    public IReadOnlyList<TalkOption> Available { get; }

    public string Describe()
    {
        var lines = new List<string> { "Действия:" };
        lines.AddRange(Available.Select((option, index) => $"{index + 1}. {option.Answer.Text}{Explain(option)}"));
        if (_unavailable.Count > 0)
        {
            lines.Add("Сейчас нельзя:");
            lines.AddRange(_unavailable.Select(option => option.Answer.Hint.Length > 0 ? $"- {option.Answer.Text} ({option.Answer.Hint})" : $"- {option.Answer.Text}"));
        }

        lines.Add("Примеры для этого меню:");
        lines.AddRange(TalkExamples.For(Available));
        return string.Join("\n", lines);
    }

    private static string Explain(TalkOption option) =>
        (KnownOptions.Find(option.Id).Meaning ?? (TalkExits.IsFarewell(option.Id) ? Farewell : null)) is { } meaning ? $" ({meaning})" : "";
}
