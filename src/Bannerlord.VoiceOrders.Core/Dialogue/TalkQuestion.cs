using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkQuestion
{
    private readonly string _brief;
    private readonly string _history;

    public TalkQuestion(string brief, TalkActions actions, string history, string phrase)
    {
        _brief = brief;
        Actions = actions;
        _history = history;
        Phrase = phrase;
    }

    public TalkActions Actions { get; }

    public string Phrase { get; }

    public string Describe() =>
        string.Join("\n\n", new[] { _brief, Actions.Describe(), _history, $"Фраза игрока: «{Phrase}»" }.Where(part => part.Length > 0));
}
