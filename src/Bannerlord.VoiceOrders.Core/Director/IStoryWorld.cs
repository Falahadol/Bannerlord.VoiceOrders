using System;
using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Director;

public interface IStoryWorld
{
    double Today { get; }

    int Gold { get; }

    bool IsInRealm { get; }

    bool IsCalm { get; }

    StoryLog OpenLog();

    IReadOnlyList<StoryPerson> ReadPeople();

    string Describe();

    bool IsAvailable(StoryPerson person);

    void Ask(Story story, Action<int> choose);

    void Apply(StoryEffect effect, StoryPerson person);

    void Remember(StoryPerson person, string what);
}
