using System.Linq;
using Bannerlord.VoiceOrders.Core.Settings;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkQuestion
{
    private readonly string _brief;
    private readonly string _lastMeeting;
    private readonly string _history;
    private readonly string _found;
    private readonly string _state;

    public TalkQuestion(
        string brief,
        string lastMeeting,
        string history,
        string found,
        string state,
        TalkActions actions,
        string phrase,
        MicrophoneMode microphone)
    {
        _brief = brief;
        _lastMeeting = lastMeeting;
        _history = history;
        _found = found;
        _state = state;
        Actions = actions;
        Phrase = phrase;
        Microphone = microphone;
    }

    public TalkActions Actions { get; }

    public string Phrase { get; }

    public MicrophoneMode Microphone { get; }

    public string Describe() =>
        string.Join(
            "\n\n",
            new[] { _brief, _lastMeeting, _history, _found, _state, Actions.Describe(), $"Фраза игрока: «{Phrase}»" }.Where(part => part.Length > 0));
}
