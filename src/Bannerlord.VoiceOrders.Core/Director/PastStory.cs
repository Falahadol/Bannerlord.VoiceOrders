namespace Bannerlord.VoiceOrders.Core.Director;

public sealed class PastStory
{
    public PastStory(string eventId, string personId, string title, double day)
    {
        EventId = eventId;
        PersonId = personId;
        Title = title;
        Day = day;
    }

    public string EventId { get; }

    public string PersonId { get; }

    public string Title { get; }

    public double Day { get; }
}
