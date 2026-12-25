using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkHistory
{
    private const int MaxLines = 6;
    private const int MaxLineLength = 300;

    private readonly List<TalkLine> _lines = new();

    public IReadOnlyList<TalkLine> Lines => _lines;

    public IReadOnlyList<string> LordLines => _lines.Where(line => line.Speaker == TalkSpeaker.Lord).Select(line => line.Text).ToList();

    public void AddLord(string line)
    {
        if (_lines.LastOrDefault(said => said.Speaker == TalkSpeaker.Lord)?.Text != PlainText.From(line))
        {
            Add(TalkSpeaker.Lord, line);
        }
    }

    public void AddPlayer(string phrase) => Add(TalkSpeaker.Player, phrase);

    public void AddOutcome(string outcome) => Add(TalkSpeaker.Outcome, outcome);

    public void Clear() => _lines.Clear();

    public string Describe() => _lines.Count > 0
        ? string.Join("\n", _lines.Skip(_lines.Count - MaxLines).Select(line => line.Describe(MaxLineLength)).Prepend("Беседа до этого:"))
        : "";

    private void Add(TalkSpeaker speaker, string text)
    {
        if (PlainText.From(text) is { Length: > 0 } plain)
        {
            _lines.Add(new TalkLine(speaker, plain));
        }
    }
}
