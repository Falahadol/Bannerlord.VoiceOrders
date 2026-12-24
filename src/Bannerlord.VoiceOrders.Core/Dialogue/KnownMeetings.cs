using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class KnownMeetings
{
    private const char Separator = ' ';

    private readonly HashSet<string> _ids;

    public KnownMeetings(string savedIds = "") =>
        _ids = new HashSet<string>(savedIds.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries));

    public bool Contains(Meeting meeting) => _ids.Contains(meeting.Id);

    public void Add(Meeting meeting) => _ids.Add(meeting.Id);

    public string Save() => string.Join(Separator.ToString(), _ids);
}
