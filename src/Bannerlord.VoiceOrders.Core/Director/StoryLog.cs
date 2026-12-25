using System.Collections.Generic;
using System.Linq;
using Bannerlord.VoiceOrders.Core.Dialogue;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class StoryLog
{
    public const string ArchiveId = "voice-orders-director";
    private const int LinesPerStory = 3;

    private readonly LordMemory _memory;

    public StoryLog(LordMemory memory) => _memory = memory;

    public IReadOnlyList<PastStory> Read() => _memory.ReadMeetings()
        .Where(meeting => meeting.Lines.Count == LinesPerStory)
        .Select(meeting => new PastStory(meeting.Lines[0].Text, meeting.Lines[1].Text, meeting.Lines[2].Text, meeting.Day))
        .OrderBy(story => story.Day)
        .ToList();

    public void Add(string eventId, string personId, string title) =>
        _memory.Keep(new[] { eventId, personId, title }.Select(text => new TalkLine(TalkSpeaker.Outcome, text)).ToList());
}
