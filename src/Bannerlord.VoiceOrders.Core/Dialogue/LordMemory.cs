using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class LordMemory
{
    private readonly MeetingArchive _archive;
    private readonly KnownMeetings _known;
    private readonly string _lordId;
    private readonly double _today;
    private readonly Action<string> _report;
    private PastMeetings? _past;

    public LordMemory(MeetingArchive archive, KnownMeetings known, string lordId, double today, Action<string> report)
    {
        _archive = archive;
        _known = known;
        _lordId = lordId;
        _today = today;
        _report = report;
    }

    public PastMeetings Past => _past ??= new PastMeetings(ReadMeetings(), _today);

    public void Keep(IReadOnlyList<TalkLine> lines)
    {
        var meeting = new Meeting(Guid.NewGuid().ToString("N"), _today, lines);
        try
        {
            _archive.Add(_lordId, meeting);
            _known.Add(meeting);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _report($"the lord will not remember this talk: {exception.Message}");
        }
    }

    public IReadOnlyList<Meeting> ReadMeetings()
    {
        try
        {
            return _archive.Read(_lordId).Where(_known.Contains).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _report($"the lord does not remember earlier talks: {exception.Message}");
            return Array.Empty<Meeting>();
        }
    }
}
