using System;

namespace Bannerlord.VoiceOrders.Core.Journal;

public sealed class TalkJournal
{
    private readonly Action<string> _write;
    private readonly Func<DateTime> _now;

    public TalkJournal(Action<string> write, Func<DateTime> now)
    {
        _write = write;
        _now = now;
    }

    public void Write(string phrase, string outcome, SpeechTiming timing, TimeSpan? whisper, TimeSpan? qwen) =>
        _write(JournalLine.Of(_now(), "lord", $"heard: {(phrase.Length > 0 ? phrase : "-")}", $"outcome: {outcome}", JournalLine.Durations(timing, whisper, qwen)));
}
