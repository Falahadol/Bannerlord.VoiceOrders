using System;
using System.Collections.Generic;
using System.Linq;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class StoryPacing
{
    private const int MaxEvents = 4;
    private const int PersonRestInStories = 2;

    private readonly int _intervalDays;
    private readonly Random _random;

    public StoryPacing(int intervalDays, Random random)
    {
        _intervalDays = intervalDays;
        _random = random;
    }

    public bool IsDue(IReadOnlyList<PastStory> past, double today) => past.Count == 0 || today - past.Max(story => story.Day) >= _intervalDays;

    public IReadOnlyList<StoryCandidate> FindCandidates(IReadOnlyList<StoryEvent> events, IReadOnlyList<StoryPerson> people, IReadOnlyList<PastStory> past, double today)
    {
        var recent = past.OrderByDescending(story => story.Day).Take(PersonRestInStories).Select(story => story.PersonId).ToList();
        var rested = people.Where(person => !recent.Contains(person.Id)).ToList();
        var available = rested.Count > 0 ? rested : people;
        return events
            .Where(storyEvent => past.All(story => story.EventId != storyEvent.Id || today - story.Day >= storyEvent.RestDays))
            .Select(storyEvent => new StoryCandidate(storyEvent, available.Where(storyEvent.Person.Fits).ToList()))
            .Where(candidate => candidate.People.Count > 0)
            .OrderBy(_ => _random.Next())
            .Take(MaxEvents)
            .ToList();
    }
}
