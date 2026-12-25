using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public sealed class KnownMeetings
{
    private readonly HashSet<string> _ids;

    public KnownMeetings()
        : this(Array.Empty<string>())
    {
    }

    public KnownMeetings(IEnumerable<string> ids) => _ids = new HashSet<string>(ids);

    public IReadOnlyList<string> Ids => _ids.ToList();

    public bool Contains(Meeting meeting) => _ids.Contains(meeting.Id);

    public void Add(Meeting meeting) => _ids.Add(meeting.Id);
}
