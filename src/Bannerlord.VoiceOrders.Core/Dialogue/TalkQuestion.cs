using System;
using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Settings;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class TalkQuestion
{
    private const string Invitation = " (игрок зовёт тебя с собой: он не прощается и помощи не предлагает)";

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
        MicrophoneMode microphone,
        IReadOnlyList<string>? said = null)
    {
        _brief = brief;
        _lastMeeting = lastMeeting;
        _history = history;
        _found = found;
        _state = state;
        Actions = actions;
        Phrase = phrase;
        Microphone = microphone;
        Said = said ?? Array.Empty<string>();
    }

    public TalkActions Actions { get; }

    public string Phrase { get; }

    public MicrophoneMode Microphone { get; }

    public IReadOnlyList<string> Said { get; }

    public static string DescribeBeginning(string brief, string lastMeeting) => Join(brief, lastMeeting);

    public string Describe() =>
        Join(DescribeBeginning(_brief, _lastMeeting), _history, _found, _state, Actions.Describe(), $"Фраза игрока: «{Phrase}»{(TalkWords.InvitesAlong(Phrase) ? Invitation : "")}");

    private static string Join(params string[] parts) => string.Join("\n\n", parts.Where(part => part.Length > 0));
}
