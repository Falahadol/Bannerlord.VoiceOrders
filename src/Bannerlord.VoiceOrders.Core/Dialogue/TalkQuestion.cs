using System.Linq;
using Bannerlord.VoiceOrders.Core.Settings;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkQuestion
{
    private readonly string _brief;
    private readonly string _history;
    private readonly string _state;

    public TalkQuestion(string brief, string history, string state, TalkActions actions, string phrase, MicrophoneMode microphone)
    {
        _brief = brief;
        _history = history;
        _state = state;
        Actions = actions;
        Phrase = phrase;
        Microphone = microphone;
    }

    public TalkActions Actions { get; }

    public string Phrase { get; }

    public MicrophoneMode Microphone { get; }

    public string Describe() =>
        string.Join("\n\n", new[] { _brief, _history, _state, Actions.Describe(), $"Фраза игрока: «{Phrase}»" }.Where(part => part.Length > 0));
}
