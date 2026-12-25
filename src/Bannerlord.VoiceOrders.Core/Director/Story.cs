using System.Collections.Generic;

namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class Story
{
    public Story(StoryEvent storyEvent, StoryPerson person, string title, string text, IReadOnlyList<string> answers)
    {
        Event = storyEvent;
        Person = person;
        Title = title;
        Text = text;
        Answers = answers;
    }

    public StoryEvent Event { get; }

    public StoryPerson Person { get; }

    public string Title { get; }

    public string Text { get; }

    public IReadOnlyList<string> Answers { get; }

    public string Remember(int answer) => $"{Text} Игрок решил: {Answers[answer]}";
}
