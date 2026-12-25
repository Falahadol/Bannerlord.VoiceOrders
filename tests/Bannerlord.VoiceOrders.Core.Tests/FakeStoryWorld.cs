using System;
using System.Collections.Generic;
using Bannerlord.VoiceOrders.Core.Dialogue;
using Bannerlord.VoiceOrders.Core.Director;

namespace Bannerlord.VoiceOrders.Core.Tests;

internal sealed class FakeStoryWorld : IStoryWorld
{
    private readonly MeetingArchive _archive;
    private readonly KnownMeetings _known = new();

    public FakeStoryWorld(string folder) => _archive = new MeetingArchive(folder);

    public double Today { get; set; } = 1;

    public int Gold { get; set; } = 1000;

    public bool IsInRealm { get; set; }

    public bool IsCalm { get; set; } = true;

    public bool IsPersonAvailable { get; set; } = true;

    public List<StoryPerson> People { get; } = new();

    public List<StoryEffectKind> Applied { get; } = new();

    public Story? Asked { get; private set; }

    public Action<int>? Choose { get; private set; }

    public StoryLog OpenLog() => new(OpenMemory(StoryLog.ArchiveId));

    public LordMemory OpenMemory(string id) => new(_archive, _known, id, Today, problem => throw new InvalidOperationException(problem));

    public IReadOnlyList<StoryPerson> ReadPeople() => People;

    public string Describe() => "Войны нет.";

    public bool IsAvailable(StoryPerson person) => IsPersonAvailable;

    public void Ask(Story story, Action<int> choose)
    {
        Asked = story;
        Choose = choose;
    }

    public void Apply(StoryEffect effect, StoryPerson person) => Applied.Add(effect.Kind);

    public void Remember(StoryPerson person, string what) => OpenMemory(person.Id).Keep(new[] { new TalkLine(TalkSpeaker.Outcome, what) });
}
