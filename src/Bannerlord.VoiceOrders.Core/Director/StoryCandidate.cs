using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class StoryCandidate
{
    public StoryCandidate(StoryEvent storyEvent, IReadOnlyList<StoryPerson> people)
    {
        Event = storyEvent;
        People = people;
    }

    public StoryEvent Event { get; }

    public IReadOnlyList<StoryPerson> People { get; }
}
